using GameStore.Domain.Entities;

namespace GameStore.Application.Abstractions.Repositories;

public interface IUserRepository : IRepository<User>
{
    Task<User?> GetByIdAsync(int id, CancellationToken ct = default);

    Task<User?> GetByUsernameAsync(string username, CancellationToken ct = default);

    Task<(IReadOnlyList<User> Items, int TotalCount)> ListAsync(
        int skip,
        int take,
        CancellationToken ct = default);
}
