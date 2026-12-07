using Microsoft.EntityFrameworkCore;
using Pereplet.Domain.Entities;

namespace Pereplet.Infrastructure.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options) { }

    public DbSet<Book> Books => Set<Book>();
    public DbSet<Author> Authors => Set<Author>();
    public DbSet<Genre> Genres => Set<Genre>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // книга - автор
        modelBuilder.Entity<Book>()
            .HasOne(b => b.Author)
            .WithMany(a => a.Books)
            .HasForeignKey(b => b.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);

        // книга - жанр
        modelBuilder.Entity<Book>()
            .HasOne(b => b.Genre)
            .WithMany(g => g.Books)
            .HasForeignKey(b => b.GenreId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        // уникальность жанра
        modelBuilder.Entity<Genre>()
            .HasIndex(g => g.Name)
            .IsUnique();

        // уникальность автора
        modelBuilder.Entity<Author>()
            .HasIndex(a => a.Name)
            .IsUnique();

        // ограничения
        modelBuilder.Entity<Book>().ToTable(t =>
        {
            t.HasCheckConstraint("CK_PageCount",
                "PageCount IS NULL OR PageCount > 0");

            t.HasCheckConstraint("CK_Rating",
                "Rating IS NULL OR Rating BETWEEN 1 AND 5");

            t.HasCheckConstraint("CK_Bookmark",
                "BookmarkPage IS NULL OR (BookmarkPage > 0 AND (PageCount IS NULL OR BookmarkPage <= PageCount))");

            t.HasCheckConstraint("CK_Status",
                "Status IN (0, 1, 2, 3)");

            t.HasCheckConstraint("CK_ReadingDates",
                "FinishDate IS NULL OR StartDate IS NULL OR FinishDate >= StartDate");
        });
    }
}