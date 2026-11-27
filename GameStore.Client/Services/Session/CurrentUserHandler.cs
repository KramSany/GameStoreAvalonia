using GameStore.Client.Services.Session;

namespace GameStore.Client.Services.Session;

/// <summary>
/// Подставляет идентификатор вошедшего пользователя в каждый запрос к API.
/// Заголовок — временный механизм аутентификации; при переходе на JWT
/// здесь будет Authorization: Bearer.
/// </summary>
public sealed class CurrentUserHandler : DelegatingHandler
{
    public const string HeaderName = "X-User-Id";

    private readonly IUserSession _session;

    public CurrentUserHandler(IUserSession session)
    {
        _session = session;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (_session.UserId is { } userId)
        {
            request.Headers.Remove(HeaderName);
            request.Headers.Add(HeaderName, userId.ToString());
        }

        return base.SendAsync(request, cancellationToken);
    }
}
