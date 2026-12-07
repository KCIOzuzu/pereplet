namespace Pereplet.API.DTOs;

public record AuthorDto(
    int Id,
    string Name,
    string? Biography,
    int BookCount
);

public record AuthorRequest(
    string? Name,
    string? Biography
);