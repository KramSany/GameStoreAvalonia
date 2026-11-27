using GameStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GameStore.Infrastructure.Persistence;

/// <summary>Наполняет пустую БД демонстрационным каталогом (только в Development).</summary>
public static class DatabaseSeeder
{
    public static async Task SeedAsync(GameStoreDbContext dbContext, ILogger logger, CancellationToken ct = default)
    {
        if (await dbContext.Games.AnyAsync(ct))
        {
            return;
        }

        var now = DateTime.UtcNow;

        var games = new[]
        {
            Game.Create("The Witcher 3: Wild Hunt", "RPG", "Открытый мир, монстры и Геральт из Ривии.", 1999.00m, now),
            Game.Create("Cyberpunk 2077", "RPG", "Найт-Сити, импланты и корпорации.", 2499.00m, now),
            Game.Create("Hades", "Roguelike", "Побег из подземного царства Аида.", 899.00m, now),
            Game.Create("Hollow Knight", "Metroidvania", "Мрачное королевство насекомых.", 499.00m, now),
            Game.Create("Stardew Valley", "Simulation", "Ферма, друзья и спокойная жизнь.", 399.00m, now)
        };

        dbContext.Games.AddRange(games);
        await dbContext.SaveChangesAsync(ct);

        logger.LogInformation("В каталог добавлено {Count} демонстрационных игр", games.Length);
    }
}
