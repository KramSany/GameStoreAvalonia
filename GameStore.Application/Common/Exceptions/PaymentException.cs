namespace GameStore.Application.Common.Exceptions;

/// <summary>Платёжная система недоступна, не настроена или ответила ошибкой (HTTP 502).</summary>
public sealed class PaymentException : Exception
{
    public PaymentException(string message) : base(message)
    {
    }

    public PaymentException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
