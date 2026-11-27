using GameStore.Contracts.Payments;

namespace GameStore.Application.Services;

/// <summary>
/// Сценарии оплаты. Не знает ни одного конкретного API кассы — работает через <see cref="Abstractions.Payments.IPaymentProvider"/>.
/// </summary>
public interface IPaymentService
{
    IReadOnlyList<PaymentProviderInfoDto> GetProviders();

    /// <summary>Создаёт платёж у выбранного провайдера и возвращает ссылку на страницу оплаты.</summary>
    Task<PaymentInitiatedDto> InitiateAsync(
        Guid orderId,
        int userId,
        InitiatePaymentDto dto,
        CancellationToken ct = default);

    /// <summary>Актуализирует статус платежа у провайдера и, если оплачено, закрывает заказ.</summary>
    Task<PaymentStatusDto> GetStatusAsync(Guid orderId, int userId, CancellationToken ct = default);

    /// <summary>Возврат средств по оплаченному заказу.</summary>
    Task<PaymentStatusDto> RefundAsync(Guid orderId, int userId, CancellationToken ct = default);

    /// <summary>
    /// Обрабатывает вебхук провайдера. Возвращает false, если уведомление не распознано
    /// (неизвестный платёж, плохая подпись, несовпадение суммы).
    /// </summary>
    Task<bool> HandleNotificationAsync(
        string providerName,
        string rawBody,
        IReadOnlyDictionary<string, string> headers,
        CancellationToken ct = default);
}
