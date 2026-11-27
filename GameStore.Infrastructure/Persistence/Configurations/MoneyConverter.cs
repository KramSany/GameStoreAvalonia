using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace GameStore.Infrastructure.Persistence.Configurations;

/// <summary>
/// Деньги храним в целых копейках: SQLite не умеет сравнивать/сортировать decimal,
/// а хранение в TEXT ломает сортировку по цене и точность.
/// </summary>
internal static class MoneyConverter
{
    public static readonly ValueConverter<decimal, long> Instance = new(
        amount => (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero),
        kopecks => kopecks / 100m);
}
