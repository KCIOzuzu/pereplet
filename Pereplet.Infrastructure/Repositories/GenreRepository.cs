using Microsoft.EntityFrameworkCore;
using Pereplet.Domain.Entities;
using Pereplet.Domain.Repositories;
using Pereplet.Infrastructure.Data;

namespace Pereplet.Infrastructure.Repositories;

public class GenreRepository : IGenreRepository
{
    private readonly AppDbContext _context;

    public GenreRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<List<Genre>> GetAllAsync()
    {
        return _context.Genres
            .AsNoTracking()
            .Include(g => g.Books)
            .ToListAsync();
    }

    public Task<Genre?> GetByIdAsync(int id)
    {
        return _context.Genres
            .AsNoTracking()
            .Include(g => g.Books)
            .FirstOrDefaultAsync(g => g.Id == id);
    }

    public async Task AddAsync(Genre genre)
    {
        _context.Genres.Add(genre);
        await _context.SaveChangesAsync();
    }

    public async Task UpdateAsync(Genre genre)
    {
        var existing = await _context.Genres.FindAsync(genre.Id)
            ?? throw new KeyNotFoundException();

        _context.Entry(existing).CurrentValues.SetValues(genre);
        await _context.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        var genre = await _context.Genres.FindAsync(id)
            ?? throw new KeyNotFoundException();

        if (await _context.Books.AnyAsync(b => b.GenreId == id))
            throw new InvalidOperationException("У жанра есть связанные книги.");

        _context.Genres.Remove(genre);
        await _context.SaveChangesAsync();
    }
}