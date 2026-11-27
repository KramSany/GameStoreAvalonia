using GameStore.Contracts.Common;
using GameStore.Contracts.Games;

namespace GameStore.Application.Services;

public interface IGameService
{
    Task<PagedResult<GameDto>> GetCatalogAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task<GameDetailsDto> GetByIdAsync(int id, CancellationToken ct = default);

    Task<GameDetailsDto> CreateAsync(CreateGameDto dto, CancellationToken ct = default);

    Task<GameDetailsDto> UpdateAsync(int id, UpdateGameDto dto, CancellationToken ct = default);

    /// <summary>Мягкое удаление: игра пропадает из каталога, но остаётся в старых заказах.</summary>
    Task DeactivateAsync(int id, CancellationToken ct = default);
}
