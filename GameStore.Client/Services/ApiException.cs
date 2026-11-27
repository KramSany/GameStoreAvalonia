using System.Net;
using System.Text.Json;

namespace GameStore.Client.Services;

/// <summary>Ошибка обращения к API. Сообщение из ProblemDetails уже готово к показу пользователю.</summary>
public sealed class ApiException : Exception
{
    public ApiException(int statusCode, string message, string? code = null, Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
        Code = code;
    }

    public int StatusCode { get; }

    public string? Code { get; }

    public bool IsUnauthorized => StatusCode == (int)HttpStatusCode.Unauthorized;

    public static async Task<ApiException> FromResponseAsync(
        HttpResponseMessage response,
        CancellationToken ct)
    {
        var statusCode = (int)response.StatusCode;
        var message = $"Сервер вернул ошибку {(int)response.StatusCode} ({response.ReasonPhrase}).";
        string? code = null;

        try
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            if (!string.IsNullOrWhiteSpace(body))
            {
                using var document = JsonDocument.Parse(body);
                var root = document.RootElement;

                if (root.TryGetProperty("errors", out var errors)
                    && errors.ValueKind == JsonValueKind.Object)
                {
                    var details = errors
                        .EnumerateObject()
                        .Where(property => property.Value.ValueKind == JsonValueKind.Array)
                        .SelectMany(property => property.Value.EnumerateArray())
                        .Select(value => value.GetString())
                        .Where(value => !string.IsNullOrWhiteSpace(value))
                        .ToList();

                    if (details.Count > 0)
                    {
                        message = string.Join(" ", details);
                    }
                }
                else if (root.TryGetProperty("detail", out var detail)
                         && detail.ValueKind == JsonValueKind.String
                         && !string.IsNullOrWhiteSpace(detail.GetString()))
                {
                    message = detail.GetString()!;
                }
                else if (root.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String)
                {
                    message = title.GetString()!;
                }

                if (root.TryGetProperty("code", out var codeElement)
                    && codeElement.ValueKind == JsonValueKind.String)
                {
                    code = codeElement.GetString();
                }
            }
        }
        catch (JsonException)
        {
            // Тело не JSON (например, HTML от прокси) — оставляем сообщение по умолчанию.
        }

        return new ApiException(statusCode, message, code);
    }
}
