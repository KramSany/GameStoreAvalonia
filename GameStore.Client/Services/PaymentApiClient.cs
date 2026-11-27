using GameStore.Contracts.Payments;

namespace GameStore.Client.Services;

public interface IPaymentApiClient
{
    Task<IReadOnlyList<PaymentProviderInfoDto>> GetProvidersAsync(CancellationToken ct = default);

    Task<PaymentInitiatedDto> InitiateAsync(
        Guid orderId,
        string? provider,
        CancellationToken ct = default);

    Task<PaymentStatusDto> GetStatusAsync(Guid orderId, CancellationToken ct = default);

    Task<PaymentStatusDto> RefundAsync(Guid orderId, CancellationToken ct = default);
}

public sealed class PaymentApiClient : ApiClientBase, IPaymentApiClient
{
    public PaymentApiClient(HttpClient httpClient) : base(httpClient)
    {
    }

    public async Task<IReadOnlyList<PaymentProviderInfoDto>> GetProvidersAsync(CancellationToken ct = default)
    {
        var providers = await GetAsync<List<PaymentProviderInfoDto>>("payments/providers", ct);
        return providers;
    }

    public Task<PaymentInitiatedDto> InitiateAsync(
        Guid orderId,
        string? provider,
        CancellationToken ct = default) =>
        PostAsync<InitiatePaymentDto, PaymentInitiatedDto>(
            $"payments/orders/{orderId}",
            new InitiatePaymentDto { Provider = provider },
            ct);

    public Task<PaymentStatusDto> GetStatusAsync(Guid orderId, CancellationToken ct = default) =>
        GetAsync<PaymentStatusDto>($"payments/orders/{orderId}", ct);

    public Task<PaymentStatusDto> RefundAsync(Guid orderId, CancellationToken ct = default) =>
        PostAsync<PaymentStatusDto>($"payments/orders/{orderId}/refund", ct);
}
