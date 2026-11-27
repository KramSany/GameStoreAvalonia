using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using GameStore.Application.Abstractions.Payments;
using GameStore.Application.Common.Exceptions;
using Microsoft.Extensions.Options;

namespace GameStore.Infrastructure.Payments;

/// <summary>
/// ЮMoney (бывшие Яндекс.Деньги), сценарий quickpay: формируем ссылку на оплату,
/// результат получаем подписанным HTTP-уведомлением (sha1).
/// </summary>
public sealed class YooMoneyPaymentProvider : IPaymentProvider
{
    public const string ProviderName = "yoomoney";

    private readonly YooMoneyOptions _options;

    public YooMoneyPaymentProvider(IOptions<PaymentOptions> options)
    {
        _options = options.Value.YooMoney;
    }

    public string Name => ProviderName;

    public string DisplayName => "ЮMoney";

    public bool IsConfigured => _options.IsConfigured;

    // Уведомления ЮMoney подписаны sha1 — доверяем им без повторного запроса.
    public bool RequiresServerSideVerification => false;

    public Task<PaymentInitResult> CreatePaymentAsync(
        PaymentRequest request,
        CancellationToken ct = default)
    {
        EnsureConfigured();

        // label — наш идентификатор платежа: по нему находим заказ в вебхуке.
        var label = request.OrderId.ToString("N");
        var successUrl = string.IsNullOrWhiteSpace(request.ReturnUrl) ? _options.ReturnUrl : request.ReturnUrl;

        var query = new Dictionary<string, string>
        {
            ["receiver"] = _options.Receiver!,
            ["quickpay-form"] = "shop",
            ["targets"] = request.Description,
            ["paymentType"] = "AC",
            ["sum"] = request.Amount.ToString("0.00", CultureInfo.InvariantCulture),
            ["label"] = label,
            ["successURL"] = successUrl
        };

        var queryString = string.Join(
            "&",
            query.Select(pair =>
                $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));

        return Task.FromResult(new PaymentInitResult(
            label,
            $"{_options.QuickPayUrl}?{queryString}",
            PaymentStatus.Pending));
    }

    public Task<PaymentInfo> GetPaymentAsync(string providerPaymentId, CancellationToken ct = default) =>
        Task.FromException<PaymentInfo>(new PaymentException(
            "ЮMoney не отдаёт статус платежа без OAuth-токена: используйте HTTP-уведомления."));

    public Task<RefundResult> RefundAsync(
        string providerPaymentId,
        decimal amount,
        CancellationToken ct = default) =>
        Task.FromException<RefundResult>(new PaymentException(
            "Возврат для ЮMoney оформляется в личном кабинете получателя."));

    public PaymentNotification? ParseNotification(
        string rawBody,
        IReadOnlyDictionary<string, string> headers)
    {
        // Без секрета проверить подпись нельзя — такое уведомление принимать опасно.
        if (string.IsNullOrWhiteSpace(_options.Secret))
        {
            return null;
        }

        var fields = ParseForm(rawBody);

        if (!fields.TryGetValue("sha1_hash", out var hash) || string.IsNullOrWhiteSpace(hash))
        {
            return null;
        }

        if (!fields.TryGetValue("label", out var label) || string.IsNullOrWhiteSpace(label))
        {
            return null;
        }

        var token = string.Join(
            '&',
            Field(fields, "notification_type"),
            Field(fields, "operation_id"),
            Field(fields, "amount"),
            Field(fields, "currency"),
            Field(fields, "datetime"),
            Field(fields, "sender"),
            Field(fields, "codepro"),
            _options.Secret,
            label);

        var expected = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();
        var actual = hash.Trim().ToLowerInvariant();

        if (expected.Length != actual.Length
            || !CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(expected),
                Encoding.ASCII.GetBytes(actual)))
        {
            return null;
        }

        decimal? amount = decimal.TryParse(
            Field(fields, "amount"),
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var parsedAmount)
            ? parsedAmount
            : null;

        return new PaymentNotification(label, PaymentStatus.Succeeded, amount, "payment.succeeded");
    }

    private void EnsureConfigured()
    {
        if (!IsConfigured)
        {
            throw new PaymentException(
                "ЮMoney не настроен: заполните Payments:YooMoney:Receiver (номер кошелька).");
        }
    }

    private static string Field(IReadOnlyDictionary<string, string> fields, string key) =>
        fields.TryGetValue(key, out var value) ? value : string.Empty;

    private static Dictionary<string, string> ParseForm(string body)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(body))
        {
            return result;
        }

        foreach (var pair in body.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separatorIndex = pair.IndexOf('=');

            if (separatorIndex < 0)
            {
                result[Decode(pair)] = string.Empty;
                continue;
            }

            result[Decode(pair[..separatorIndex])] = Decode(pair[(separatorIndex + 1)..]);
        }

        return result;
    }

    private static string Decode(string value) =>
        Uri.UnescapeDataString(value.Replace('+', ' '));
}
