using GameStore.Domain.Entities;

namespace GameStore.Application.Abstractions.Repositories;

public interface IOrderRepository : IRepository<Order>
{
    /// <summary>Заказ вместе с позициями — обязательная загрузка для расчёта суммы.</summary>
    Task<Order?> GetWithItemsAsync(Guid id, CancellationToken ct = default);

    Task<Order?> GetByProviderPaymentIdAsync(
        string provider,
        string providerPaymentId,
        CancellationToken ct = default);

    Task<(IReadOnlyList<Order> Items, int TotalCount)> ListByUserAsync(
        int userId,
        int skip,
        int take,
        CancellationToken ct = default);
}
