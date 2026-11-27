using FluentAssertions;
using GameStore.Domain.Entities;
using GameStore.Domain.Enums;
using GameStore.Domain.Exceptions;
using Xunit;

namespace GameStore.Tests.Domain;

public class OrderTests
{
    private static readonly DateTime Now = new(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_requires_a_user()
    {
        var act = () => Order.Create(0, Now);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void TotalAmount_is_sum_of_items()
    {
        var order = Order.Create(1, Now);
        order.AddItem(1, "Game A", 199.90m, 2);
        order.AddItem(2, "Game B", 0.10m, 1);

        order.TotalAmount.Should().Be(399.90m);
        order.Items.Should().HaveCount(2);
    }

    [Fact]
    public void Same_game_cannot_be_added_twice()
    {
        var order = Order.Create(1, Now);
        order.AddItem(1, "Game A", 100m);

        var act = () => order.AddItem(1, "Game A", 100m);

        act.Should().Throw<DomainException>().WithMessage("*уже есть*");
    }

    [Fact]
    public void Quantity_must_be_positive()
    {
        var order = Order.Create(1, Now);

        var act = () => order.AddItem(1, "Game A", 100m, 0);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Empty_order_cannot_start_payment()
    {
        var order = Order.Create(1, Now);

        var act = () => order.StartPayment("mock", "pay_1");

        act.Should().Throw<DomainException>().WithMessage("*пустой*");
    }

    [Fact]
    public void StartPayment_moves_order_to_awaiting_payment()
    {
        var order = CreatePaidReadyOrder();

        order.StartPayment("yookassa", "pay_1");

        order.Status.Should().Be(OrderStatus.AwaitingPayment);
        order.PaymentProvider.Should().Be("yookassa");
        order.ProviderPaymentId.Should().Be("pay_1");
    }

    [Fact]
    public void Items_cannot_be_added_after_payment_started()
    {
        var order = CreatePaidReadyOrder();
        order.StartPayment("mock", "pay_1");

        var act = () => order.AddItem(2, "Game B", 50m);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void MarkPaid_sets_status_and_date()
    {
        var order = CreatePaidReadyOrder();
        order.StartPayment("mock", "pay_1");

        order.MarkPaid(Now);

        order.Status.Should().Be(OrderStatus.Paid);
        order.PaidAtUtc.Should().Be(Now);
    }

    [Fact]
    public void Repeated_MarkPaid_is_idempotent()
    {
        var order = CreatePaidReadyOrder();
        order.StartPayment("mock", "pay_1");
        order.MarkPaid(Now);

        var act = () => order.MarkPaid(Now.AddMinutes(5));

        act.Should().NotThrow();
        order.PaidAtUtc.Should().Be(Now);
    }

    [Fact]
    public void Paid_order_cannot_be_cancelled()
    {
        var order = CreatePaidReadyOrder();
        order.StartPayment("mock", "pay_1");
        order.MarkPaid(Now);

        var act = () => order.Cancel();

        act.Should().Throw<DomainException>().WithMessage("*возврат*");
    }

    [Fact]
    public void Refund_requires_paid_order()
    {
        var order = CreatePaidReadyOrder();

        var act = () => order.MarkRefunded();

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Failed_order_can_retry_payment()
    {
        var order = CreatePaidReadyOrder();
        order.StartPayment("mock", "pay_1");
        order.MarkFailed("недостаточно средств");

        order.Status.Should().Be(OrderStatus.Failed);
        order.CanBePaid.Should().BeTrue();

        order.StartPayment("mock", "pay_2");

        order.Status.Should().Be(OrderStatus.AwaitingPayment);
        order.ProviderPaymentId.Should().Be("pay_2");
        order.FailureReason.Should().BeNull();
    }

    private static Order CreatePaidReadyOrder()
    {
        var order = Order.Create(1, Now);
        order.AddItem(1, "Game A", 100m);
        return order;
    }
}

public class GameTests
{
    private static readonly DateTime Now = new(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Price_is_rounded_to_kopecks()
    {
        var game = Game.Create("Super Game", "RPG", null, 1999.999m, Now);

        game.Price.Should().Be(2000.00m);
    }

    [Fact]
    public void Negative_price_is_rejected()
    {
        var act = () => Game.Create("Super Game", "RPG", null, -1m, Now);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Name_is_trimmed_and_required()
    {
        var game = Game.Create("  Hollow Knight  ", "Metroidvania", null, 499m, Now);

        game.Name.Should().Be("Hollow Knight");

        var act = () => Game.Create("   ", "RPG", null, 1m, Now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Deactivate_hides_game_from_catalog_flag()
    {
        var game = Game.Create("Hades", "Roguelike", null, 899m, Now);
        game.IsActive.Should().BeTrue();

        game.Deactivate();

        game.IsActive.Should().BeFalse();
    }
}
