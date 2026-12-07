export function open(dialog, component) {
    dialog.addEventListener("cancel", event => {
        event.preventDefault();
        component.invokeMethodAsync("CancelFromKeyboard");
    });
    if (!dialog.open) dialog.showModal();
}

export function previewCover(input) {
    return input.files.length ? URL.createObjectURL(input.files[0]) : null;
}

export function releasePreview(url) {
    if (url) URL.revokeObjectURL(url);
}


export function bindCatalogInput(input) {
    input.addEventListener("keydown", event => {
        if (input.getAttribute("aria-expanded") === "true" && ["ArrowDown", "ArrowUp", "Enter", "Escape"].includes(event.key))
            event.preventDefault();
    });
}

export function positionCatalogOptions(input) {
    const list = input.parentElement.querySelector(".catalog-options");
    if (!list) return;
    const box = input.getBoundingClientRect();
    const above = box.top > window.innerHeight - box.bottom && window.innerHeight - box.bottom < 240;
    list.style.top = above ? "auto" : "100%";
    list.style.bottom = above ? "100%" : "auto";
    list.querySelector('[aria-selected="true"]')?.scrollIntoView({ block: "nearest" });
}
