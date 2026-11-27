using GameStore.Contracts.Common;
using GameStore.Contracts.Orders;

namespace GameStore.Client.Services;

public interface IOrderApiClient
{
    Task<OrderDto> CreateAsync(
        IReadOnlyCollection<CreateOrderItemDto> items,
        CancellationToken ct = default);

    Task<PagedResult<OrderDto>> GetMineAsync(int page = 1, int pageSize = 50, CancellationToken ct = default);

    Task<OrderDto> GetAsync(Guid orderId, CancellationToken ct = default);

    Task<OrderDto> CancelAsync(Guid orderId, CancellationToken ct = default);
}

public sealed class OrderApiClient : ApiClientBase, IOrderApiClient
{
    public OrderApiClient(HttpClient httpClient) : base(httpClient)
    {
    }

    public Task<OrderDto> CreateAsync(
        IReadOnlyCollection<CreateOrderItemDto> items,
        CancellationToken ct = default) =>
        PostAsync<CreateOrderDto, OrderDto>(
            "orders",
            new CreateOrderDto { Items = items.ToList() },
            ct);

    public Task<PagedResult<OrderDto>> GetMineAsync(
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default) =>
        GetAsync<PagedResult<OrderDto>>($"orders?page={page}&pageSize={pageSize}", ct);

    public Task<OrderDto> GetAsync(Guid orderId, CancellationToken ct = default) =>
        GetAsync<OrderDto>($"orders/{orderId}", ct);

    public Task<OrderDto> CancelAsync(Guid orderId, CancellationToken ct = default) =>
        PostAsync<OrderDto>($"orders/{orderId}/cancel", ct);
}
