namespace Pereplet.Front.Models;

public record AuthorDto(int Id, string Name, string? Biography, int BookCount);
public record GenreDto(int Id, string Name, string? Description, int BookCount);
public record AuthorRequest(string Name, string? Biography);
public record GenreRequest(string Name, string? Description);

