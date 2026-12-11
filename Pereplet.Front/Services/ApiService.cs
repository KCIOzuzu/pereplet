using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Pereplet.Front.Models;

namespace Pereplet.Front.Services;

public class ApiException(string message) : Exception(message);

public class ApiService(IHttpClientFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient("PerepletApi");

    public Task<StatisticsDto?> GetStatisticsAsync() => SendAsync<StatisticsDto>(HttpMethod.Get, "api/statistics");

    public async Task<List<BookDto>> GetBooksAsync(string? search = null, int? genreId = null,
        ReadingStatus? status = null, string sort = "title", CancellationToken cancellationToken = default, bool? favorite = null, bool withoutGenre = false)
    {
        var query = $"api/books?sort={Uri.EscapeDataString(sort)}";
        if (!string.IsNullOrWhiteSpace(search)) query += $"&search={Uri.EscapeDataString(search.Trim())}";
        if (withoutGenre) query += "&withoutGenre=true";
        else if (genreId.HasValue) query += $"&genreId={genreId}";
        if (status.HasValue) query += $"&status={(int)status.Value}";
        if (favorite.HasValue) query += $"&favorite={favorite.Value.ToString().ToLowerInvariant()}";
        return await SendAsync<List<BookDto>>(HttpMethod.Get, query, cancellationToken: cancellationToken) ?? [];
    }

    public async Task<BookDto> GetBookAsync(int id) =>
        await SendAsync<BookDto>(HttpMethod.Get, $"api/books/{id}") ?? throw new ApiException("Книга не найдена.");


    public async Task<BookDto> CreateBookAsync(BookRequest book) =>
        await SendAsync<BookDto>(HttpMethod.Post, "api/books", book)
        ?? throw new ApiException("API не вернул созданную книгу.");

    public async Task<BookDto> UpdateBookAsync(int id, Action<BookRequest> change)
    {
        var current = await GetBookAsync(id);
        var request = BookRequest.FromBook(current);
        change(request);
        await SendAsync<object>(HttpMethod.Put, $"api/books/{id}", request);
        return await GetBookAsync(id);
    }

    public Task<BookDto> ToggleFavoriteAsync(int id) =>
        UpdateBookAsync(id, book => book.IsFavorite = !book.IsFavorite);

    public Task DeleteBookAsync(int id) => SendAsync<object>(HttpMethod.Delete, $"api/books/{id}");

    public async Task UploadCoverAsync(int id, Stream stream, string fileName)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StreamContent(stream), "file", fileName);
        await SendAsync<object>(HttpMethod.Post, $"api/books/{id}/cover", form);
    }

    public async Task<List<AuthorDto>> GetAuthorsAsync() =>
        await SendAsync<List<AuthorDto>>(HttpMethod.Get, "api/authors") ?? [];
    public async Task<List<GenreDto>> GetGenresAsync() =>
        await SendAsync<List<GenreDto>>(HttpMethod.Get, "api/genres") ?? [];
    public Task SaveAuthorAsync(int? id, AuthorRequest request) =>
        SendAsync<object>(id.HasValue ? HttpMethod.Put : HttpMethod.Post, $"api/authors{(id.HasValue ? $"/{id}" : "")}", request);
    public Task SaveGenreAsync(int? id, GenreRequest request) =>
        SendAsync<object>(id.HasValue ? HttpMethod.Put : HttpMethod.Post, $"api/genres{(id.HasValue ? $"/{id}" : "")}", request);
    public Task DeleteAuthorAsync(int id) => SendAsync<object>(HttpMethod.Delete, $"api/authors/{id}");
    public Task DeleteGenreAsync(int id) => SendAsync<object>(HttpMethod.Delete, $"api/genres/{id}");

    public string? GetCoverUrl(string? coverPath, string? coverVersion = null)
    {
        if (string.IsNullOrWhiteSpace(coverPath) || !Uri.TryCreate(_client.BaseAddress!, coverPath, out var uri)) return null;
        if (uri.Scheme is not ("http" or "https")) return null;
        return string.IsNullOrWhiteSpace(coverVersion)
            ? uri.AbsoluteUri : QueryHelpers.AddQueryString(uri.AbsoluteUri, "v", coverVersion);
    }

    private async Task<T?> SendAsync<T>(HttpMethod method, string path, object? body = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var request = new HttpRequestMessage(method, path);
            if (body is HttpContent content) request.Content = content;
            else if (body is not null) request.Content = JsonContent.Create(body);
            using var response = await _client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var message = response.StatusCode switch
                {
                    HttpStatusCode.NotFound => "Запись не найдена. Возможно, она уже удалена.",
                    HttpStatusCode.Conflict => "Изменение невозможно: проверьте связанные записи.",
                    _ => "Не удалось выполнить запрос. Попробуйте ещё раз."
                };
                if ((int)response.StatusCode is >= 400 and < 500)
                {
                    var text = await response.Content.ReadAsStringAsync(cancellationToken);
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        if (response.Content.Headers.ContentType?.MediaType?.Contains("json") == true)
                        {
                            using var json = JsonDocument.Parse(text);
                            if (json.RootElement.ValueKind == JsonValueKind.String) message = json.RootElement.GetString()!;
                            else if (json.RootElement.ValueKind == JsonValueKind.Object && json.RootElement.TryGetProperty("errors", out var errors))
                                message = string.Join(" ", errors.EnumerateObject().SelectMany(e => e.Value.EnumerateArray()).Select(e => e.GetString()));
                        }
                        else if (!text.TrimStart().StartsWith('<')) message = text;
                    }
                }
                throw new ApiException(message);
            }
            if (response.StatusCode == HttpStatusCode.NoContent || typeof(T) == typeof(object)) return default;
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
        }
        catch (HttpRequestException)
        {
            throw new ApiException("Не удалось связаться с API. Проверьте подключение и повторите попытку.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ApiException("API не ответил вовремя. Повторите попытку.");
        }
        catch (JsonException)
        {
            throw new ApiException("API вернул некорректный ответ. Попробуйте обновить страницу.");
        }
    }
}


