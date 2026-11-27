using GameStore.Application.Abstractions.Repositories;
using GameStore.Domain.Entities;

namespace GameStore.Tests.Fakes;

internal sealed class InMemoryOrderRepository : IOrderRepository
{
    private readonly List<Order> _orders = new();

    public IReadOnlyList<Order> Orders => _orders;

    public void Add(Order entity) => _orders.Add(entity);

    public void Update(Order entity)
    {
        // Объекты уже в списке — обновление in-memory не требуется.
    }

    public void Remove(Order entity) => _orders.Remove(entity);

    public Task<Order?> GetWithItemsAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(_orders.FirstOrDefault(order => order.Id == id));

    public Task<Order?> GetByProviderPaymentIdAsync(
        string provider,
        string providerPaymentId,
        CancellationToken ct = default) =>
        Task.FromResult(_orders.FirstOrDefault(order =>
            order.PaymentProvider == provider && order.ProviderPaymentId == providerPaymentId));

    public Task<(IReadOnlyList<Order> Items, int TotalCount)> ListByUserAsync(
        int userId,
        int skip,
        int take,
        CancellationToken ct = default)
    {
        var orders = _orders
            .Where(order => order.UserId == userId)
            .OrderByDescending(order => order.CreatedAtUtc)
            .ToList();

        IReadOnlyList<Order> page = orders.Skip(skip).Take(take).ToList();
        return Task.FromResult((page, orders.Count));
    }
}

internal sealed class InMemoryGameRepository : IGameRepository
{
    private readonly List<Game> _games = new();

    public void Seed(params Game[] games) => _games.AddRange(games);

    public void Add(Game entity) => _games.Add(entity);

    public void Update(Game entity)
    {
    }

    public void Remove(Game entity) => _games.Remove(entity);

    public Task<Game?> GetByIdAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(_games.FirstOrDefault(game => game.Id == id));

    public Task<IReadOnlyList<Game>> GetByIdsAsync(
        IReadOnlyCollection<int> ids,
        CancellationToken ct = default)
    {
        IReadOnlyList<Game> result = _games.Where(game => ids.Contains(game.Id)).ToList();
        return Task.FromResult(result);
    }

    public Task<(IReadOnlyList<Game> Items, int TotalCount)> SearchAsync(
        string? search,
        int skip,
        int take,
        CancellationToken ct = default)
    {
        var query = _games.Where(game => game.IsActive);

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(game =>
                game.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                || game.Genre.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        var all = query.OrderBy(game => game.Name).ToList();
        IReadOnlyList<Game> page = all.Skip(skip).Take(take).ToList();

        return Task.FromResult((page, all.Count));
    }

    public Task<bool> NameExistsAsync(string name, CancellationToken ct = default) =>
        Task.FromResult(_games.Any(game => game.Name == name));
}

internal sealed class InMemoryUserRepository : IUserRepository
{
    private readonly List<User> _users = new();
    private int _nextId = 1;

    public IReadOnlyList<User> Users => _users;

    public int AddedCount { get; private set; }

    public void Add(User entity)
    {
        AddedCount++;

        // EF присваивает Id при сохранении — фейк ведёт себя так же.
        entity.GetType().GetProperty("Id")!.SetValue(entity, _nextId++);
        _users.Add(entity);
    }

    public void Update(User entity)
    {
    }

    public void Remove(User entity) => _users.Remove(entity);

    public Task<User?> GetByIdAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(_users.FirstOrDefault(user => user.Id == id));

    public Task<User?> GetByUsernameAsync(string username, CancellationToken ct = default) =>
        Task.FromResult(_users.FirstOrDefault(user => user.Username == username));

    public Task<(IReadOnlyList<User> Items, int TotalCount)> ListAsync(
        int skip,
        int take,
        CancellationToken ct = default)
    {
        IReadOnlyList<User> page = _users.Skip(skip).Take(take).ToList();
        return Task.FromResult((page, _users.Count));
    }
}
