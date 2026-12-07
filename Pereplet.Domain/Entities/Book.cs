using Pereplet.Domain.Enums;

namespace Pereplet.Domain.Entities;

public class Book
{
    // Основная информация
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Annotation { get; set; }
    public int? PublicationYear { get; set; }
    public int? PageCount { get; set; }
    public string? CoverPath { get; set; }

    // Читательский дневник
    public ReadingStatus Status { get; set; } = ReadingStatus.WantToRead;
    public bool IsFavorite { get; set; }
    public int? Rating { get; set; }
    public string? Notes { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? FinishDate { get; set; }

    // Электронная закладка
    public int? BookmarkPage { get; set; }
    public string? BookmarkChapter { get; set; }
    public string? BookmarkNote { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Внешние ключи
    public int AuthorId { get; set; }
    public int? GenreId { get; set; }

    // Навигационные свойства
    public Author Author { get; set; } = null!;
    public Genre? Genre { get; set; }
}