using GameStore.Contracts.Common;
using GameStore.Contracts.Games;

namespace GameStore.Client.Services;

public interface IGameApiClient
{
    Task<PagedResult<GameDto>> GetCatalogAsync(string? search, CancellationToken ct = default);

    Task<GameDetailsDto> GetByIdAsync(int id, CancellationToken ct = default);
}

public sealed class GameApiClient : ApiClientBase, IGameApiClient
{
    // Каталог магазина целиком помещается в одну страницу; пагинация API готова к росту.
    private const int PageSize = 100;

    public GameApiClient(HttpClient httpClient) : base(httpClient)
    {
    }

    public Task<PagedResult<GameDto>> GetCatalogAsync(string? search, CancellationToken ct = default)
    {
        var url = $"games?page=1&pageSize={PageSize}";

        if (!string.IsNullOrWhiteSpace(search))
        {
            url += $"&search={Uri.EscapeDataString(search.Trim())}";
        }

        return GetAsync<PagedResult<GameDto>>(url, ct);
    }

    public Task<GameDetailsDto> GetByIdAsync(int id, CancellationToken ct = default) =>
        GetAsync<GameDetailsDto>($"games/{id}", ct);
}
