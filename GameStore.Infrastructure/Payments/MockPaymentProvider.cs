using System.Collections.Concurrent;
using System.Text.Json;
using GameStore.Application.Abstractions.Payments;
using GameStore.Application.Common.Exceptions;
using Microsoft.Extensions.Options;

namespace GameStore.Infrastructure.Payments;

/// <summary>Тестовый платёж: живёт в памяти, нужен для локальной разработки и демонстрации.</summary>
public sealed record MockPayment(
    string PaymentId,
    Guid OrderId,
    decimal Amount,
    string Currency,
    PaymentStatus Status);

/// <summary>Состояние тестовых платежей (singleton).</summary>
public sealed class MockPaymentStore
{
    private readonly ConcurrentDictionary<string, MockPayment> _payments = new(StringComparer.Ordinal);

    public MockPayment Add(Guid orderId, decimal amount, string currency)
    {
        var payment = new MockPayment(
            $"mock_{Guid.NewGuid():N}",
            orderId,
            amount,
            currency,
            PaymentStatus.Pending);

        _payments[payment.PaymentId] = payment;
        return payment;
    }

    public MockPayment? Get(string paymentId) =>
        _payments.TryGetValue(paymentId, out var payment) ? payment : null;

    public MockPayment? SetStatus(string paymentId, PaymentStatus status)
    {
        if (!_payments.TryGetValue(paymentId, out var payment))
        {
            return null;
        }

        var updated = payment with { Status = status };
        _payments[paymentId] = updated;
        return updated;
    }
}

/// <summary>
/// Тестовая касса. Ссылка ведёт на страницу-заглушку API, которая отправляет
/// такой же вебхук, как настоящий провайдер — поэтому весь путь оплаты проверяется целиком.
/// </summary>
public sealed class MockPaymentProvider : IPaymentProvider
{
    public const string ProviderName = "mock";

    private readonly MockPaymentStore _store;
    private readonly PaymentOptions _options;

    public MockPaymentProvider(MockPaymentStore store, IOptions<PaymentOptions> options)
    {
        _store = store;
        _options = options.Value;
    }

    public string Name => ProviderName;

    public string DisplayName => "Тестовая оплата (Mock)";

    public bool IsConfigured => _options.Mock.Enabled;

    // Уведомление не подписано — статус перепроверяется в MockPaymentStore.
    public bool RequiresServerSideVerification => true;

    public Task<PaymentInitResult> CreatePaymentAsync(PaymentRequest request, CancellationToken ct = default)
    {
        var payment = _store.Add(request.OrderId, request.Amount, request.Currency);
        var baseUrl = _options.Mock.PublicBaseUrl.TrimEnd('/');

        return Task.FromResult(new PaymentInitResult(
            payment.PaymentId,
            $"{baseUrl}/api/v1/payments/mock/checkout/{payment.PaymentId}",
            PaymentStatus.Pending));
    }

    public Task<PaymentInfo> GetPaymentAsync(string providerPaymentId, CancellationToken ct = default)
    {
        var payment = _store.Get(providerPaymentId);

        return Task.FromResult(payment is null
            ? new PaymentInfo(providerPaymentId, PaymentStatus.Unknown, 0m, "RUB")
            : new PaymentInfo(payment.PaymentId, payment.Status, payment.Amount, payment.Currency));
    }

    public Task<RefundResult> RefundAsync(string providerPaymentId, decimal amount, CancellationToken ct = default)
    {
        var payment = _store.SetStatus(providerPaymentId, PaymentStatus.Refunded)
                      ?? throw new PaymentException("Тестовый платёж не найден — возврат невозможен.");

        return Task.FromResult(new RefundResult($"mockrefund_{Guid.NewGuid():N}", payment.Status, amount));
    }

    public PaymentNotification? ParseNotification(string rawBody, IReadOnlyDictionary<string, string> headers)
    {
        try
        {
            using var document = JsonDocument.Parse(rawBody);
            var root = document.RootElement;

            var paymentId = root.TryGetProperty("providerPaymentId", out var idElement)
                ? idElement.GetString()
                : null;

            var statusText = root.TryGetProperty("status", out var statusElement)
                ? statusElement.GetString()
                : null;

            decimal? amount = root.TryGetProperty("amount", out var amountElement)
                              && amountElement.TryGetDecimal(out var parsedAmount)
                ? parsedAmount
                : null;

            if (string.IsNullOrWhiteSpace(paymentId) || string.IsNullOrWhiteSpace(statusText))
            {
                return null;
            }

            var status = statusText.Trim().ToLowerInvariant() switch
            {
                "succeeded" or "success" => PaymentStatus.Succeeded,
                "canceled" or "cancelled" => PaymentStatus.Canceled,
                "pending" => PaymentStatus.Pending,
                "refunded" => PaymentStatus.Refunded,
                _ => PaymentStatus.Unknown
            };

            if (status == PaymentStatus.Unknown)
            {
                return null;
            }

            _store.SetStatus(paymentId, status);

            return new PaymentNotification(paymentId, status, amount, statusText);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
