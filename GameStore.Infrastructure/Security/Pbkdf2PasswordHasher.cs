using System.Security.Cryptography;
using GameStore.Application.Abstractions;

namespace GameStore.Infrastructure.Security;

/// <summary>
/// PBKDF2-HMAC-SHA256. Формат хранения: <c>pbkdf2-sha256$iterations$salt$hash</c> —
/// итерации можно повышать без миграции старых паролей.
/// </summary>
public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const string Prefix = "pbkdf2-sha256";
    private const int SaltSize = 16;
    private const int KeySize = 32;
    private const int DefaultIterations = 100_000;

    private static readonly HashAlgorithmName Algorithm = HashAlgorithmName.SHA256;

    private readonly int _iterations;

    public Pbkdf2PasswordHasher(int iterations = DefaultIterations)
    {
        if (iterations < 1_000)
        {
            throw new ArgumentOutOfRangeException(nameof(iterations), "Слишком мало итераций для PBKDF2.");
        }

        _iterations = iterations;
    }

    public string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, _iterations, Algorithm, KeySize);

        return string.Join(
            '$',
            Prefix,
            _iterations.ToString(),
            Convert.ToBase64String(salt),
            Convert.ToBase64String(key));
    }

    public bool Verify(string password, string passwordHash)
    {
        if (string.IsNullOrEmpty(passwordHash))
        {
            return false;
        }

        var parts = passwordHash.Split('$');
        if (parts.Length != 4 || !string.Equals(parts[0], Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        if (!int.TryParse(parts[1], out var iterations) || iterations < 1_000)
        {
            return false;
        }

        byte[] salt;
        byte[] expected;
        try
        {
            salt = Convert.FromBase64String(parts[2]);
            expected = Convert.FromBase64String(parts[3]);
        }
        catch (FormatException)
        {
            return false;
        }

        if (expected.Length == 0)
        {
            return false;
        }

        var actual = Rfc2898DeriveBytes.Pbkdf2(
            password ?? string.Empty, salt, iterations, Algorithm, expected.Length);

        // Сравнение за постоянное время — чтобы хеш нельзя было подобрать по таймингу.
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
