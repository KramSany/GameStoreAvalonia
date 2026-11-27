using GameStore.Domain.Exceptions;

namespace GameStore.Domain.Entities;

/// <summary>Позиция заказа. Цена фиксируется в момент оформления и не меняется вместе с каталогом.</summary>
public class OrderItem
{
    // Для EF Core.
    private OrderItem()
    {
        GameName = string.Empty;
    }

    internal OrderItem(int gameId, string gameName, decimal unitPrice, int quantity)
    {
        if (gameId <= 0)
        {
            throw new DomainException("Идентификатор игры обязателен.");
        }

        if (string.IsNullOrWhiteSpace(gameName))
        {
            throw new DomainException("Название игры обязательно.");
        }

        if (unitPrice < 0)
        {
            throw new DomainException("Цена не может быть отрицательной.");
        }

        if (quantity is < 1 or > 100)
        {
            throw new DomainException("Количество должно быть от 1 до 100.");
        }

        GameId = gameId;
        GameName = gameName.Trim();
        UnitPrice = decimal.Round(unitPrice, 2, MidpointRounding.AwayFromZero);
        Quantity = quantity;
    }

    public int Id { get; private set; }

    public Guid OrderId { get; private set; }

    public int GameId { get; private set; }

    public string GameName { get; private set; }

    public decimal UnitPrice { get; private set; }

    public int Quantity { get; private set; }

    public decimal TotalPrice => decimal.Round(UnitPrice * Quantity, 2, MidpointRounding.AwayFromZero);
}
