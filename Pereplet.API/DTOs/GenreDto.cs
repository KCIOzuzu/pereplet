namespace Pereplet.API.DTOs;

public record GenreDto(
    int Id,
    string Name,
    string? Description,
    int BookCount
);

public record GenreRequest(
    string? Name,
    string? Description
);