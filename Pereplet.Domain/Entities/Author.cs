namespace Pereplet.Domain.Entities;

public class Author
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Biography { get; set; }

    public List<Book> Books { get; set; } = new();
}