using Microsoft.EntityFrameworkCore;
using Pereplet.Domain.Entities;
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

    public async Task AddAsync(Book book)
    {
        _context.Books.Add(book);
        await _context.SaveChangesAsync();
    }

    public async Task UpdateAsync(Book book)
    {
        var existing = await _context.Books.FindAsync(book.Id)
            ?? throw new KeyNotFoundException();

        book.CreatedAt = existing.CreatedAt;
        _context.Entry(existing).CurrentValues.SetValues(book);
        await _context.SaveChangesAsync();
    }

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
        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        await action();

        await transaction.CommitAsync();
    }
}