namespace GameStore.Domain.Exceptions;

/// <summary>
/// Нарушение бизнес-правила предметной области.
/// API превращает его в HTTP 400, а не в 500 — это ожидаемая ошибка, а не сбой.
/// </summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message)
    {
    }

    public DomainException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
