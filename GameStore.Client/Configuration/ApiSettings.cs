namespace GameStore.Client.Configuration;

/// <summary>
/// Адрес API. По умолчанию — http-профиль из launchSettings (порт 5066),
/// переопределяется переменной окружения GAMESTORE_API_URL.
/// </summary>
public sealed class ApiSettings
{
    public const string BaseUrlEnvironmentVariable = "GAMESTORE_API_URL";
    public const string DefaultBaseUrl = "http://localhost:5066/api/v1/";

    public ApiSettings(string baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            throw new ArgumentException("Адрес API не может быть пустым.", nameof(baseUrl));
        }

        BaseUrl = baseUrl.EndsWith('/') ? baseUrl : baseUrl + "/";
    }

    public string BaseUrl { get; }

    public static ApiSettings FromEnvironment() =>
        new(Environment.GetEnvironmentVariable(BaseUrlEnvironmentVariable) ?? DefaultBaseUrl);
}
