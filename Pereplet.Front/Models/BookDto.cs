namespace Pereplet.Front.Models;

public record BookDto(
    int Id,
    string Title,
    string? Annotation,
    int? PublicationYear,
    int? PageCount,
    string? CoverPath,
    ReadingStatus Status,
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
    string? GenreName,
    string? CoverVersion = null)
{
    public string StatusLabel => Status switch
    {
        ReadingStatus.Read => "Прочитано",
        ReadingStatus.Reading => "Читаю",
        ReadingStatus.Abandoned => "Заброшено",
        _ => "Хочу прочитать"
    };

    public string StatusClass => Status switch
    {
        ReadingStatus.Read => "status-read",
        ReadingStatus.Reading => "status-reading",
        ReadingStatus.Abandoned => "status-abandoned",
        _ => "status-planned"
    };

    public bool HasBookmark => BookmarkPage.HasValue
        || !string.IsNullOrWhiteSpace(BookmarkChapter)
        || !string.IsNullOrWhiteSpace(BookmarkNote);
}

