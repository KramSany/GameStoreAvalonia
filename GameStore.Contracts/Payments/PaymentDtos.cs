using GameStore.Contracts.Orders;

namespace GameStore.Contracts.Payments;

/// <summary>Запрос на инициализацию оплаты заказа.</summary>
public sealed class InitiatePaymentDto
{
    /// <summary>Имя провайдера (yookassa / yoomoney / mock). null — провайдер по умолчанию из настроек.</summary>
    public string? Provider { get; init; }

    /// <summary>Куда вернуть пользователя после оплаты (для redirect-сценариев).</summary>
    public string? ReturnUrl { get; init; }
}

/// <summary>Ответ на инициализацию оплаты: ссылка/форма, которую нужно показать пользователю.</summary>
public sealed class PaymentInitiatedDto
{
    public Guid OrderId { get; init; }

    public string Provider { get; init; } = string.Empty;

    public string ProviderPaymentId { get; init; } = string.Empty;

    public string ConfirmationUrl { get; init; } = string.Empty;

    public OrderStatus Status { get; init; }
}

/// <summary>Текущий статус платежа (запрашивается клиентом после возврата со страницы оплаты).</summary>
public sealed class PaymentStatusDto
{
    public Guid OrderId { get; init; }

    public string Provider { get; init; } = string.Empty;

    public string ProviderPaymentId { get; init; } = string.Empty;

    public OrderStatus Status { get; init; }

    public bool IsPaid { get; init; }

    public decimal Amount { get; init; }

    public string? FailureReason { get; init; }
}

/// <summary>Информация о доступном провайдере — для выбора способа оплаты в UI.</summary>
public sealed class PaymentProviderInfoDto
{
    public string Name { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public bool IsConfigured { get; init; }

    public bool IsDefault { get; init; }
}
