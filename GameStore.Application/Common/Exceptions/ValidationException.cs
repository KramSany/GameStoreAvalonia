namespace GameStore.Application.Common.Exceptions;

/// <summary>Ошибка входных данных, найденная в слое приложения (HTTP 400).</summary>
public sealed class ValidationException : Exception
{
    public ValidationException(string message) : base(message)
    {
        Errors = new Dictionary<string, string[]>();
    }

    public ValidationException(IReadOnlyDictionary<string, string[]> errors)
        : base("Запрос содержит ошибки валидации.")
    {
        Errors = errors;
    }

    public IReadOnlyDictionary<string, string[]> Errors { get; }
}
