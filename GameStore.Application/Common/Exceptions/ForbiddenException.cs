namespace GameStore.Application.Common.Exceptions;

/// <summary>Доступ к чужому ресурсу (HTTP 403).</summary>
public sealed class ForbiddenException : Exception
{
    public ForbiddenException(string message = "Недостаточно прав для этой операции.") : base(message)
    {
    }
}
