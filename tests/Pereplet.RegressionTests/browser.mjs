import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve, basename } from 'node:path';

const [baseUrl, bookId] = process.argv.slice(2);
const browserPath = process.env.PEREPLET_TEST_BROWSER || [
  'C:/Program Files/Google/Chrome/Application/chrome.exe',
  'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
].find(existsSync);
assert(browserPath, 'Set PEREPLET_TEST_BROWSER to a Chrome or Edge executable');
const profile = mkdtempSync(join(tmpdir(), 'pereplet-browser-'));
const browser = spawn(browserPath, [
  '--headless=new', '--remote-debugging-port=0', `--user-data-dir=${profile}`,
  '--no-sandbox', '--disable-gpu',
  '--no-first-run', '--no-default-browser-check', 'about:blank',
], { windowsHide: true, stdio: ['ignore', 'ignore', 'pipe'] });
let browserLog = '';
browser.stderr.on('data', data => { browserLog += data; });
const pause = ms => new Promise(resolve => setTimeout(resolve, ms));
let socket;
try {
  const activePortFile = join(profile, 'DevToolsActivePort');
  for (let i = 0; !existsSync(activePortFile) && i < 100; i++) await pause(100);
  assert(existsSync(activePortFile), 'Browser must expose a debugging endpoint');
  const [port, path] = readFileSync(activePortFile, 'utf8').trim().split(/\r?\n/);
  socket = new WebSocket(`ws://127.0.0.1:${port}${path}`);
  await new Promise((resolve, reject) => {
    socket.addEventListener('open', resolve, { once: true });
    socket.addEventListener('error', reject, { once: true });
  });
  let nextId = 0;
  const pending = new Map();
  const errors = [];
  socket.addEventListener('message', event => {
    const message = JSON.parse(event.data);
    if (message.method === 'Runtime.exceptionThrown') errors.push(message.params.exceptionDetails);
    if (message.method === 'Runtime.consoleAPICalled' && message.params.type === 'error')
      errors.push(message.params.args.map(a => a.value || a.description).join(' '));
    const request = pending.get(message.id);
    if (request) {
      pending.delete(message.id);
      clearTimeout(request.timer);
      if (message.error) request.reject(new Error(JSON.stringify(message.error)));
      else request.resolve(message.result);
    }
  });
  const send = (method, params = {}, sessionId) => new Promise((resolve, reject) => {
    const id = ++nextId;
    const timer = setTimeout(() => { pending.delete(id); reject(new Error(`Timed out: ${method}`)); }, 15000);
    pending.set(id, { resolve, reject, timer });
    socket.send(JSON.stringify({ id, method, params, sessionId }));
  });
  const { targetId } = await send('Target.createTarget', { url: 'about:blank' });
  const { sessionId } = await send('Target.attachToTarget', { targetId, flatten: true });
  const cdp = (method, params) => send(method, params, sessionId);
  await cdp('Page.enable');
  await cdp('Runtime.enable');
  const evaluate = async expression => {
    const value = await cdp('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true });
    if (value.exceptionDetails) throw new Error(JSON.stringify(value.exceptionDetails));
    return value.result.value;
  };
  const wait = async (expression, label) => {
    for (let i = 0; i < 150; i++) {
      if (await evaluate(`Boolean(${expression})`)) return;
      await pause(100);
    }
    throw new Error(`Timed out: ${label}; ${await evaluate('location.href')}`);
  };
  const click = selector => evaluate(`document.querySelector(${JSON.stringify(selector)}).click()`);
  const ready = () => wait('document.querySelector(".book-grid") && !document.querySelector(".library-message")', 'library loaded');
  const select = async (index, value) => {
    await evaluate(`(() => {
      const el = document.querySelectorAll('.library-toolbar select')[${index}];
      el.value = ${JSON.stringify(value)};
      el.dispatchEvent(new Event('change', { bubbles: true }));
    })()`);
  };
  const search = async text => {
    await evaluate(`(() => {
      const el = document.querySelector('.library-toolbar input');
      el.value = ${JSON.stringify(text)};
      el.dispatchEvent(new Event('input', { bubbles: true }));
    })()`);
    await wait(`new URLSearchParams(location.search).get('search') === ${JSON.stringify(text)}`, 'search in URL');
    await wait('!document.querySelector(".library-message") && (document.querySelector(".book-grid") || document.querySelector(".empty-state"))', 'search results');
  };
  const openBook = async () => {
    await click(`a.book-cover-link[href^="/books/${bookId}?"]`);
    await wait('document.querySelector(".detail-title")', 'details loaded');
  };
  const checkFilters = async () => {
    await ready();
    assert.deepEqual(await evaluate(`({
      search: document.querySelector('.library-toolbar input').value,
      selects: [...document.querySelectorAll('.library-toolbar select')].map(e => e.value)
    })`), { search: 'Браузерная', selects: ['none', 'Reading', 'author'] });
    assert.equal(await evaluate('document.querySelectorAll(".book-card").length'), 1);
  };

  await cdp('Page.navigate', { url: baseUrl });
  await ready();
  // Первое действие заодно ждёт подключения Blazor после серверного рендера.
  for (let i = 0; i < 100; i++) {
    await select(0, 'none');
    if (await evaluate('new URLSearchParams(location.search).get("genre") === "none"')) break;
    await pause(100);
  }
  await wait('new URLSearchParams(location.search).get("genre") === "none"', 'genre in URL');
  await select(1, 'Reading');
  await wait('new URLSearchParams(location.search).get("status") === "Reading"', 'status in URL');
  await select(2, 'author');
  await wait('new URLSearchParams(location.search).get("sort") === "author"', 'sort in URL');
  await search('Браузерная');
  await checkFilters();
  const filteredUrl = await evaluate('location.href');
  await openBook();
  await click('.back-link');
  await checkFilters();
  assert.equal(await evaluate('location.href'), filteredUrl);
  console.log('PASS browser: selected filters/search/sort -> book -> back link');

  await evaluate('history.back()');
  await wait('document.querySelector(".detail-title")', 'browser back to details');
  await evaluate('history.back()');
  await checkFilters();
  await cdp('Page.reload');
  await checkFilters();
  console.log('PASS browser: browser Back and page reload retain selection');

  await openBook();
  await click('a[href*="/edit?"]');
  await wait('document.querySelector(".form-footer")', 'editor loaded');
  await click('.form-footer a');
  await wait('document.querySelector(".detail-title")', 'cancel returns to details');
  await click('.back-link');
  await checkFilters();
  console.log('PASS browser: edit/cancel round trip retains selection');

  await openBook();
  await click('a[href*="/edit?"]');
  await wait('document.querySelector(".form-footer")', 'editor loaded for save');
  await click('.form-footer button[type="submit"]');
  await wait('document.querySelector(".detail-title")', 'saved editor returns to details');
  await click('.back-link');
  await checkFilters();
  console.log('PASS browser: edit/save round trip retains selection');

  await cdp('Page.navigate', { url: baseUrl + '/favorites?genre=none&sort=rating&search=' + encodeURIComponent('Браузерная') });
  await ready();
  await openBook();
  assert.match(await evaluate('document.querySelector(".back-link").textContent'), /избранному/);
  await click('.back-link');
  await ready();
  assert.equal(await evaluate('location.pathname'), '/favorites');
  assert.deepEqual(await evaluate('[...document.querySelectorAll(".library-toolbar select")].map(e => e.value)'), ['none', 'rating']);
  console.log('PASS browser: favorites return to their own filters');

  await search('Ничего не найдётся');
  await wait('document.querySelector(".empty-state button")', 'empty result');
  await click('.empty-state button');
  await ready();
  assert.equal(await evaluate('location.search'), '?sort=rating');
  console.log('PASS browser: reset clears persisted filters');
  assert.deepEqual(errors, [], 'No Blazor or JavaScript errors');
} catch (error) {
  console.error(browserLog.slice(-4000));
  throw error;
} finally {
  socket?.close();
  browser.kill();
  await Promise.race([new Promise(resolve => browser.once('exit', resolve)), pause(3000)]);
  const resolvedProfile = resolve(profile);
  assert(resolvedProfile.startsWith(resolve(tmpdir())) && basename(resolvedProfile).startsWith('pereplet-browser-'));
  for (let i = 0; i < 20; i++) {
    try { rmSync(resolvedProfile, { recursive: true, force: true }); break; }
    catch (error) { if (i === 19) throw error; await pause(100); }
  }
}
