using GameStore.Application.Abstractions;
using GameStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace GameStore.Infrastructure.Persistence;

/// <summary>
/// EF Core-контекст. Реализует <see cref="IUnitOfWork"/>, поэтому сервисы фиксируют
/// изменения одним SaveChangesAsync и не теряют атомарность.
/// </summary>
public sealed class GameStoreDbContext : DbContext, IUnitOfWork
{
    public GameStoreDbContext(DbContextOptions<GameStoreDbContext> options) : base(options)
    {
    }

    public DbSet<Game> Games => Set<Game>();

    public DbSet<User> Users => Set<User>();

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(GameStoreDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
