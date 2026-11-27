using GameStore.Application.Abstractions.Repositories;
using GameStore.Domain.Entities;
using GameStore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GameStore.Infrastructure.Persistence.Repositories;

internal sealed class GameRepository : IGameRepository
{
    private readonly GameStoreDbContext _dbContext;

    public GameRepository(GameStoreDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public void Add(Game entity) => _dbContext.Games.Add(entity);

    public void Update(Game entity) => _dbContext.Games.Update(entity);

    public void Remove(Game entity) => _dbContext.Games.Remove(entity);

    public Task<Game?> GetByIdAsync(int id, CancellationToken ct = default) =>
        _dbContext.Games.FirstOrDefaultAsync(game => game.Id == id, ct);

    public async Task<IReadOnlyList<Game>> GetByIdsAsync(
        IReadOnlyCollection<int> ids,
        CancellationToken ct = default)
    {
        return await _dbContext.Games
            .Where(game => ids.Contains(game.Id))
            .ToListAsync(ct);
    }

    public async Task<(IReadOnlyList<Game> Items, int TotalCount)> SearchAsync(
        string? search,
        int skip,
        int take,
        CancellationToken ct = default)
    {
        var query = _dbContext.Games
            .AsNoTracking()
            .Where(game => game.IsActive);

        if (string.IsNullOrWhiteSpace(search))
        {
            var totalCount = await query.CountAsync(ct);
            var page = await query
                .OrderBy(game => game.Name)
                .Skip(skip)
                .Take(take)
                .ToListAsync(ct);

            return (page, totalCount);
        }

        // SQLite не умеет регистронезависимый поиск для кириллицы (LIKE/lower работают только с ASCII),
        // поэтому фильтр по подстроке применяем в памяти. Каталог магазина небольшой;
        // при росте данных здесь нужен FTS5 или колонка с нормализованным названием.
        var all = await query.OrderBy(game => game.Name).ToListAsync(ct);
        var term = search.Trim();

        var filtered = all
            .Where(game =>
                game.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || game.Genre.Contains(term, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return (filtered.Skip(skip).Take(take).ToList(), filtered.Count);
    }

    public Task<bool> NameExistsAsync(string name, CancellationToken ct = default) =>
        _dbContext.Games.AnyAsync(game => game.Name == name, ct);
}

internal sealed class UserRepository : IUserRepository
{
    private readonly GameStoreDbContext _dbContext;

    public UserRepository(GameStoreDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public void Add(User entity) => _dbContext.Users.Add(entity);

    public void Update(User entity) => _dbContext.Users.Update(entity);

    public void Remove(User entity) => _dbContext.Users.Remove(entity);

    public Task<User?> GetByIdAsync(int id, CancellationToken ct = default) =>
        _dbContext.Users.FirstOrDefaultAsync(user => user.Id == id, ct);

    public Task<User?> GetByUsernameAsync(string username, CancellationToken ct = default) =>
        _dbContext.Users.FirstOrDefaultAsync(user => user.Username == username, ct);

    public async Task<(IReadOnlyList<User> Items, int TotalCount)> ListAsync(
        int skip,
        int take,
        CancellationToken ct = default)
    {
        var query = _dbContext.Users.AsNoTracking();

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderBy(user => user.Username)
            .Skip(skip)
            .Take(take)
            .ToListAsync(ct);

        return (items, totalCount);
    }
}

internal sealed class OrderRepository : IOrderRepository
{
    private readonly GameStoreDbContext _dbContext;

    public OrderRepository(GameStoreDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public void Add(Order entity) => _dbContext.Orders.Add(entity);

    public void Update(Order entity) => _dbContext.Orders.Update(entity);

    public void Remove(Order entity) => _dbContext.Orders.Remove(entity);

    public Task<Order?> GetWithItemsAsync(Guid id, CancellationToken ct = default) =>
        _dbContext.Orders
            .Include(order => order.Items)
            .FirstOrDefaultAsync(order => order.Id == id, ct);

    public Task<Order?> GetByProviderPaymentIdAsync(
        string provider,
        string providerPaymentId,
        CancellationToken ct = default) =>
        _dbContext.Orders
            .Include(order => order.Items)
            .FirstOrDefaultAsync(
                order => order.PaymentProvider == provider && order.ProviderPaymentId == providerPaymentId,
                ct);

    public async Task<(IReadOnlyList<Order> Items, int TotalCount)> ListByUserAsync(
        int userId,
        int skip,
        int take,
        CancellationToken ct = default)
    {
        var query = _dbContext.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .Where(order => order.UserId == userId);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(order => order.CreatedAtUtc)
            .Skip(skip)
            .Take(take)
            .ToListAsync(ct);

        return (items, totalCount);
    }
}
