namespace GameStore.Application.Common.Exceptions;

/// <summary>Запрошенный объект не найден (HTTP 404).</summary>
public sealed class NotFoundException : Exception
{
    public NotFoundException(string message) : base(message)
    {
    }

    public static NotFoundException For(string entity, object id) =>
        new($"{entity} с идентификатором '{id}' не найден(а).");
}
