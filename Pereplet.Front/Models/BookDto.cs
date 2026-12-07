namespace Pereplet.Front.Models;

public record BookDto(
    int Id,
    string Title,
    string? Annotation,
    int? PublicationYear,
    int? PageCount,
    string? CoverPath,
    int Status,
    bool IsFavorite,
    int? Rating,
    string? Notes,
    DateTime? StartDate,
    DateTime? FinishDate,
    int? BookmarkPage,
    string? BookmarkChapter,
    string? BookmarkNote,
    DateTime CreatedAt,
    int AuthorId,
    string AuthorName,
    int? GenreId,
    string? GenreName)
{
    public string StatusLabel => Status switch
    {
        2 => "Прочитано",
        1 => "Читаю",
        _ => "Хочу прочитать"
    };

    public string StatusClass => Status switch
    {
        2 => "status-read",
        1 => "status-reading",
        _ => "status-planned"
    };

    public bool HasBookmark => BookmarkPage.HasValue
        || !string.IsNullOrWhiteSpace(BookmarkChapter)
        || !string.IsNullOrWhiteSpace(BookmarkNote);
}

