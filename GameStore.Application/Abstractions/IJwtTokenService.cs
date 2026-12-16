namespace GameStore.Application.Abstractions;

public interface IJwtTokenService
{
    JwtToken Issue(int userId, string username, string role);
}

public sealed record JwtToken(string Value, DateTime ExpiresAtUtc);