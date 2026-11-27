namespace GameStore.Application.Abstractions;

/// <summary>Хеширование паролей. Реализация (PBKDF2) живёт в Infrastructure.</summary>
public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string password, string passwordHash);
}
