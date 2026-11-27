using FluentAssertions;
using GameStore.Application.Common.Exceptions;
using GameStore.Application.Services;
using GameStore.Contracts.Orders;
using GameStore.Tests.Fakes;
using Xunit;

namespace GameStore.Tests.Application;

public class OrderServiceTests
{
    private readonly InMemoryOrderRepository _orders = new();
    private readonly InMemoryGameRepository _games = new();
    private readonly InMemoryUnitOfWork _unitOfWork = new();
    private readonly FakeClock _clock = new();

    private OrderService CreateService() => new(_orders, _games, _unitOfWork, _clock);

    [Fact]
    public async Task Create_uses_server_side_price_instead_of_client_value()
    {
        _games.Seed(TestData.NewGame(1, "Cyberpunk 2077", 1999.99m));
        var service = CreateService();

        var order = await service.CreateAsync(1, new CreateOrderDto
        {
            Items = new List<CreateOrderItemDto> { new() { GameId = 1, Quantity = 2 } }
        });

        order.TotalAmount.Should().Be(3999.98m);
        order.Items.Single().UnitPrice.Should().Be(1999.99m);
        order.Status.Should().Be(OrderStatus.Pending);
    }

    [Fact]
    public async Task Create_merges_duplicate_game_entries()
    {
        _games.Seed(TestData.NewGame(1, "Hades", 100m));
        var service = CreateService();

        var order = await service.CreateAsync(1, new CreateOrderDto
        {
            Items = new List<CreateOrderItemDto>
            {
                new() { GameId = 1, Quantity = 1 },
                new() { GameId = 1, Quantity = 2 }
            }
        });

        order.Items.Should().ContainSingle();
        order.Items.Single().Quantity.Should().Be(3);
        order.TotalAmount.Should().Be(300m);
    }

    [Fact]
    public async Task Create_rejects_empty_basket()
    {
        var service = CreateService();

        var act = () => service.CreateAsync(1, new CreateOrderDto());

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task Create_rejects_unknown_game()
    {
        var service = CreateService();

        var act = () => service.CreateAsync(1, new CreateOrderDto
        {
            Items = new List<CreateOrderItemDto> { new() { GameId = 42, Quantity = 1 } }
        });

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Create_rejects_inactive_game()
    {
        _games.Seed(TestData.NewGame(1, "Old Game", 100m, isActive: false));
        var service = CreateService();

        var act = () => service.CreateAsync(1, new CreateOrderDto
        {
            Items = new List<CreateOrderItemDto> { new() { GameId = 1, Quantity = 1 } }
        });

        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Reading_another_users_order_is_forbidden()
    {
        _games.Seed(TestData.NewGame(1, "Hades", 100m));
        var service = CreateService();
        var order = await service.CreateAsync(1, new CreateOrderDto
        {
            Items = new List<CreateOrderItemDto> { new() { GameId = 1, Quantity = 1 } }
        });

        var act = () => service.GetAsync(order.Id, requestingUserId: 2);

        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task Paid_order_cannot_be_cancelled()
    {
        _games.Seed(TestData.NewGame(1, "Hades", 100m));
        var service = CreateService();
        var order = await service.CreateAsync(1, new CreateOrderDto
        {
            Items = new List<CreateOrderItemDto> { new() { GameId = 1, Quantity = 1 } }
        });

        var entity = _orders.Orders.Single();
        entity.StartPayment("mock", "pay_1");
        entity.MarkPaid(_clock.UtcNow);

        var act = () => service.CancelAsync(order.Id, userId: 1);

        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Pending_order_can_be_cancelled()
    {
        _games.Seed(TestData.NewGame(1, "Hades", 100m));
        var service = CreateService();
        var order = await service.CreateAsync(1, new CreateOrderDto
        {
            Items = new List<CreateOrderItemDto> { new() { GameId = 1, Quantity = 1 } }
        });

        var cancelled = await service.CancelAsync(order.Id, userId: 1);

        cancelled.Status.Should().Be(OrderStatus.Cancelled);
    }
}
