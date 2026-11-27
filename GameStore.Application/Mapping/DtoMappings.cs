using GameStore.Contracts.Games;
using GameStore.Contracts.Orders;
using GameStore.Contracts.Users;
using GameStore.Domain.Entities;
using DomainOrderStatus = GameStore.Domain.Enums.OrderStatus;
using ContractOrderStatus = GameStore.Contracts.Orders.OrderStatus;

namespace GameStore.Application.Mapping;

/// <summary>Единое место преобразования доменных сущностей в контракты API.</summary>
public static class DtoMappings
{
    public static GameDto ToDto(this Game game) => new()
    {
        Id = game.Id,
        Name = game.Name,
        Genre = game.Genre,
        Price = game.Price,
        IsActive = game.IsActive
    };

    public static GameDetailsDto ToDetailsDto(this Game game) => new()
    {
        Id = game.Id,
        Name = game.Name,
        Genre = game.Genre,
        Description = game.Description,
        Price = game.Price,
        IsActive = game.IsActive,
        CreatedAtUtc = game.CreatedAtUtc
    };

    public static UserDto ToDto(this User user) => new()
    {
        Id = user.Id,
        Username = user.Username,
        CreatedAtUtc = user.CreatedAtUtc
    };

    public static AuthResultDto ToAuthResult(this User user) => new()
    {
        UserId = user.Id,
        Username = user.Username
    };

    public static OrderDto ToDto(this Order order) => new()
    {
        Id = order.Id,
        UserId = order.UserId,
        Status = order.Status.ToContract(),
        TotalAmount = order.TotalAmount,
        Currency = order.Currency,
        CreatedAtUtc = order.CreatedAtUtc,
        PaidAtUtc = order.PaidAtUtc,
        PaymentProvider = order.PaymentProvider,
        FailureReason = order.FailureReason,
        Items = order.Items
            .Select(item => new OrderItemDto
            {
                GameId = item.GameId,
                GameName = item.GameName,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                TotalPrice = item.TotalPrice
            })
            .ToList()
    };

    public static ContractOrderStatus ToContract(this DomainOrderStatus status) => status switch
    {
        DomainOrderStatus.Pending => ContractOrderStatus.Pending,
        DomainOrderStatus.AwaitingPayment => ContractOrderStatus.AwaitingPayment,
        DomainOrderStatus.Paid => ContractOrderStatus.Paid,
        DomainOrderStatus.Failed => ContractOrderStatus.Failed,
        DomainOrderStatus.Cancelled => ContractOrderStatus.Cancelled,
        DomainOrderStatus.Refunded => ContractOrderStatus.Refunded,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Неизвестный статус заказа.")
    };
}
