namespace Pereplet.Front.Models;

public record StatisticsDto(
    int TotalBooks,
    int ReadBooks,
    int ReadingBooks,
    int WantToReadBooks,
    List<GenreStatisticsDto> Genres
);

public record GenreStatisticsDto(
    string GenreName,
    int BookCount
);