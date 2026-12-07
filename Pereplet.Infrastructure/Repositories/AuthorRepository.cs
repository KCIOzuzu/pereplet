using Microsoft.EntityFrameworkCore;
using Pereplet.Domain.Entities;
using Pereplet.Domain.Repositories;
using Pereplet.Infrastructure.Data;

namespace Pereplet.Infrastructure.Repositories;

public class AuthorRepository : IAuthorRepository
{
    private readonly AppDbContext _context;

    public AuthorRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<List<Author>> GetAllAsync()
    {
        return _context.Authors
            .AsNoTracking()
            .Include(a => a.Books)
            .ToListAsync();
    }

    public Task<Author?> GetByIdAsync(int id)
    {
        return _context.Authors
            .AsNoTracking()
            .Include(a => a.Books)
            .FirstOrDefaultAsync(a => a.Id == id);
    }

    public async Task AddAsync(Author author)
    {
        _context.Authors.Add(author);
        await _context.SaveChangesAsync();
    }

    public async Task UpdateAsync(Author author)
    {
        var existing = await _context.Authors.FindAsync(author.Id)
            ?? throw new KeyNotFoundException();

        _context.Entry(existing).CurrentValues.SetValues(author);
        await _context.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        var author = await _context.Authors.FindAsync(id)
            ?? throw new KeyNotFoundException();

        if (await _context.Books.AnyAsync(b => b.AuthorId == id))
            throw new InvalidOperationException("У автора есть связанные книги.");

        _context.Authors.Remove(author);
        await _context.SaveChangesAsync();
    }
}