using GameStore.Domain.Enums;
using GameStore.Domain.Exceptions;

namespace GameStore.Domain.Entities;

/// <summary>
/// Заказ — корень агрегата. Сумма всегда считается из позиций, а не приходит от клиента:
/// иначе покупатель мог бы подменить цену в запросе.
/// </summary>
public class Order
{
    public const string DefaultCurrency = "RUB";
    public const int MaxItems = 50;

    private readonly List<OrderItem> _items = new();

    // Для EF Core.
    private Order()
    {
        Currency = DefaultCurrency;
        Items = _items;
    }

    private Order(int userId, DateTime nowUtc)
    {
        Id = Guid.NewGuid();
        UserId = userId;
        Status = OrderStatus.Pending;
        CreatedAtUtc = nowUtc;
        Currency = DefaultCurrency;
        Items = _items;
    }

    public Guid Id { get; private set; }

    public int UserId { get; private set; }

    public OrderStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime? PaidAtUtc { get; private set; }

    /// <summary>Имя платёжного провайдера, через который идёт оплата (yookassa / yoomoney / mock).</summary>
    public string? PaymentProvider { get; private set; }

    /// <summary>Идентификатор платежа на стороне провайдера.</summary>
    public string? ProviderPaymentId { get; private set; }

    public string? FailureReason { get; private set; }

    public string Currency { get; private set; }

    public ICollection<OrderItem> Items { get; private set; }

    public decimal TotalAmount => _items.Sum(item => item.TotalPrice);

    public bool CanBePaid => Status is OrderStatus.Pending or OrderStatus.Failed;

    public static Order Create(int userId, DateTime nowUtc)
    {
        if (userId <= 0)
        {
            throw new DomainException("Заказ должен принадлежать пользователю.");
        }

        return new Order(userId, nowUtc);
    }

    /// <summary>Добавляет игру в заказ. Повторное добавление той же игры запрещено.</summary>
    public void AddItem(int gameId, string gameName, decimal unitPrice, int quantity = 1)
    {
        if (Status != OrderStatus.Pending)
        {
            throw new DomainException("Изменять можно только заказ в статусе «создан».");
        }

        if (_items.Count >= MaxItems)
        {
            throw new DomainException($"В заказе не может быть больше {MaxItems} позиций.");
        }

        if (_items.Any(item => item.GameId == gameId))
        {
            throw new DomainException("Эта игра уже есть в заказе.");
        }

        _items.Add(new OrderItem(gameId, gameName, unitPrice, quantity));
    }

    /// <summary>Платёж создан у провайдера: фиксируем его идентификатор для сверки и вебхуков.</summary>
    public void StartPayment(string provider, string providerPaymentId)
    {
        if (string.IsNullOrWhiteSpace(provider))
        {
            throw new DomainException("Не указан платёжный провайдер.");
        }

        if (string.IsNullOrWhiteSpace(providerPaymentId))
        {
            throw new DomainException("Провайдер не вернул идентификатор платежа.");
        }

        if (!CanBePaid)
        {
            throw new DomainException($"Нельзя начать оплату заказа в статусе «{Status}».");
        }

        if (_items.Count == 0)
        {
            throw new DomainException("Нельзя оплатить пустой заказ.");
        }

        PaymentProvider = provider.Trim();
        ProviderPaymentId = providerPaymentId.Trim();
        Status = OrderStatus.AwaitingPayment;
        FailureReason = null;
        PaidAtUtc = null;
    }

    /// <summary>Провайдер подтвердил оплату (вебхук или ручная проверка статуса).</summary>
    public void MarkPaid(DateTime paidAtUtc)
    {
        if (Status == OrderStatus.Paid)
        {
            // Идемпотентность: повторный вебхук не должен ломать заказ.
            return;
        }

        if (Status is not (OrderStatus.AwaitingPayment or OrderStatus.Pending or OrderStatus.Failed))
        {
            throw new DomainException($"Нельзя оплатить заказ в статусе «{Status}».");
        }

        Status = OrderStatus.Paid;
        PaidAtUtc = paidAtUtc;
        FailureReason = null;
    }

    public void MarkFailed(string? reason)
    {
        if (Status == OrderStatus.Paid)
        {
            throw new DomainException("Оплаченный заказ нельзя перевести в «не оплачен».");
        }

        if (Status == OrderStatus.Refunded)
        {
            throw new DomainException("Возвращённый заказ нельзя изменить.");
        }

        Status = OrderStatus.Failed;
        FailureReason = reason;
    }

    public void Cancel()
    {
        if (Status == OrderStatus.Paid)
        {
            throw new DomainException("Оплаченный заказ нельзя отменить — оформите возврат.");
        }

        if (Status == OrderStatus.Refunded)
        {
            throw new DomainException("Заказ уже возвращён.");
        }

        Status = OrderStatus.Cancelled;
    }

    /// <summary>Возврат денег. Разрешён только для оплаченного заказа.</summary>
    public void MarkRefunded()
    {
        if (Status != OrderStatus.Paid)
        {
            throw new DomainException("Возврат возможен только для оплаченного заказа.");
        }

        Status = OrderStatus.Refunded;
    }
}
