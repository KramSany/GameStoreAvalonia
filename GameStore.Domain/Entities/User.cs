using GameStore.Domain.Enums;
using GameStore.Domain.Exceptions;

namespace GameStore.Domain.Entities;

/// <summary>Пользователь магазина. Пароль никогда не хранится в открытом виде — только хеш.</summary>
public class User
{
    public const int MinUsernameLength = 3;
    public const int MaxUsernameLength = 50;

    // Для EF Core.
    private User()
    {
        Username = string.Empty;
        PasswordHash = string.Empty;
    }

    private User(string username, string passwordHash, UserRole role, DateTime nowUtc)
    {
        Username = username;
        PasswordHash = passwordHash;
        Role = role;
        CreatedAtUtc = nowUtc;
    }

    public int Id { get; private set; }

    public string Username { get; private set; }

    /// <summary>PBKDF2-хеш в формате <c>pbkdf2-sha256$iterations$salt$hash</c>.</summary>
    public string PasswordHash { get; private set; }

    public UserRole Role { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public static User Register(string username, string passwordHash, DateTime nowUtc, UserRole role = UserRole.Customer)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            throw new DomainException("Хеш пароля обязателен.");
        }

        return new User(NormalizeUsername(username), passwordHash, role, nowUtc);
    }

    public void ChangePassword(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            throw new DomainException("Хеш пароля обязателен.");
        }

        PasswordHash = passwordHash;
    }

    public void Rename(string username) => Username = NormalizeUsername(username);

    public static string NormalizeUsername(string username)
    {
        var value = (username ?? string.Empty).Trim();
        if (value.Length is < MinUsernameLength or > MaxUsernameLength)
        {
            throw new DomainException(
                $"Имя пользователя должно быть от {MinUsernameLength} до {MaxUsernameLength} символов.");
        }

        foreach (var c in value)
        {
            if (!char.IsLetterOrDigit(c) && c != '_' && c != '-')
            {
                throw new DomainException("Имя пользователя может содержать только буквы, цифры, '_' и '-'.");
            }
        }

        return value;
    }
}
