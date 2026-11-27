namespace GameStore.Application.Common.Exceptions;

/// <summary>Пользователь не аутентифицирован (HTTP 401).</summary>
public sealed class UnauthorizedException : Exception
{
    public UnauthorizedException(string message = "Требуется вход в систему.") : base(message)
    {
    }
}
