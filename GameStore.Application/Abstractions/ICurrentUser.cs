namespace GameStore.Application.Abstractions;

/// <summary>
/// Текущий пользователь запроса. Сейчас реализуется по заголовку X-User-Id,
/// позже подменяется на разбор JWT-claim'ов — код сервисов при этом не меняется.
/// </summary>
public interface ICurrentUser
{
    int? UserId { get; }

    bool IsAuthenticated => UserId.HasValue;
}
