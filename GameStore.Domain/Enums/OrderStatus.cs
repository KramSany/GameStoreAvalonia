namespace GameStore.Domain.Enums;

/// <summary>Жизненный цикл заказа.</summary>
public enum OrderStatus
{
    /// <summary>Создан, оплата ещё не инициирована.</summary>
    Pending = 0,

    /// <summary>Платёж создан у провайдера, ждём подтверждения.</summary>
    AwaitingPayment = 1,

    /// <summary>Оплачен (подтверждено провайдером).</summary>
    Paid = 2,

    /// <summary>Оплата не прошла / отменена платёжной системой.</summary>
    Failed = 3,

    /// <summary>Отменён пользователем до оплаты.</summary>
    Cancelled = 4,

    /// <summary>Деньги возвращены покупателю.</summary>
    Refunded = 5
}
