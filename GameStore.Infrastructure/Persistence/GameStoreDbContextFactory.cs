using GameStore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace GameStore.Infrastructure.Persistence;

/// <summary>
/// Нужна для <c>dotnet ef migrations</c>: инструменты не запускают API,
/// а создают контекст напрямую.
/// </summary>
public sealed class GameStoreDbContextFactory : IDesignTimeDbContextFactory<GameStoreDbContext>
{
    public GameStoreDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<GameStoreDbContext>()
            .UseSqlite("Data Source=gamestore.db");

        return new GameStoreDbContext(optionsBuilder.Options);
    }
}
