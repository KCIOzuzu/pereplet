using Microsoft.EntityFrameworkCore;
using Pereplet.Domain.Entities;
using Pereplet.Domain.Exceptions;
using Pereplet.Domain.Repositories;
using Pereplet.Infrastructure.Data;

namespace Pereplet.Infrastructure.Repositories;

public class BookRepository : IBookRepository
{
    private readonly AppDbContext _context;

    public BookRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<List<Book>> GetAllAsync()
    {
        return _context.Books
            .AsNoTracking()
            .Include(b => b.Author)
            .Include(b => b.Genre)
            .ToListAsync();
    }

    public Task<Book?> GetByIdAsync(int id)
    {
        return _context.Books
            .AsNoTracking()
            .Include(b => b.Author)
            .Include(b => b.Genre)
            .FirstOrDefaultAsync(b => b.Id == id);
    }

    public Task AddAsync(Book book) => ExecuteInTransactionAsync(async () =>
    {
        await EnsureUniqueAsync(book);
        _context.Books.Add(book);
        await _context.SaveChangesAsync();
    });

    public Task UpdateAsync(Book book) => ExecuteInTransactionAsync(async () =>
    {
        var existing = await _context.Books.FindAsync(book.Id)
            ?? throw new KeyNotFoundException();

        // Старые дубли можно редактировать, но нельзя создавать новые совпадения.
        if (existing.AuthorId != book.AuthorId || !SameTitle(existing.Title, book.Title))
            await EnsureUniqueAsync(book);

        book.CreatedAt = existing.CreatedAt;
        _context.Entry(existing).CurrentValues.SetValues(book);
        await _context.SaveChangesAsync();
    });

    private async Task EnsureUniqueAsync(Book book)
    {
        var titles = await _context.Books.AsNoTracking()
            .Where(b => b.AuthorId == book.AuthorId && b.Id != book.Id)
            .Select(b => b.Title)
            .ToListAsync();

        // Сравнение в .NET учитывает регистр кириллицы, в отличие от SQLite NOCASE.
        if (titles.Any(title => SameTitle(title, book.Title)))
            throw new DuplicateBookException();
    }

    private static bool SameTitle(string left, string right) =>
        string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);

    public async Task DeleteAsync(int id)
    {
        var book = await _context.Books.FindAsync(id)
            ?? throw new KeyNotFoundException();

        _context.Books.Remove(book);
        await _context.SaveChangesAsync();
    }

    // Выполнение связанных операций в одной транзакции
    public async Task ExecuteInTransactionAsync(Func<Task> action)
    {
        if (_context.Database.CurrentTransaction is not null)
        {
            await action();
            return;
        }

        // SQLite начинает транзакцию с блокировкой записи: проверка и сохранение
        // выполняются последовательно даже при одновременных запросах.
        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        await action();

        await transaction.CommitAsync();
    }
}
