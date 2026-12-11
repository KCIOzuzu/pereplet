namespace Pereplet.Front.Services;

public static class LibraryNavigation
{
    public static string ReturnUrl(string? value)
    {
        var path = value?.Split('?', 2)[0];
        return path is "/" or "/favorites" or "/bookmarks" ? value! : "/";
    }

    public static string BookUrl(int id, string? returnUrl, bool edit = false) =>
        $"/books/{id}{(edit ? "/edit" : "")}?returnUrl={Uri.EscapeDataString(ReturnUrl(returnUrl))}";
}
