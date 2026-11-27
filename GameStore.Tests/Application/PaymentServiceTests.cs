using FluentAssertions;
using GameStore.Application.Abstractions.Payments;
using GameStore.Application.Common.Exceptions;
using GameStore.Application.Services;
using GameStore.Contracts.Payments;
using GameStore.Domain.Entities;
using GameStore.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using DomainOrderStatus = GameStore.Domain.Enums.OrderStatus;

namespace GameStore.Tests.Application;

public class PaymentServiceTests
{
    private readonly InMemoryOrderRepository _orders = new();
    private readonly InMemoryUnitOfWork _unitOfWork = new();
    private readonly FakeClock _clock = new();
    private readonly FakePaymentProvider _provider = new("mock");

    private PaymentService CreateService(FakePaymentProvider? provider = null)
    {
        var registry = new FakePaymentProviderRegistry(provider ?? _provider);
        return new PaymentService(
            _orders,
            _unitOfWork,
            registry,
            _clock,
            NullLogger<PaymentService>.Instance);
    }

    private Order SeedOrder(int userId = 1, decimal price = 100m)
    {
        var order = Order.Create(userId, _clock.UtcNow);
        order.AddItem(1, "Hades", price, 1);
        _orders.Add(order);
        return order;
    }

    [Fact]
    public async Task Initiate_creates_payment_and_switches_order_status()
    {
        var order = SeedOrder();
        var service = CreateService();

        var result = await service.InitiateAsync(order.Id, 1, new InitiatePaymentDto());

        result.Provider.Should().Be("mock");
        result.ProviderPaymentId.Should().Be("pay_1");
        result.ConfirmationUrl.Should().Be("https://pay.example/confirm");
        result.Status.Should().Be(Contracts.Orders.OrderStatus.AwaitingPayment);

        order.Status.Should().Be(DomainOrderStatus.AwaitingPayment);
        order.PaymentProvider.Should().Be("mock");
        _provider.CreateCalls.Should().Be(1);
    }

    [Fact]
    public async Task Initiate_is_idempotent_while_payment_is_pending()
    {
        var order = SeedOrder();
        var service = CreateService();

        var first = await service.InitiateAsync(order.Id, 1, new InitiatePaymentDto());
        var second = await service.InitiateAsync(order.Id, 1, new InitiatePaymentDto());

        second.ProviderPaymentId.Should().Be(first.ProviderPaymentId);
        _provider.CreateCalls.Should().Be(1, "повторный клик не должен создавать второй платёж");
    }

    [Fact]
    public async Task Initiate_rejects_foreign_order()
    {
        var order = SeedOrder(userId: 1);
        var service = CreateService();

        var act = () => service.InitiateAsync(order.Id, userId: 2, new InitiatePaymentDto());

        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task Initiate_rejects_already_paid_order()
    {
        var order = SeedOrder();
        order.StartPayment("mock", "pay_1");
        order.MarkPaid(_clock.UtcNow);

        var act = () => CreateService().InitiateAsync(order.Id, 1, new InitiatePaymentDto());

        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Initiate_wraps_provider_failures_as_payment_exception()
    {
        var order = SeedOrder();
        _provider.ThrowOnCreate = true;

        var act = () => CreateService().InitiateAsync(order.Id, 1, new InitiatePaymentDto());

        await act.Should().ThrowAsync<PaymentException>();
        order.Status.Should().Be(DomainOrderStatus.Pending);
    }

    [Fact]
    public async Task Initiate_with_unknown_provider_is_rejected()
    {
        var order = SeedOrder();

        var act = () => CreateService().InitiateAsync(
            order.Id,
            1,
            new InitiatePaymentDto { Provider = "robokassa" });

        await act.Should().ThrowAsync<PaymentException>();
    }

    [Fact]
    public async Task Successful_webhook_marks_order_paid()
    {
        var order = SeedOrder(price: 100m);
        var service = CreateService();
        await service.InitiateAsync(order.Id, 1, new InitiatePaymentDto());

        _provider.Status = PaymentStatus.Succeeded;
        _provider.AmountOverride = 100m;
        _provider.Notification = new PaymentNotification("pay_1", PaymentStatus.Succeeded, 100m, "payment.succeeded");

        var handled = await service.HandleNotificationAsync("mock", "{}", Headers());

        handled.Should().BeTrue();
        order.Status.Should().Be(DomainOrderStatus.Paid);
        order.PaidAtUtc.Should().NotBeNull();
    }

    [Fact]
    public async Task Webhook_with_wrong_amount_is_rejected_and_order_stays_unpaid()
    {
        var order = SeedOrder(price: 100m);
        var service = CreateService();
        await service.InitiateAsync(order.Id, 1, new InitiatePaymentDto());

        // Провайдер "подтверждает" оплату на другую сумму.
        _provider.Status = PaymentStatus.Succeeded;
        _provider.AmountOverride = 150m;
        _provider.Notification = new PaymentNotification("pay_1", PaymentStatus.Succeeded, 150m, "payment.succeeded");

        var handled = await service.HandleNotificationAsync("mock", "{}", Headers());

        handled.Should().BeFalse();
        order.Status.Should().Be(DomainOrderStatus.AwaitingPayment);
    }

    [Fact]
    public async Task Webhook_with_invalid_signature_is_rejected()
    {
        var order = SeedOrder();
        var service = CreateService();
        await service.InitiateAsync(order.Id, 1, new InitiatePaymentDto());

        _provider.Notification = null;

        var handled = await service.HandleNotificationAsync("mock", "{}", Headers());

        handled.Should().BeFalse();
        order.Status.Should().Be(DomainOrderStatus.AwaitingPayment);
    }

    [Fact]
    public async Task Webhook_from_unknown_provider_is_rejected()
    {
        var service = CreateService();

        var handled = await service.HandleNotificationAsync("unknown", "{}", Headers());

        handled.Should().BeFalse();
    }

    [Fact]
    public async Task Repeated_webhook_does_not_break_paid_order()
    {
        var order = SeedOrder(price: 100m);
        var service = CreateService();
        await service.InitiateAsync(order.Id, 1, new InitiatePaymentDto());

        _provider.Status = PaymentStatus.Succeeded;
        _provider.AmountOverride = 100m;
        _provider.Notification = new PaymentNotification("pay_1", PaymentStatus.Succeeded, 100m, "payment.succeeded");

        (await service.HandleNotificationAsync("mock", "{}", Headers())).Should().BeTrue();
        (await service.HandleNotificationAsync("mock", "{}", Headers())).Should().BeTrue();

        order.Status.Should().Be(DomainOrderStatus.Paid);
    }

    [Fact]
    public async Task Status_check_detects_payment_made_without_webhook()
    {
        var order = SeedOrder(price: 100m);
        var service = CreateService();
        await service.InitiateAsync(order.Id, 1, new InitiatePaymentDto());

        _provider.Status = PaymentStatus.Succeeded;
        _provider.AmountOverride = 100m;

        var status = await service.GetStatusAsync(order.Id, 1);

        status.IsPaid.Should().BeTrue();
        order.Status.Should().Be(DomainOrderStatus.Paid);
    }

    [Fact]
    public async Task Refund_marks_paid_order_as_refunded()
    {
        var order = SeedOrder(price: 100m);
        order.StartPayment("mock", "pay_1");
        order.MarkPaid(_clock.UtcNow);
        var service = CreateService();

        var status = await service.RefundAsync(order.Id, 1);

        status.Status.Should().Be(Contracts.Orders.OrderStatus.Refunded);
        order.Status.Should().Be(DomainOrderStatus.Refunded);
        _provider.RefundCalls.Should().Be(1);
    }

    [Fact]
    public async Task Refund_of_unpaid_order_is_rejected()
    {
        var order = SeedOrder();

        var act = () => CreateService().RefundAsync(order.Id, 1);

        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public void Providers_are_reported_with_configuration_flags()
    {
        var service = CreateService();
        _provider.IsConfigured = false;

        var providers = service.GetProviders();

        providers.Should().ContainSingle();
        providers[0].Name.Should().Be("mock");
        providers[0].IsConfigured.Should().BeFalse();
        providers[0].IsDefault.Should().BeTrue();
    }

    private static IReadOnlyDictionary<string, string> Headers() =>
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
}
