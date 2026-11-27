using GameStore.Application.Abstractions;

namespace GameStore.Infrastructure.Time;

/// <summary>Реальные часы. В тестах подменяются фиксированным временем.</summary>
public sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
