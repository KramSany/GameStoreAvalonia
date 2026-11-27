using GameStore.Application.Abstractions;
using GameStore.Application.Abstractions.Repositories;
using GameStore.Application.Common.Exceptions;
using GameStore.Application.Mapping;
using GameStore.Contracts.Common;
using GameStore.Contracts.Orders;
using GameStore.Domain.Entities;
using DomainOrderStatus = GameStore.Domain.Enums.OrderStatus;

namespace GameStore.Application.Services;

public sealed class OrderService : IOrderService
{
    private const int MaxPageSize = 100;

    private readonly IOrderRepository _orders;
    private readonly IGameRepository _games;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public OrderService(
        IOrderRepository orders,
        IGameRepository games,
        IUnitOfWork unitOfWork,
        IClock clock)
    {
        _orders = orders;
        _games = games;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<OrderDto> CreateAsync(int userId, CreateOrderDto dto, CancellationToken ct = default)
    {
        if (dto.Items.Count == 0)
        {
            throw new ValidationException("Заказ должен содержать хотя бы одну игру.");
        }

        // Клиент может прислать одну игру несколько раз — складываем количество.
        var requested = dto.Items
            .GroupBy(item => item.GameId)
            .Select(group => new { GameId = group.Key, Quantity = group.Sum(item => item.Quantity) })
            .ToList();

        if (requested.Count > Order.MaxItems)
        {
            throw new ValidationException($"В заказе не может быть больше {Order.MaxItems} позиций.");
        }

        if (requested.Any(item => item.Quantity is < 1 or > 100))
        {
            throw new ValidationException("Количество каждой игры должно быть от 1 до 100.");
        }

        var gameIds = requested.Select(item => item.GameId).ToList();
        var games = (await _games.GetByIdsAsync(gameIds, ct)).ToDictionary(game => game.Id);

        var missing = gameIds.Where(id => !games.ContainsKey(id)).ToList();
        if (missing.Count > 0)
        {
            throw new NotFoundException($"Игры не найдены: {string.Join(", ", missing)}.");
        }

        var order = Order.Create(userId, _clock.UtcNow);

        foreach (var item in requested)
        {
            var game = games[item.GameId];

            if (!game.IsActive)
            {
                throw new ConflictException($"Игра «{game.Name}» недоступна для покупки.");
            }

            // Цена берётся из БД — клиент не может её подменить.
            order.AddItem(game.Id, game.Name, game.Price, item.Quantity);
        }

        _orders.Add(order);
        await _unitOfWork.SaveChangesAsync(ct);

        return order.ToDto();
    }

    public async Task<OrderDto> GetAsync(Guid orderId, int requestingUserId, CancellationToken ct = default)
    {
        var order = await GetOwnedOrderAsync(orderId, requestingUserId, ct);
        return order.ToDto();
    }

    public async Task<PagedResult<OrderDto>> GetUserOrdersAsync(
        int userId,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var (items, totalCount) = await _orders.ListByUserAsync(userId, (page - 1) * pageSize, pageSize, ct);

        return new PagedResult<OrderDto>
        {
            Items = items.Select(order => order.ToDto()).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<OrderDto> CancelAsync(Guid orderId, int userId, CancellationToken ct = default)
    {
        var order = await GetOwnedOrderAsync(orderId, userId, ct);

        if (order.Status == DomainOrderStatus.Paid)
        {
            throw new ConflictException("Оплаченный заказ нельзя отменить — оформите возврат средств.");
        }

        order.Cancel();
        await _unitOfWork.SaveChangesAsync(ct);

        return order.ToDto();
    }

    private async Task<Order> GetOwnedOrderAsync(Guid orderId, int userId, CancellationToken ct)
    {
        var order = await _orders.GetWithItemsAsync(orderId, ct)
                    ?? throw NotFoundException.For("Заказ", orderId);

        if (order.UserId != userId)
        {
            throw new ForbiddenException("Заказ принадлежит другому пользователю.");
        }

        return order;
    }
}
