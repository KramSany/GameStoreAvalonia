namespace GameStore.Application.Common.Exceptions;

/// <summary>Конфликт состояния: дубликат, недопустимый переход статуса (HTTP 409).</summary>
public sealed class ConflictException : Exception
{
    public ConflictException(string message) : base(message)
    {
    }
}
