using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using GameStore.Application.Abstractions.Payments;
using GameStore.Infrastructure.Payments;
using Microsoft.Extensions.Options;
using Xunit;

namespace GameStore.Tests.Infrastructure;

public class MockPaymentProviderTests
{
    private readonly MockPaymentStore _store = new();
    private readonly MockPaymentProvider _provider;

    public MockPaymentProviderTests()
    {
        _provider = new MockPaymentProvider(
            _store,
            Options.Create(new PaymentOptions
            {
                Mock = new MockPaymentOptions { Enabled = true, PublicBaseUrl = "http://api.test/" }
            }));
    }

    [Fact]
    public async Task Create_payment_returns_checkout_url_and_pending_status()
    {
        var orderId = Guid.NewGuid();

        var result = await _provider.CreatePaymentAsync(
            new PaymentRequest(orderId, 150m, "RUB", "Оплата заказа", null));

        result.Status.Should().Be(PaymentStatus.Pending);
        result.ProviderPaymentId.Should().StartWith("mock_");
        result.ConfirmationUrl.Should().StartWith("http://api.test/api/v1/payments/mock/checkout/mock_");
    }

    [Fact]
    public async Task Notification_updates_payment_state()
    {
        var orderId = Guid.NewGuid();
        var created = await _provider.CreatePaymentAsync(
            new PaymentRequest(orderId, 150m, "RUB", "Оплата заказа", null));

        var json = JsonSerializer.Serialize(new
        {
            providerPaymentId = created.ProviderPaymentId,
            status = "succeeded",
            amount = 150m
        });

        var notification = _provider.ParseNotification(json, new Dictionary<string, string>());

        notification.Should().NotBeNull();
        notification!.Status.Should().Be(PaymentStatus.Succeeded);

        var info = await _provider.GetPaymentAsync(created.ProviderPaymentId);
        info.Status.Should().Be(PaymentStatus.Succeeded);
        info.Amount.Should().Be(150m);
    }

    [Fact]
    public void Malformed_notification_is_rejected()
    {
        _provider.ParseNotification("not-a-json", new Dictionary<string, string>()).Should().BeNull();
        _provider.ParseNotification("""{"status":"unknown"}""", new Dictionary<string, string>()).Should().BeNull();
    }
}

public class YooMoneyPaymentProviderTests
{
    private const string Receiver = "4100111111111111";
    private const string Secret = "test-secret";
    private const string Label = "abcdef123456";

    private readonly YooMoneyPaymentProvider _provider = new(
        Options.Create(new PaymentOptions
        {
            YooMoney = new YooMoneyOptions { Receiver = Receiver, Secret = Secret }
        }));

    [Fact]
    public async Task Create_payment_builds_quickpay_link_with_label_and_amount()
    {
        var orderId = Guid.Parse("12345678-1234-1234-1234-1234567890ab");

        var result = await _provider.CreatePaymentAsync(
            new PaymentRequest(orderId, 1999.5m, "RUB", "Оплата заказа", "https://shop.test/ok"));

        result.ProviderPaymentId.Should().Be(orderId.ToString("N"));
        result.Status.Should().Be(PaymentStatus.Pending);
        result.ConfirmationUrl.Should().Contain("receiver=" + Receiver);
        result.ConfirmationUrl.Should().Contain("sum=1999.50");
        result.ConfirmationUrl.Should().Contain("label=" + orderId.ToString("N"));
    }

    [Fact]
    public void Notification_with_valid_signature_is_accepted()
    {
        var body = BuildNotification("100.00");

        var notification = _provider.ParseNotification(body, new Dictionary<string, string>());

        notification.Should().NotBeNull();
        notification!.ProviderPaymentId.Should().Be(Label);
        notification.Status.Should().Be(PaymentStatus.Succeeded);
        notification.Amount.Should().Be(100.00m);
    }

    [Fact]
    public void Notification_with_tampered_amount_is_rejected()
    {
        var body = BuildNotification("100.00").Replace("amount=100.00", "amount=100000.00");

        _provider.ParseNotification(body, new Dictionary<string, string>()).Should().BeNull();
    }

    [Fact]
    public void Notification_rejected_when_secret_is_not_configured()
    {
        var provider = new YooMoneyPaymentProvider(
            Options.Create(new PaymentOptions
            {
                YooMoney = new YooMoneyOptions { Receiver = Receiver, Secret = null }
            }));

        provider.ParseNotification(BuildNotification("100.00"), new Dictionary<string, string>())
            .Should().BeNull();
    }

    [Fact]
    public async Task Status_and_refund_are_not_supported_without_oauth()
    {
        await FluentActions
            .Awaiting(() => _provider.GetPaymentAsync("label"))
            .Should().ThrowAsync<GameStore.Application.Common.Exceptions.PaymentException>();

        await FluentActions
            .Awaiting(() => _provider.RefundAsync("label", 100m))
            .Should().ThrowAsync<GameStore.Application.Common.Exceptions.PaymentException>();
    }

    private static string BuildNotification(string amount)
    {
        const string datetime = "2026-01-15T12:00:00Z";
        const string operationId = "1234567890";

        var token = string.Join(
            '&',
            "p2p-incoming",
            operationId,
            amount,
            "643",
            datetime,
            Receiver,
            "false",
            Secret,
            Label);

        var hash = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

        return $"notification_type=p2p-incoming&operation_id={operationId}" +
               $"&amount={amount}&currency=643" +
               $"&datetime=2026-01-15T12%3A00%3A00Z&sender={Receiver}" +
               $"&codepro=false&label={Label}&sha1_hash={hash}";
    }
}

public class YooKassaPaymentProviderTests
{
    private readonly YooKassaPaymentProvider _provider = new(
        new HttpClient(),
        Options.Create(new PaymentOptions
        {
            YooKassa = new YooKassaOptions { ShopId = "shop", SecretKey = "secret" }
        }));

    [Fact]
    public void Payment_succeeded_notification_is_parsed()
    {
        const string body = """
            {
              "type": "notification",
              "event": "payment.succeeded",
              "object": {
                "id": "2f1a0d3e-000f-5000-8000-1a2b3c4d5e6f",
                "status": "succeeded",
                "amount": { "value": "1999.00", "currency": "RUB" }
              }
            }
            """;

        var notification = _provider.ParseNotification(body, new Dictionary<string, string>());

        notification.Should().NotBeNull();
        notification!.ProviderPaymentId.Should().Be("2f1a0d3e-000f-5000-8000-1a2b3c4d5e6f");
        notification.Status.Should().Be(PaymentStatus.Succeeded);
        notification.Amount.Should().Be(1999.00m);
        notification.EventName.Should().Be("payment.succeeded");
    }

    [Fact]
    public void Garbage_notification_is_rejected()
    {
        _provider.ParseNotification("{}", new Dictionary<string, string>()).Should().BeNull();
        _provider.ParseNotification("not-json", new Dictionary<string, string>()).Should().BeNull();
    }
}
