using System.ComponentModel.DataAnnotations;

namespace Pereplet.Front.Models;

public class BookRequest : IValidatableObject
{
    [Required(ErrorMessage = "Введите название книги.")]
    public string Title { get; set; } = "";
    public string? Annotation { get; set; }
    public int? PublicationYear { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Количество страниц должно быть положительным.")]
    public int? PageCount { get; set; }

    [EnumDataType(typeof(ReadingStatus), ErrorMessage = "Выберите статус чтения.")]
    public ReadingStatus Status { get; set; }
    public bool IsFavorite { get; set; }

    [Range(1, 5, ErrorMessage = "Оценка должна быть от 1 до 5.")]
    public int? Rating { get; set; }
    public string? Notes { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? FinishDate { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Номер страницы закладки должен быть положительным.")]
    public int? BookmarkPage { get; set; }
    public string? BookmarkChapter { get; set; }
    public string? BookmarkNote { get; set; }

    public int? AuthorId { get; set; }
    public string? AuthorName { get; set; }

    public int? GenreId { get; set; }
    public string? GenreName { get; set; }

    public static BookRequest FromBook(BookDto book) => new()
    {
        Title = book.Title,
        Annotation = book.Annotation,
        PublicationYear = book.PublicationYear,
        PageCount = book.PageCount,
        Status = book.Status,
        IsFavorite = book.IsFavorite,
        Rating = book.Rating,
        Notes = book.Notes,
        StartDate = book.StartDate,
        FinishDate = book.FinishDate,
        BookmarkPage = book.BookmarkPage,
        BookmarkChapter = book.BookmarkChapter,
        BookmarkNote = book.BookmarkNote,
        AuthorId = book.AuthorId,
        GenreId = book.GenreId
    };

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!AuthorId.HasValue && string.IsNullOrWhiteSpace(AuthorName))
            yield return new("Введите или выберите автора.", [nameof(AuthorName)]);
        if (FinishDate < StartDate)
            yield return new("Дата окончания не может быть раньше даты начала.", [nameof(FinishDate)]);
        if (PageCount.HasValue && BookmarkPage > PageCount)
            yield return new("Закладка находится за пределами книги.", [nameof(BookmarkPage)]);
    }
}

