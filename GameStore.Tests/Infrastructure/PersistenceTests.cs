using FluentAssertions;
using GameStore.Domain.Entities;
using GameStore.Infrastructure.Persistence;
using GameStore.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GameStore.Tests.Infrastructure;

/// <summary>
/// Проверки на настоящей SQLite (в памяти): маппинг денег в копейки, каскад позиций, индексы.
/// </summary>
public sealed class PersistenceTests : IAsyncLifetime
{
    private static readonly DateTime Now = new(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc);

    private SqliteConnection _connection = null!;
    private GameStoreDbContext _dbContext = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<GameStoreDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new GameStoreDbContext(options);
        await _dbContext.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        await _dbContext.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task Money_is_stored_in_kopecks_and_roundtrips()
    {
        var game = Game.Create("Cyberpunk 2077", "RPG", null, 1999.99m, Now);
        _dbContext.Games.Add(game);
        await _dbContext.SaveChangesAsync();

        _dbContext.ChangeTracker.Clear();

        var loaded = await _dbContext.Games.SingleAsync(candidate => candidate.Id == game.Id);
        loaded.Price.Should().Be(1999.99m);

        // Дополнительно проверяем, что в БД лежит целое число копеек, а не текст.
        await using var command = _connection.CreateCommand();
        command.CommandText = "SELECT typeof(Price), Price FROM Games LIMIT 1";
        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();

        reader.GetString(0).Should().Be("integer");
        reader.GetInt64(1).Should().Be(199999);
    }

    [Fact]
    public async Task Order_with_items_is_saved_and_loaded_as_aggregate()
    {
        var game = Game.Create("Hades", "Roguelike", null, 899.50m, Now);
        _dbContext.Games.Add(game);
        await _dbContext.SaveChangesAsync();

        var order = Order.Create(userId: 7, Now);
        order.AddItem(game.Id, game.Name, game.Price, quantity: 2);
        _dbContext.Orders.Add(order);
        await _dbContext.SaveChangesAsync();

        _dbContext.ChangeTracker.Clear();

        var repository = new OrderRepository(_dbContext);
        var loaded = await repository.GetWithItemsAsync(order.Id);

        loaded.Should().NotBeNull();
        loaded!.UserId.Should().Be(7);
        loaded.Items.Should().HaveCount(1);
        loaded.Items.Single().UnitPrice.Should().Be(899.50m);
        loaded.TotalAmount.Should().Be(1799.00m);
    }

    [Fact]
    public async Task Repository_excludes_inactive_games_from_catalog()
    {
        _dbContext.Games.Add(Game.Create("Visible", "RPG", null, 100m, Now));
        var hidden = Game.Create("Hidden", "RPG", null, 100m, Now);
        hidden.Deactivate();
        _dbContext.Games.Add(hidden);
        await _dbContext.SaveChangesAsync();

        var repository = new GameRepository(_dbContext);
        var (items, total) = await repository.SearchAsync(search: null, skip: 0, take: 10);

        items.Should().ContainSingle();
        items.Single().Name.Should().Be("Visible");
        total.Should().Be(1);
    }

    [Fact]
    public async Task Search_finds_games_case_insensitively()
    {
        _dbContext.Games.Add(Game.Create("The Witcher 3", "RPG", null, 1999m, Now));
        _dbContext.Games.Add(Game.Create("Hades", "Roguelike", null, 899m, Now));
        await _dbContext.SaveChangesAsync();

        var repository = new GameRepository(_dbContext);
        var (items, total) = await repository.SearchAsync("witcher", 0, 10);

        total.Should().Be(1);
        items.Single().Name.Should().Be("The Witcher 3");
    }

    [Fact]
    public async Task Username_unique_index_prevents_duplicates()
    {
        _dbContext.Users.Add(User.Register("player", "hash", Now));
        await _dbContext.SaveChangesAsync();

        _dbContext.Users.Add(User.Register("player", "another-hash", Now));

        var act = () => _dbContext.SaveChangesAsync();

        await act.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Provider_payment_id_can_be_used_to_find_order()
    {
        var game = Game.Create("Stardew Valley", "Simulation", null, 399m, Now);
        _dbContext.Games.Add(game);
        await _dbContext.SaveChangesAsync();

        var order = Order.Create(3, Now);
        order.AddItem(game.Id, game.Name, game.Price);
        order.StartPayment("yookassa", "2f1a0d3e-000f-5000-8000-1a2b3c4d5e6f");
        _dbContext.Orders.Add(order);
        await _dbContext.SaveChangesAsync();

        _dbContext.ChangeTracker.Clear();

        var repository = new OrderRepository(_dbContext);
        var found = await repository.GetByProviderPaymentIdAsync(
            "yookassa",
            "2f1a0d3e-000f-5000-8000-1a2b3c4d5e6f");

        found.Should().NotBeNull();
        found!.Id.Should().Be(order.Id);
    }
}
