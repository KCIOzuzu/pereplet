using Microsoft.AspNetCore.Mvc;
using Pereplet.API.DTOs;
using Pereplet.Domain.Entities;
using Pereplet.Domain.Repositories;

namespace Pereplet.API.Controllers;

[ApiController]
[Route("api/authors")]
public class AuthorsController : ControllerBase
{
    private readonly IAuthorRepository _repository;

    public AuthorsController(IAuthorRepository repository)
    {
        _repository = repository;
    }

    // список авторов
    [HttpGet]
    public async Task<ActionResult<List<AuthorDto>>> GetAll()
    {
        var authors = await _repository.GetAllAsync();
        return Ok(authors.Select(ToDto).ToList());
    }

    // один автор
    [HttpGet("{id}")]
    public async Task<ActionResult<AuthorDto>> GetById(int id)
    {
        var author = await _repository.GetByIdAsync(id);

        if (author == null)
            return NotFound();

        return Ok(ToDto(author));
    }

    // добавление автора
    [HttpPost]
    public async Task<ActionResult<AuthorDto>> Create(AuthorRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest("Введите имя автора.");

        var name = request.Name.Trim();

        if (await NameExists(name))
            return Conflict("Такой автор уже существует.");

        var author = new Author
        {
            Name = name,
            Biography = request.Biography
        };

        await _repository.AddAsync(author);

        return CreatedAtAction(nameof(GetById),
            new { id = author.Id }, ToDto(author));
    }

    // редактирование автора
    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, AuthorRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest("Введите имя автора.");

        var author = await _repository.GetByIdAsync(id);

        if (author == null)
            return NotFound();

        var name = request.Name.Trim();

        if (await NameExists(name, id))
            return Conflict("Такой автор уже существует.");

        author.Name = name;
        author.Biography = request.Biography;

        await _repository.UpdateAsync(author);

        return NoContent();
    }

    // удаление автора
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

    // проверка уникальности имени
    private async Task<bool> NameExists(string name, int? exceptId = null)
    {
        var authors = await _repository.GetAllAsync();

        return authors.Any(a =>
            a.Id != exceptId &&
            string.Equals(a.Name, name,
                StringComparison.OrdinalIgnoreCase));
    }

    // преобразование сущности в DTO
    private static AuthorDto ToDto(Author author)
    {
        return new AuthorDto(
            author.Id,
            author.Name,
            author.Biography,
            author.Books.Count
        );
    }
}