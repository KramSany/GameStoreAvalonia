using GameStore.Contracts.Common;
using GameStore.Contracts.Orders;

namespace GameStore.Application.Services;

public interface IOrderService
{
    /// <summary>Создаёт заказ. Цены берутся из БД, а не из запроса клиента.</summary>
    Task<OrderDto> CreateAsync(int userId, CreateOrderDto dto, CancellationToken ct = default);

    Task<OrderDto> GetAsync(Guid orderId, int requestingUserId, CancellationToken ct = default);

    Task<PagedResult<OrderDto>> GetUserOrdersAsync(
        int userId,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task<OrderDto> CancelAsync(Guid orderId, int userId, CancellationToken ct = default);
}
