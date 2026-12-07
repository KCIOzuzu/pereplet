using Microsoft.AspNetCore.Mvc;
using Pereplet.API.DTOs;
using Pereplet.Domain.Entities;
using Pereplet.Domain.Repositories;

namespace Pereplet.API.Controllers;

[ApiController]
[Route("api/genres")]
public class GenresController : ControllerBase
{
    private readonly IGenreRepository _repository;

    public GenresController(IGenreRepository repository)
    {
        _repository = repository;
    }

    // Получение всех жанров
    [HttpGet]
    public async Task<ActionResult<List<GenreDto>>> GetAll()
    {
        var genres = await _repository.GetAllAsync();
        return Ok(genres.Select(ToDto).ToList());
    }

    // Получение одного жанра
    [HttpGet("{id}")]
    public async Task<ActionResult<GenreDto>> GetById(int id)
    {
        var genre = await _repository.GetByIdAsync(id);

        if (genre == null)
            return NotFound();

        return Ok(ToDto(genre));
    }

    // Добавление жанра
    [HttpPost]
    public async Task<ActionResult<GenreDto>> Create(GenreRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest("Введите название жанра.");

        var name = request.Name.Trim();

        if (await NameExists(name))
            return Conflict("Такой жанр уже существует.");

        var genre = new Genre
        {
            Name = name,
            Description = request.Description
        };

        await _repository.AddAsync(genre);

        return CreatedAtAction(nameof(GetById),
            new { id = genre.Id }, ToDto(genre));
    }

    // Редактирование жанра
    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, GenreRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest("Введите название жанра.");

        var genre = await _repository.GetByIdAsync(id);

        if (genre == null)
            return NotFound();

        var name = request.Name.Trim();

        if (await NameExists(name, id))
            return Conflict("Такой жанр уже существует.");

        genre.Name = name;
        genre.Description = request.Description;

        await _repository.UpdateAsync(genre);

        return NoContent();
    }

    // Удаление жанра
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            await _repository.DeleteAsync(id);
            return NoContent();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ex.Message);
        }
    }

    // Проверка уникальности названия
    private async Task<bool> NameExists(string name, int? exceptId = null)
    {
        var genres = await _repository.GetAllAsync();

        return genres.Any(g =>
            g.Id != exceptId &&
            string.Equals(g.Name, name,
                StringComparison.OrdinalIgnoreCase));
    }

    // Преобразование сущности в DTO
    private static GenreDto ToDto(Genre genre)
    {
        return new GenreDto(
            genre.Id,
            genre.Name,
            genre.Description,
            genre.Books.Count
        );
    }
}