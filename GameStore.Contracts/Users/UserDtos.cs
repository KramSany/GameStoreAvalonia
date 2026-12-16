using System.ComponentModel.DataAnnotations;
using System.Diagnostics;

namespace GameStore.Contracts.Users;

/// <summary>Безопасное представление пользователя: хеш пароля наружу не уходит никогда.</summary>
public sealed class UserDto
{
    public int Id { get; init; }

    public string Username { get; init; } = string.Empty;

    public DateTime CreatedAtUtc { get; init; }
}

public sealed class RegisterUserDto
{
    [Required]
    [StringLength(50, MinimumLength = 3)]
    public string Username { get; init; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 6)]
    public string Password { get; init; } = string.Empty;
}

public sealed class LoginUserDto
{
    [Required]
    public string Username { get; init; } = string.Empty;

    [Required]
    public string Password { get; init; } = string.Empty;
}

/// <summary>Результат входа. Токена пока нет — это точка расширения под JWT.</summary>
public sealed class AuthResultDto
{
    public int UserId { get; init; }
    public string Username { get; init; } = string.Empty;
    
    public string Role {  get; init; } = string.Empty;
    
    public string Token { get; init; } = string.Empty;
    
    public DateTime ExpiresAtUtc { get; init; }
    
}
