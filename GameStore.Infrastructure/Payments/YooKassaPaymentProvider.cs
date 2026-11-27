using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GameStore.Application.Abstractions.Payments;
using GameStore.Application.Common.Exceptions;
using Microsoft.Extensions.Options;

namespace GameStore.Infrastructure.Payments;

/// <summary>
/// ЮKassa (api.yookassa.ru/v3). Реализованы создание платежа, проверка статуса и возврат.
/// Вебхуки ЮKassa не подписывает, поэтому статус всегда перепроверяется через API.
/// </summary>
public sealed class YooKassaPaymentProvider : IPaymentProvider
{
    public const string ProviderName = "yookassa";

    private readonly HttpClient _httpClient;
    private readonly YooKassaOptions _options;

    public YooKassaPaymentProvider(HttpClient httpClient, IOptions<PaymentOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value.YooKassa;
    }

    public string Name => ProviderName;

    public string DisplayName => "ЮKassa";

    public bool IsConfigured => _options.IsConfigured;

    public bool RequiresServerSideVerification => true;

    private string BaseUrl => _options.ApiBaseUrl.TrimEnd('/');

    public async Task<PaymentInitResult> CreatePaymentAsync(
        PaymentRequest request,
        CancellationToken ct = default)
    {
        EnsureConfigured();

        var body = new
        {
            amount = new
            {
                value = request.Amount.ToString("0.00", CultureInfo.InvariantCulture),
                currency = request.Currency
            },
            capture = true,
            confirmation = new
            {
                type = "redirect",
                return_url = string.IsNullOrWhiteSpace(request.ReturnUrl) ? _options.ReturnUrl : request.ReturnUrl
            },
            description = request.Description,
            metadata = new Dictionary<string, string> { ["order_id"] = request.OrderId.ToString("N") }
        };

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/payments")
        {
            Content = JsonContent.Create(body)
        };
        httpRequest.Headers.Authorization = BuildAuthorizationHeader();

        // Ключ идемпотентности обязателен: защищает от двойного списания при ретраях.
        httpRequest.Headers.Add("Idempotence-Key", request.OrderId.ToString("N"));

        var payload = await SendAsync(httpRequest, ct);
        var payment = ParsePayment(payload)
                      ?? throw new PaymentException("ЮKassa вернула ответ в неизвестном формате.");

        return new PaymentInitResult(
            payment.Id,
            payment.ConfirmationUrl ?? string.Empty,
            MapStatus(payment.Status));
    }

    public async Task<PaymentInfo> GetPaymentAsync(string providerPaymentId, CancellationToken ct = default)
    {
        EnsureConfigured();

        using var httpRequest = new HttpRequestMessage(
            HttpMethod.Get,
            $"{BaseUrl}/payments/{Uri.EscapeDataString(providerPaymentId)}");
        httpRequest.Headers.Authorization = BuildAuthorizationHeader();

        var payload = await SendAsync(httpRequest, ct);
        var payment = ParsePayment(payload)
                      ?? throw new PaymentException("ЮKassa вернула ответ в неизвестном формате.");

        return new PaymentInfo(
            payment.Id,
            MapStatus(payment.Status),
            payment.Amount,
            payment.Currency,
            payment.ConfirmationUrl,
            payment.CancellationReason);
    }

    public async Task<RefundResult> RefundAsync(
        string providerPaymentId,
        decimal amount,
        CancellationToken ct = default)
    {
        EnsureConfigured();

        var body = new
        {
            payment_id = providerPaymentId,
            amount = new
            {
                value = amount.ToString("0.00", CultureInfo.InvariantCulture),
                currency = "RUB"
            }
        };

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/refunds")
        {
            Content = JsonContent.Create(body)
        };
        httpRequest.Headers.Authorization = BuildAuthorizationHeader();
        httpRequest.Headers.Add("Idempotence-Key", $"refund-{providerPaymentId}");

        var payload = await SendAsync(httpRequest, ct);

        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            var refundId = root.TryGetProperty("id", out var id) ? id.GetString() ?? string.Empty : string.Empty;
            var status = root.TryGetProperty("status", out var s) ? s.GetString() ?? string.Empty : string.Empty;

            var refundStatus = status switch
            {
                "succeeded" => PaymentStatus.Refunded,
                "canceled" => PaymentStatus.Canceled,
                _ => PaymentStatus.Pending
            };

            return new RefundResult(refundId, refundStatus, amount);
        }
        catch (JsonException ex)
        {
            throw new PaymentException("ЮKassa вернула ответ в неизвестном формате.", ex);
        }
    }

    public PaymentNotification? ParseNotification(string rawBody, IReadOnlyDictionary<string, string> headers)
    {
        // Подписи нет, поэтому доверяем только идентификатору платежа и событию,
        // а фактический статус берём из GetPaymentAsync.
        try
        {
            using var document = JsonDocument.Parse(rawBody);
            var root = document.RootElement;

            var eventName = root.TryGetProperty("event", out var eventElement)
                ? eventElement.GetString()
                : null;

            if (string.IsNullOrWhiteSpace(eventName) || !root.TryGetProperty("object", out var paymentObject))
            {
                return null;
            }

            var paymentId = paymentObject.TryGetProperty("id", out var idElement)
                ? idElement.GetString()
                : null;

            if (string.IsNullOrWhiteSpace(paymentId))
            {
                return null;
            }

            decimal? amount = null;
            if (paymentObject.TryGetProperty("amount", out var amountElement)
                && amountElement.TryGetProperty("value", out var valueElement)
                && decimal.TryParse(
                    valueElement.GetString(),
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out var parsedAmount))
            {
                amount = parsedAmount;
            }

            var status = eventName switch
            {
                "payment.succeeded" => PaymentStatus.Succeeded,
                "payment.canceled" => PaymentStatus.Canceled,
                "refund.succeeded" => PaymentStatus.Refunded,
                _ => PaymentStatus.Pending
            };

            return new PaymentNotification(paymentId, status, amount, eventName);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<string> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        using var response = await _httpClient.SendAsync(request, ct);
        var payload = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            throw new PaymentException(
                $"ЮKassa вернула {(int)response.StatusCode} {response.ReasonPhrase}: {payload}");
        }

        return payload;
    }

    private AuthenticationHeaderValue BuildAuthorizationHeader()
    {
        var raw = $"{_options.ShopId}:{_options.SecretKey}";
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(raw));
        return new AuthenticationHeaderValue("Basic", encoded);
    }

    private void EnsureConfigured()
    {
        if (!IsConfigured)
        {
            throw new PaymentException(
                "ЮKassa не настроена: заполните Payments:YooKassa:ShopId и Payments:YooKassa:SecretKey.");
        }
    }

    private static PaymentStatus MapStatus(string status) => status switch
    {
        "pending" => PaymentStatus.Pending,
        "waiting_for_capture" => PaymentStatus.Pending,
        "succeeded" => PaymentStatus.Succeeded,
        "canceled" => PaymentStatus.Canceled,
        _ => PaymentStatus.Unknown
    };

    private static ParsedPayment? ParsePayment(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;

            var id = root.TryGetProperty("id", out var idElement) ? idElement.GetString() : null;
            if (string.IsNullOrWhiteSpace(id))
            {
                return null;
            }

            var status = root.TryGetProperty("status", out var statusElement)
                ? statusElement.GetString() ?? string.Empty
                : string.Empty;

            var amount = 0m;
            var currency = "RUB";

            if (root.TryGetProperty("amount", out var amountElement))
            {
                if (amountElement.TryGetProperty("value", out var valueElement)
                    && decimal.TryParse(
                        valueElement.GetString(),
                        NumberStyles.Number,
                        CultureInfo.InvariantCulture,
                        out var parsedAmount))
                {
                    amount = parsedAmount;
                }

                if (amountElement.TryGetProperty("currency", out var currencyElement))
                {
                    currency = currencyElement.GetString() ?? currency;
                }
            }

            string? confirmationUrl = null;
            if (root.TryGetProperty("confirmation", out var confirmationElement)
                && confirmationElement.TryGetProperty("confirmation_url", out var urlElement))
            {
                confirmationUrl = urlElement.GetString();
            }

            string? cancellationReason = null;
            if (root.TryGetProperty("cancellation_details", out var detailsElement)
                && detailsElement.TryGetProperty("reason", out var reasonElement))
            {
                cancellationReason = reasonElement.GetString();
            }

            return new ParsedPayment(id, status, amount, currency, confirmationUrl, cancellationReason);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record ParsedPayment(
        string Id,
        string Status,
        decimal Amount,
        string Currency,
        string? ConfirmationUrl,
        string? CancellationReason);
}
