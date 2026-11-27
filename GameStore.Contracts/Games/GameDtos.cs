using System.ComponentModel.DataAnnotations;

namespace GameStore.Contracts.Games;

/// <summary>Краткая карточка игры для каталога.</summary>
public sealed class GameDto
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Genre { get; init; } = string.Empty;

    public decimal Price { get; init; }

    public bool IsActive { get; init; }
}

/// <summary>Полная карточка игры.</summary>
public sealed class GameDetailsDto
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Genre { get; init; } = string.Empty;

    public string? Description { get; init; }

    public decimal Price { get; init; }

    public bool IsActive { get; init; }

    public DateTime CreatedAtUtc { get; init; }
}

public sealed class CreateGameDto
{
    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string Name { get; init; } = string.Empty;

    [Required]
    [StringLength(50, MinimumLength = 1)]
    public string Genre { get; init; } = string.Empty;

    [StringLength(2000)]
    public string? Description { get; init; }

    [Range(0, 1_000_000)]
    public decimal Price { get; init; }
}

public sealed class UpdateGameDto
{
    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string Name { get; init; } = string.Empty;

    [Required]
    [StringLength(50, MinimumLength = 1)]
    public string Genre { get; init; } = string.Empty;

    [StringLength(2000)]
    public string? Description { get; init; }

    [Range(0, 1_000_000)]
    public decimal Price { get; init; }
}
