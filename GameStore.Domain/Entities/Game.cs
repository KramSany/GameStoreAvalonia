using GameStore.Domain.Exceptions;

namespace GameStore.Domain.Entities;

/// <summary>Игра в каталоге магазина.</summary>
public class Game
{
    public const int MaxNameLength = 200;
    public const int MaxGenreLength = 50;
    public const int MaxDescriptionLength = 2000;
    public const decimal MaxPrice = 1_000_000m;

    // Для EF Core.
    private Game()
    {
        Name = string.Empty;
        Genre = string.Empty;
    }

    private Game(string name, string genre, string? description, decimal price, bool isActive)
    {
        Name = name;
        Genre = genre;
        Description = description;
        Price = price;
        IsActive = isActive;
    }

    public int Id { get; private set; }

    public string Name { get; private set; }

    public string Genre { get; private set; }

    public string? Description { get; private set; }

    /// <summary>Цена в рублях. Хранится в копейках (см. конфигурацию EF).</summary>
    public decimal Price { get; private set; }

    /// <summary>Мягкое удаление: игру нельзя удалить, если на неё ссылаются заказы.</summary>
    public bool IsActive { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public static Game Create(string name, string genre, string? description, decimal price, DateTime nowUtc)
    {
        var game = new Game(
            NormalizeName(name),
            NormalizeGenre(genre),
            NormalizeDescription(description),
            NormalizePrice(price),
            isActive: true);

        game.CreatedAtUtc = nowUtc;
        return game;
    }

    public void Update(string name, string genre, string? description, decimal price)
    {
        Name = NormalizeName(name);
        Genre = NormalizeGenre(genre);
        Description = NormalizeDescription(description);
        Price = NormalizePrice(price);
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    private static string NormalizeName(string name)
    {
        var value = (name ?? string.Empty).Trim();
        if (value.Length is < 1 or > MaxNameLength)
        {
            throw new DomainException($"Название игры должно быть от 1 до {MaxNameLength} символов.");
        }

        return value;
    }

    private static string NormalizeGenre(string genre)
    {
        var value = (genre ?? string.Empty).Trim();
        if (value.Length is < 1 or > MaxGenreLength)
        {
            throw new DomainException($"Жанр должен быть от 1 до {MaxGenreLength} символов.");
        }

        return value;
    }

    private static string? NormalizeDescription(string? description)
    {
        var value = description?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        if (value.Length > MaxDescriptionLength)
        {
            throw new DomainException($"Описание не должно превышать {MaxDescriptionLength} символов.");
        }

        return value;
    }

    private static decimal NormalizePrice(decimal price)
    {
        if (price < 0)
        {
            throw new DomainException("Цена не может быть отрицательной.");
        }

        if (price > MaxPrice)
        {
            throw new DomainException($"Цена не может превышать {MaxPrice:N0} руб.");
        }

        return decimal.Round(price, 2, MidpointRounding.AwayFromZero);
    }
}
