using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GameStore.Client.Services;

/// <summary>
/// База для типизированных клиентов API: единая обработка ошибок и JSON-настроек.
/// В отличие от старого BaseService, ошибки не проглатываются — они превращаются в ApiException.
/// </summary>
public abstract class ApiClientBase
{
    private protected static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    protected ApiClientBase(HttpClient httpClient)
    {
        HttpClient = httpClient;
    }

    protected HttpClient HttpClient { get; }

    protected async Task<T> GetAsync<T>(string url, CancellationToken ct = default)
    {
        using var response = await HttpClient.GetAsync(url, ct);
        return await ReadAsync<T>(response, ct);
    }

    protected async Task<TResponse> PostAsync<TResponse>(string url, CancellationToken ct = default)
    {
        using var response = await HttpClient.PostAsync(url, null, ct);
        return await ReadAsync<TResponse>(response, ct);
    }

    protected async Task<TResponse> PostAsync<TRequest, TResponse>(
        string url,
        TRequest body,
        CancellationToken ct = default)
    {
        using var response = await HttpClient.PostAsync(url, JsonContent.Create(body, options: JsonOptions), ct);
        return await ReadAsync<TResponse>(response, ct);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw await ApiException.FromResponseAsync(response, ct);
        }

        if (response.StatusCode == HttpStatusCode.NoContent || response.Content.Headers.ContentLength == 0)
        {
            throw new ApiException(
                (int)response.StatusCode,
                "Сервер вернул пустой ответ, хотя ожидались данные.");
        }

        var result = await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct);

        return result ?? throw new ApiException(
            (int)response.StatusCode,
            "Не удалось разобрать ответ сервера.");
    }
}
