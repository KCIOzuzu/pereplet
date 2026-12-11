using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Pereplet.API.Controllers;
using Pereplet.API.DTOs;
using Pereplet.Domain.Entities;
using Pereplet.Domain.Enums;
using Pereplet.Domain.Repositories;
using Pereplet.Front.Components;
using Pereplet.Front.Services;
using Pereplet.Infrastructure.Data;
using Pereplet.Infrastructure.Repositories;

// Запуск: dotnet run --project tests/Pereplet.RegressionTests [-- --browser]
// Все запросы и браузерные действия работают только с временной SQLite-базой.
var testRoot = Path.Combine(Path.GetTempPath(), "pereplet-regression-" + Guid.NewGuid());
Directory.CreateDirectory(Path.Combine(testRoot, "wwwroot"));
try
{
    var builder = WebApplication.CreateBuilder(new WebApplicationOptions
    {
        ContentRootPath = testRoot,
        WebRootPath = "wwwroot",
        EnvironmentName = "Development"
    });
    builder.Logging.ClearProviders();
    builder.WebHost.UseUrls("http://127.0.0.1:0");
    builder.Services.AddControllers().AddApplicationPart(typeof(BooksController).Assembly);
    builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(
        $"Data Source={Path.Combine(testRoot, "library.db")};Foreign Keys=True"));
    builder.Services.AddScoped<IBookRepository, BookRepository>();
    builder.Services.AddScoped<IAuthorRepository, AuthorRepository>();
    builder.Services.AddScoped<IGenreRepository, GenreRepository>();
    builder.Services.AddRazorComponents().AddInteractiveServerComponents();
    builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
    string baseAddress = "";
    builder.Services.AddHttpClient("PerepletApi", client => client.BaseAddress = new Uri(baseAddress));
    builder.Services.AddScoped<ApiService>();
    await using var app = builder.Build();
    app.UseDeveloperExceptionPage();
    app.UseAntiforgery();
    app.MapStaticAssets();
    app.MapControllers();
    app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
    await using (var scope = app.Services.CreateAsyncScope())
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    await app.StartAsync();
    baseAddress = app.Urls.Single();
    using var http = new HttpClient { BaseAddress = new Uri(baseAddress) };

    BookRequest Request(string title, string author = "Тестовый Автор") => new(
        title, null, null, null, ReadingStatus.Reading, true, null, "Исходная заметка",
        null, null, null, null, null, AuthorName: author);

    async Task<BookDto> Create(BookRequest request)
    {
        using var response = await http.PostAsJsonAsync("/api/books", request);
        Check(response.StatusCode == HttpStatusCode.Created, "create: " + await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<BookDto>())!;
    }

    async Task Conflict(HttpResponseMessage response)
    {
        using (response)
        {
            Check(response.StatusCode == HttpStatusCode.Conflict, "expected 409: " + await response.Content.ReadAsStringAsync());
            Check((await response.Content.ReadAsStringAsync()).Contains("у этого автора"), "clear duplicate message");
        }
    }

    var original = await Create(Request("Тестовая книга"));
    await Conflict(await http.PostAsJsonAsync("/api/books", Request("Тестовая книга")));
    await Conflict(await http.PostAsJsonAsync("/api/books", Request("  ТЕСТОВАЯ КНИГА  ", "  тестовый автор  ")));
    await Conflict(await http.PostAsJsonAsync("/api/books", Request("Тестовая книга") with
    {
        AuthorId = original.AuthorId, AuthorName = null, GenreName = "Не должен сохраниться"
    }));
    var genres = await http.GetFromJsonAsync<GenreDto[]>("/api/genres");
    Check(genres!.Length == 0, "duplicate rolls back newly created genre");
    Check((await http.GetFromJsonAsync<AuthorDto[]>("/api/authors"))!.Length == 1,
        "case-insensitive author lookup reuses author");
    var differentAuthor = await Create(Request("Тестовая книга", "Другой Автор"));
    var other = await Create(Request("Другая книга"));
    await Conflict(await http.PutAsJsonAsync($"/api/books/{other.Id}", Request("ТЕСТОВАЯ КНИГА")));
    await Conflict(await http.PutAsJsonAsync($"/api/books/{differentAuthor.Id}", Request("Тестовая книга")));
    var unchanged = await http.GetFromJsonAsync<BookDto>($"/api/books/{other.Id}");
    Check(unchanged!.Title == "Другая книга" && unchanged.Notes == "Исходная заметка", "failed edit preserves data");
    using (var response = await http.PutAsJsonAsync($"/api/books/{original.Id}", Request("  тестовая книга  ") with
    { Notes = "Новая заметка", Rating = 5, Status = ReadingStatus.Read }))
        Check(response.StatusCode == HttpStatusCode.NoContent, "editing own book succeeds");
    var edited = await http.GetFromJsonAsync<BookDto>($"/api/books/{original.Id}");
    Check(edited!.Notes == "Новая заметка" && edited.Rating == 5 && edited.Status == ReadingStatus.Read,
        "notes, rating and status saved");
    Check(edited.CreatedAt == original.CreatedAt, "creation date preserved");
    Console.WriteLine("PASS: create/edit duplicate detection, Cyrillic case, trimming, author selection, rollback, normal edits");

    var races = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ =>
        http.PostAsJsonAsync("/api/books", Request("Одновременная книга", "Новый Автор"))));
    Check(races.Count(r => r.StatusCode == HttpStatusCode.Created) == 1 &&
        races.Count(r => r.StatusCode == HttpStatusCode.Conflict) == 3, "concurrent creates have exactly one winner");
    foreach (var response in races) response.Dispose();
    var racingA = await Create(Request("До переименования А"));
    var racingB = await Create(Request("До переименования Б"));
    var renameRaces = await Task.WhenAll(
        http.PutAsJsonAsync($"/api/books/{racingA.Id}", Request("Общее название")),
        http.PutAsJsonAsync($"/api/books/{racingB.Id}", Request("Общее название")));
    Check(renameRaces.Count(r => r.StatusCode == HttpStatusCode.NoContent) == 1 &&
        renameRaces.Count(r => r.StatusCode == HttpStatusCode.Conflict) == 1, "concurrent renames have exactly one winner");
    foreach (var response in renameRaces) response.Dispose();
    Console.WriteLine("PASS: simultaneous creates and renames cannot create duplicates");

    int legacyId;
    await using (var scope = app.Services.CreateAsyncScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var legacy = new Book { Title = "тестовая книга", AuthorId = original.AuthorId, Notes = "Старая запись" };
        db.Books.Add(legacy);
        await db.SaveChangesAsync();
        legacyId = legacy.Id;
    }
    using (var response = await http.PutAsJsonAsync($"/api/books/{legacyId}", Request("тестовая книга") with
    { Notes = "Запись сохранена", Status = ReadingStatus.Abandoned, Rating = 3 }))
        Check(response.StatusCode == HttpStatusCode.NoContent, "existing duplicates remain editable");
    using (var cover = new MultipartFormDataContent())
    {
        cover.Add(new ByteArrayContent([137, 80, 78, 71, 13, 10, 26, 10]), "file", "cover.png");
        using var response = await http.PostAsync($"/api/books/{legacyId}/cover", cover);
        Check(response.IsSuccessStatusCode, "existing duplicate cover can be saved");
    }
    var legacySaved = await http.GetFromJsonAsync<BookDto>($"/api/books/{legacyId}");
    Check(legacySaved!.Notes == "Запись сохранена" && legacySaved.CoverPath is not null, "legacy data and cover preserved");
    Console.WriteLine("PASS: old duplicates remain intact and support notes, status, rating and cover uploads");

    Check(!string.IsNullOrEmpty(legacySaved.CoverVersion), "cover has a version");
    var sameCover = await http.GetFromJsonAsync<BookDto>($"/api/books/{legacyId}");
    Check(sameCover!.CoverVersion == legacySaved.CoverVersion, "unchanged file keeps a stable cache key");
    using var apiScope = app.Services.CreateScope();
    var apiService = apiScope.ServiceProvider.GetRequiredService<ApiService>();
    var oldCoverUrl = apiService.GetCoverUrl(legacySaved.CoverPath, legacySaved.CoverVersion)!;
    var coverFile = Path.Combine(testRoot, "wwwroot", legacySaved.CoverPath!.TrimStart('/'));
    await File.WriteAllBytesAsync(coverFile, [137, 80, 78, 71, 13, 10, 26, 10, 1]);
    var newCover = await http.GetFromJsonAsync<BookDto>($"/api/books/{legacyId}");
    Check(newCover!.CoverPath == legacySaved.CoverPath && newCover.CoverVersion != legacySaved.CoverVersion,
        "replacing the same filename changes its version without changing the stored path");
    var newCoverUrl = apiService.GetCoverUrl(newCover.CoverPath, newCover.CoverVersion)!;
    Check(oldCoverUrl != newCoverUrl && newCoverUrl.Contains("?v="), "browser receives a fresh image URL");
    var coverHtml = WebUtility.HtmlDecode(await http.GetStringAsync($"/books/{legacyId}"));
    Check(coverHtml.Contains(newCoverUrl), "rendered details use versioned cover URL");
    var previousWriteTime = File.GetLastWriteTimeUtc(coverFile);
    await File.WriteAllBytesAsync(coverFile, [137, 80, 78, 71, 13, 10, 26, 10, 2]);
    File.SetLastWriteTimeUtc(coverFile, previousWriteTime.AddSeconds(2));
    var sameSizedCover = await http.GetFromJsonAsync<BookDto>($"/api/books/{legacyId}");
    Check(sameSizedCover!.CoverVersion != newCover.CoverVersion, "same-sized replacement also changes the version");
    Check(apiService.GetCoverUrl("/covers/cover.png?size=small", "new")!.Contains("&v=new"), "existing image query is preserved");
    Console.WriteLine("PASS: replacing a cover at the same path updates its browser cache key; unchanged covers retain caching");

    var browserBook = await Create(Request("Браузерная книга"));
    var filteredUrl = "/?genre=none&status=Reading&sort=author&search=" + Uri.EscapeDataString("Браузерная");
    using var libraryResponse = await http.GetAsync(filteredUrl);
    var libraryHtml = WebUtility.HtmlDecode(await libraryResponse.Content.ReadAsStringAsync());
    Check(libraryResponse.IsSuccessStatusCode, libraryHtml);
    var bookUrl = LibraryNavigation.BookUrl(browserBook.Id, filteredUrl);
    Check(libraryHtml.Contains(bookUrl), "query parameters bind inside LibraryView and return context reaches cards");
    Check(!libraryHtml.Contains($"href=\"/books/{other.Id}?"), "query actually filters results");
    var detailsHtml = WebUtility.HtmlDecode(await http.GetStringAsync(bookUrl));
    Check(detailsHtml.Contains($"href=\"{filteredUrl}\""), "details back link restores exact filters");
    var editUrl = LibraryNavigation.BookUrl(browserBook.Id, filteredUrl, edit: true);
    Check(detailsHtml.Contains(editUrl), "edit link retains context");
    var editorHtml = WebUtility.HtmlDecode(await http.GetStringAsync(editUrl));
    Check(editorHtml.Contains(bookUrl), "editor cancel retains context");
    var favoriteUrl = "/favorites?genre=none&sort=rating";
    var favoriteHtml = WebUtility.HtmlDecode(await http.GetStringAsync(favoriteUrl));
    Check(favoriteHtml.Contains(LibraryNavigation.BookUrl(browserBook.Id, favoriteUrl)), "favorites retain own context");
    Check((await http.GetAsync("/?genre=bad&status=bad&sort=bad")).IsSuccessStatusCode,
        "invalid query parameters do not break page");
    Check(LibraryNavigation.ReturnUrl("https://example.com/") == "/" &&
        LibraryNavigation.ReturnUrl("//example.com/") == "/", "return link remains local");
    Console.WriteLine("PASS: real rendered library, favorites, details and editor preserve filters in links");

    if (args.Contains("--browser"))
    {
        var script = Path.Combine(AppContext.BaseDirectory, "browser.mjs");
        using var browser = Process.Start(new ProcessStartInfo("node")
        {
            ArgumentList = { script, baseAddress, browserBook.Id.ToString() },
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        })!;
        var browserOutput = browser.StandardOutput.ReadToEndAsync();
        var browserErrors = browser.StandardError.ReadToEndAsync();
        await browser.WaitForExitAsync();
        Console.Write(await browserOutput);
        Console.Error.Write(await browserErrors);
        Check(browser.ExitCode == 0, "browser regression suite");
    }
    await app.StopAsync();
    Console.WriteLine("All regression checks passed. Personal library was not used.");
}
finally
{
    SqliteConnection.ClearAllPools();
    var resolvedRoot = Path.GetFullPath(testRoot);
    if (!resolvedRoot.StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase) ||
        !Path.GetFileName(resolvedRoot).StartsWith("pereplet-regression-"))
        throw new InvalidOperationException("Unexpected test directory");
    Directory.Delete(resolvedRoot, recursive: true);
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAIL: " + message);
}
