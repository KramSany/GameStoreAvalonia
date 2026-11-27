using GameStore.Domain.Entities;

namespace GameStore.Application.Abstractions.Repositories;

public interface IGameRepository : IRepository<Game>
{
    Task<Game?> GetByIdAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<Game>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);

    /// <summary>Поиск по названию/жанру (без учёта регистра) с пагинацией. Возвращает страницу и общее количество.</summary>
    Task<(IReadOnlyList<Game> Items, int TotalCount)> SearchAsync(
        string? search,
        int skip,
        int take,
        CancellationToken ct = default);

    Task<bool> NameExistsAsync(string name, CancellationToken ct = default);
}
