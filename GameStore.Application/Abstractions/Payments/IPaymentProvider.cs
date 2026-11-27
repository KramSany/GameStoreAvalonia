namespace GameStore.Application.Abstractions.Payments;

/// <summary>Унифицированный статус платежа, не зависящий от конкретной платёжной системы.</summary>
public enum PaymentStatus
{
    Unknown = 0,
    Pending = 1,
    Succeeded = 2,
    Canceled = 3,
    Refunded = 4
}

/// <summary>Запрос на создание платежа у провайдера.</summary>
public sealed record PaymentRequest(
    Guid OrderId,
    decimal Amount,
    string Currency,
    string Description,
    string? ReturnUrl);

/// <summary>Результат создания платежа: id у провайдера + ссылка на страницу оплаты.</summary>
public sealed record PaymentInitResult(
    string ProviderPaymentId,
    string ConfirmationUrl,
    PaymentStatus Status);

/// <summary>Актуальное состояние платежа у провайдера.</summary>
public sealed record PaymentInfo(
    string ProviderPaymentId,
    PaymentStatus Status,
    decimal Amount,
    string Currency,
    string? ConfirmationUrl = null,
    string? FailureReason = null);

/// <summary>Разобранное уведомление (вебхук) от провайдера.</summary>
public sealed record PaymentNotification(
    string ProviderPaymentId,
    PaymentStatus Status,
    decimal? Amount,
    string? EventName);

/// <summary>Результат возврата средств.</summary>
public sealed record RefundResult(
    string RefundId,
    PaymentStatus Status,
    decimal Amount);

/// <summary>
/// Порт платёжной системы. Чтобы подключить новую кассу (ЮKassa, ЮMoney, Robokassa, Stripe…),
/// достаточно реализовать этот интерфейс и зарегистрировать его в DI — остальной код не меняется.
/// </summary>
public interface IPaymentProvider
{
    /// <summary>Машинное имя (используется в API и БД): yookassa, yoomoney, mock.</summary>
    string Name { get; }

    /// <summary>Человекочитаемое имя для UI.</summary>
    string DisplayName { get; }

    /// <summary>Заполнены ли ключи/реквизиты. Невалидный провайдер нельзя выбрать для оплаты.</summary>
    bool IsConfigured { get; }

    /// <summary>
    /// true — уведомление нельзя считать доверенным источником статуса (провайдер не подписывает вебхуки),
    /// поэтому перед закрытием заказа нужно перепроверить платёж запросом к API провайдера.
    /// </summary>
    bool RequiresServerSideVerification { get; }

    Task<PaymentInitResult> CreatePaymentAsync(PaymentRequest request, CancellationToken ct = default);

    Task<PaymentInfo> GetPaymentAsync(string providerPaymentId, CancellationToken ct = default);

    Task<RefundResult> RefundAsync(string providerPaymentId, decimal amount, CancellationToken ct = default);

    /// <summary>
    /// Разбирает и проверяет подлинность уведомления провайдера.
    /// Возвращает <c>null</c>, если подпись неверна или тело не распознано.
    /// </summary>
    PaymentNotification? ParseNotification(string rawBody, IReadOnlyDictionary<string, string> headers);
}
