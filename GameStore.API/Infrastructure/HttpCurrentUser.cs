using GameStore.Application.Abstractions;

namespace GameStore.API.Infrastructure;

/// <summary>
/// Временная реализация <see cref="ICurrentUser"/>: пользователь берётся из заголовка X-User-Id.
/// Когда появится JWT/сессии — меняется только этот класс, сервисы и контроллеры не затрагиваются.
/// </summary>
public sealed class HttpCurrentUser : ICurrentUser
{
    public const string HeaderName = "X-User-Id";

    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpCurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public int? UserId
    {
        get
        {
            var raw = _httpContextAccessor.HttpContext?.Request.Headers[HeaderName].ToString();
            return int.TryParse(raw, out var userId) && userId > 0 ? userId : null;
        }
    }
}
