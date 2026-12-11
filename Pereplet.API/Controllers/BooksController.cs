using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.Mvc;
using Pereplet.API.DTOs;
using Pereplet.Domain.Entities;
using Pereplet.Domain.Exceptions;
using Pereplet.Domain.Enums;
using Pereplet.Domain.Repositories;

namespace Pereplet.API.Controllers;

[ApiController]
[Route("api/books")]
public class BooksController : ControllerBase
{
    private readonly IBookRepository _repository;
    private readonly IAuthorRepository _authors;
    private readonly IGenreRepository _genres;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<BooksController> _logger;

    public BooksController(
        IBookRepository repository,
        IAuthorRepository authors,
        IGenreRepository genres,
        IWebHostEnvironment environment,
        ILogger<BooksController> logger)
    {
        _repository = repository;
        _authors = authors;
        _genres = genres;
        _environment = environment;
        _logger = logger;
    }

    // Получение книг, поиск, фильтрация и сортировка
    [HttpGet]
    public async Task<ActionResult<List<BookDto>>> GetAll(
        string? search = null,
        int? genreId = null,
        ReadingStatus? status = null,
        bool? favorite = null,
        string? sort = null,
        bool withoutGenre = false)
    {
        IEnumerable<Book> books = await _repository.GetAllAsync();

        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();

            books = books.Where(b =>
                b.Title.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                b.Author.Name.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        if (withoutGenre)
            books = books.Where(b => b.GenreId == null);
        else if (genreId.HasValue)
            books = books.Where(b => b.GenreId == genreId.Value);

        if (status.HasValue)
            books = books.Where(b => b.Status == status.Value);

        if (favorite.HasValue)
            books = books.Where(b => b.IsFavorite == favorite.Value);

        books = sort switch
        {
            "title" => books.OrderBy(b => b.Title),
            "author" => books.OrderBy(b => b.Author.Name),
            "rating" => books.OrderByDescending(b => b.Rating),
            "oldest" => books.OrderBy(b => b.CreatedAt),
            _ => books.OrderByDescending(b => b.CreatedAt)
        };

        return Ok(books.Select(ToDto).ToList());
    }

    // Получение одной книги
    [HttpGet("{id}")]
    public async Task<ActionResult<BookDto>> GetById(int id)
    {
        var book = await _repository.GetByIdAsync(id);

        if (book == null)
            return NotFound();

        return Ok(ToDto(book));
    }

    // Добавление книги
    [HttpPost]
    public async Task<ActionResult<BookDto>> Create(BookRequest request)
    {
        var error = await Validate(request);

        if (error != null)
            return BadRequest(error);

        var book = new Book();

        try
        {
            await _repository.ExecuteInTransactionAsync(async () =>
            {
                ApplyRequest(book, request);

                await ResolveCatalogAsync(book, request);

                await _repository.AddAsync(book);
            });
        }
        catch (DuplicateBookException ex)
        {
            return Conflict(ex.Message);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqliteException
                { SqliteExtendedErrorCode: 2067 })
        {
            return Conflict(
                "Автор или жанр уже существует. Повторите сохранение.");
        }

        var created = await _repository.GetByIdAsync(book.Id);

        return CreatedAtAction(nameof(GetById),
            new { id = book.Id }, ToDto(created!));
    }

    // Редактирование книги
    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, BookRequest request)
    {
        var book = await _repository.GetByIdAsync(id);

        if (book == null)
            return NotFound();

        var error = await Validate(request);

        if (error != null)
            return BadRequest(error);

        try
        {
            await _repository.ExecuteInTransactionAsync(async () =>
            {
                ApplyRequest(book, request);

                await ResolveCatalogAsync(book, request);

                await _repository.UpdateAsync(book);
            });
        }
        catch (DuplicateBookException ex)
        {
            return Conflict(ex.Message);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqliteException
                { SqliteExtendedErrorCode: 2067 })
        {
            return Conflict(
                "Автор или жанр уже существует. Повторите сохранение.");
        }

        return NoContent();
    }

    // Удаление книги
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var book = await _repository.GetByIdAsync(id);

        if (book == null)
            return NotFound();

        try
        {
            await _repository.DeleteAsync(id);
            DeleteCoverFile(book.CoverPath);

            return NoContent();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    // Загрузка обложки книги
    [HttpPost("{id}/cover")]
    public async Task<IActionResult> UploadCover(
        int id, [FromForm] IFormFile? file)
    {
        var book = await _repository.GetByIdAsync(id);

        if (book == null)
            return NotFound();

        if (file == null || file.Length == 0)
            return BadRequest("Выберите изображение.");

        if (file.Length > 5 * 1024 * 1024)
            return BadRequest("Размер изображения не должен превышать 5 МБ.");

        using var memory = new MemoryStream();
        await file.CopyToAsync(memory);
        var data = memory.ToArray();

        // Определение формата изображения
        string? extension = null;

        if (data.AsSpan().StartsWith(new byte[] { 0xFF, 0xD8, 0xFF }))
            extension = ".jpg";
        else if (data.AsSpan().StartsWith(new byte[]
            { 137, 80, 78, 71, 13, 10, 26, 10 }))
            extension = ".png";
        else if (data.Length >= 12 &&
            data.AsSpan(0, 4).SequenceEqual("RIFF"u8) &&
            data.AsSpan(8, 4).SequenceEqual("WEBP"u8))
            extension = ".webp";

        if (extension == null)
            return BadRequest("Допустимые форматы: JPG, PNG и WebP.");

        // Формирование пути к файлу
        var folder = Path.Combine(_environment.WebRootPath, "covers");
        Directory.CreateDirectory(folder);

        var fileName = Guid.NewGuid().ToString() + extension;
        var filePath = Path.Combine(folder, fileName);
        var oldCover = book.CoverPath;

        // Сохранение изображения и обновление книги
        try
        {
            await System.IO.File.WriteAllBytesAsync(filePath, data);

            book.CoverPath = "/covers/" + fileName;
            await _repository.UpdateAsync(book);
        }
        catch
        {
            DeleteCoverFile("/covers/" + fileName);
            throw;
        }

        DeleteCoverFile(oldCover);

        return Ok(new { coverPath = book.CoverPath });
    }

    // Проверка входящих данных
    private async Task<string?> Validate(BookRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            return "Введите название книги.";

        if (request.PageCount is <= 0)
            return "Количество страниц должно быть положительным.";

        if (request.Rating is < 1 or > 5)
            return "Оценка должна быть от 1 до 5.";

        if (!Enum.IsDefined(request.Status))
            return "Некорректный статус чтения.";

        if (request.BookmarkPage is <= 0)
            return "Номер страницы закладки должен быть положительным.";

        if (request.PageCount.HasValue &&
            request.BookmarkPage > request.PageCount)
            return "Закладка находится за пределами книги.";

        if (request.FinishDate < request.StartDate)
            return "Дата окончания не может быть раньше даты начала.";

        // Проверка автора
        if (request.AuthorId.HasValue)
        {
            if (await _authors.GetByIdAsync(request.AuthorId.Value) == null)
                return "Выбранный автор не существует.";
        }
        else if (string.IsNullOrWhiteSpace(request.AuthorName))
        {
            return "Введите или выберите автора.";
        }

        // Проверка жанра, если он указан
        if (request.GenreId.HasValue &&
            await _genres.GetByIdAsync(request.GenreId.Value) == null)
        {
            return "Выбранный жанр не существует.";
        }

        return null;
    }

    // Поиск или создание автора и жанра
    private async Task ResolveCatalogAsync(Book book, BookRequest request)
    {
        // Автор
        if (request.AuthorId.HasValue)
        {
            book.AuthorId = request.AuthorId.Value;
        }
        else
        {
            var name = request.AuthorName!.Trim();

            var authors = await _authors.GetAllAsync();

            var author = authors.FirstOrDefault(a =>
                string.Equals(a.Name.Trim(), name,
                    StringComparison.OrdinalIgnoreCase));

            if (author == null)
            {
                author = new Author
                {
                    Name = name
                };

                await _authors.AddAsync(author);
            }

            book.AuthorId = author.Id;
        }

        // Жанр
        if (request.GenreId.HasValue)
        {
            book.GenreId = request.GenreId.Value;
        }
        else if (!string.IsNullOrWhiteSpace(request.GenreName))
        {
            var name = request.GenreName.Trim();

            var genres = await _genres.GetAllAsync();

            var genre = genres.FirstOrDefault(g =>
                string.Equals(g.Name.Trim(), name,
                    StringComparison.OrdinalIgnoreCase));

            if (genre == null)
            {
                genre = new Genre
                {
                    Name = name
                };

                await _genres.AddAsync(genre);
            }

            book.GenreId = genre.Id;
        }
        else
        {
            book.GenreId = null;
        }
    }

    // Перенос данных запроса в сущность
    private static void ApplyRequest(Book book, BookRequest request)
    {
        book.Title = request.Title!.Trim();
        book.Annotation = request.Annotation;
        book.PublicationYear = request.PublicationYear;
        book.PageCount = request.PageCount;
        book.Status = request.Status;
        book.IsFavorite = request.IsFavorite;
        book.Rating = request.Rating;
        book.Notes = request.Notes;
        book.StartDate = request.StartDate;
        book.FinishDate = request.FinishDate;
        book.BookmarkPage = request.BookmarkPage;
        book.BookmarkChapter = request.BookmarkChapter;
        book.BookmarkNote = request.BookmarkNote;
    }

    // Преобразование сущности в DTO
    private BookDto ToDto(Book book)
    {
        return new BookDto(
            book.Id,
            book.Title,
            book.Annotation,
            book.PublicationYear,
            book.PageCount,
            book.CoverPath,
            book.Status,
            book.IsFavorite,
            book.Rating,
            book.Notes,
            book.StartDate,
            book.FinishDate,
            book.BookmarkPage,
            book.BookmarkChapter,
            book.BookmarkNote,
            book.CreatedAt,
            book.AuthorId,
            book.Author.Name,
            book.GenreId,
            book.Genre?.Name,
            GetCoverVersion(book.CoverPath)
        );
    }

    private string? GetCoverVersion(string? coverPath)
    {
        if (string.IsNullOrWhiteSpace(coverPath)) return null;

        try
        {
            var file = new FileInfo(Path.Combine(
                _environment.WebRootPath, "covers", Path.GetFileName(coverPath)));
            return file.Exists ? $"{file.LastWriteTimeUtc.Ticks:x}-{file.Length:x}" : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogDebug(ex, "Не удалось получить версию обложки.");
            return null;
        }
    }

    // Удаление файла обложки
    private void DeleteCoverFile(string? coverPath)
    {
        if (string.IsNullOrEmpty(coverPath))
            return;

        var fileName = Path.GetFileName(coverPath);

        var filePath = Path.Combine(
            _environment.WebRootPath, "covers", fileName);

        try
        {
            System.IO.File.Delete(filePath);
        }
        catch (Exception ex)
            when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Не удалось удалить обложку.");
        }
    }
}
