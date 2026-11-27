using System.ComponentModel.DataAnnotations;

namespace GameStore.Contracts.Orders;

/// <summary>Статус заказа в контракте API (не зависит от внутренней модели домена).</summary>
public enum OrderStatus
{
    Pending = 0,
    AwaitingPayment = 1,
    Paid = 2,
    Failed = 3,
    Cancelled = 4,
    Refunded = 5
}

public sealed class CreateOrderDto
{
    [Required]
    [MinLength(1)]
    [MaxLength(50)]
    public List<CreateOrderItemDto> Items { get; init; } = new();
}

public sealed class CreateOrderItemDto
{
    [Range(1, int.MaxValue)]
    public int GameId { get; init; }

    [Range(1, 100)]
    public int Quantity { get; init; } = 1;
}

public sealed class OrderDto
{
    public Guid Id { get; init; }

    public int UserId { get; init; }

    public OrderStatus Status { get; init; }

    public decimal TotalAmount { get; init; }

    public string Currency { get; init; } = "RUB";

    public DateTime CreatedAtUtc { get; init; }

    public DateTime? PaidAtUtc { get; init; }

    public string? PaymentProvider { get; init; }

    public string? FailureReason { get; init; }

    public IReadOnlyList<OrderItemDto> Items { get; init; } = Array.Empty<OrderItemDto>();
}

public sealed class OrderItemDto
{
    public int GameId { get; init; }

    public string GameName { get; init; } = string.Empty;

    public int Quantity { get; init; }

    public decimal UnitPrice { get; init; }

    public decimal TotalPrice { get; init; }
}
