using Microsoft.AspNetCore.Mvc;
using Pereplet.API.DTOs;
using Pereplet.Domain.Enums;
using Pereplet.Domain.Repositories;

namespace Pereplet.API.Controllers;

[ApiController]
[Route("api/statistics")]
public class StatisticsController : ControllerBase
{
    private readonly IBookRepository _repository;

    public StatisticsController(IBookRepository repository)
    {
        _repository = repository;
    }

    [HttpGet]
    public async Task<ActionResult<StatisticsDto>> Get()
    {
        var books = await _repository.GetAllAsync();

        // книги по жанрам
        var genres = books
            .GroupBy(b => new
            {
                b.GenreId,
                Name = b.Genre?.Name
            })
            .Select(g => new GenreStatisticsDto(
                g.Key.Name ?? "Без жанра",
                g.Count()))
            .OrderByDescending(g => g.BookCount)
            .ToList();

        // формирование статистики
        var statistics = new StatisticsDto(
            books.Count,
            books.Count(b => b.Status == ReadingStatus.Read),
            books.Count(b => b.Status == ReadingStatus.Reading),
            books.Count(b => b.Status == ReadingStatus.WantToRead),
            books.Count(b => b.Status == ReadingStatus.Abandoned),
            genres
        );

        return Ok(statistics);
    }
}