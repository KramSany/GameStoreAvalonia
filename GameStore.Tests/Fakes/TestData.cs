using GameStore.Domain.Entities;

namespace GameStore.Tests.Fakes;

internal static class TestData
{
    public static readonly DateTime Now = new(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc);

    public static Game NewGame(int id, string name = "Test Game", decimal price = 100m, string genre = "RPG", bool isActive = true)
    {
        var game = GameStore.Domain.Entities.Game.Create(name, genre, "Описание", price, Now);
        SetId(game, id);

        if (!isActive)
        {
            game.Deactivate();
        }

        return game;
    }

    public static User NewUser(int id, string username = "player", string passwordHash = "hash")
    {
        var user = GameStore.Domain.Entities.User.Register(username, passwordHash, Now);
        SetId(user, id);
        return user;
    }

    private static void SetId(object entity, int id) =>
        entity.GetType().GetProperty("Id")!.SetValue(entity, id);
}
