namespace GameStore.Application.Abstractions;

/// <summary>
/// Единица работы. Репозитории не вызывают SaveChanges сами — это делает сервис один раз,
/// чтобы изменения по заказу и его позициям фиксировались атомарно.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
