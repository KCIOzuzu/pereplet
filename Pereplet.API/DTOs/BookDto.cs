using Pereplet.Domain.Enums;

namespace Pereplet.API.DTOs;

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
    string? CoverVersion = null
);

public record BookRequest(
    string? Title,
    string? Annotation,
    int? PublicationYear,
    int? PageCount,
    ReadingStatus Status,
    bool IsFavorite,
    int? Rating,
    string? Notes,
    DateTime? StartDate,
    DateTime? FinishDate,
    int? BookmarkPage,
    string? BookmarkChapter,
    string? BookmarkNote,
    int? AuthorId = null,
    int? GenreId = null,
    string? AuthorName = null,
    string? GenreName = null
);
