namespace GameStore.Application.Abstractions;

/// <summary>Часы — чтобы тесты не зависели от реального времени.</summary>
public interface IClock
{
    DateTime UtcNow { get; }
}
