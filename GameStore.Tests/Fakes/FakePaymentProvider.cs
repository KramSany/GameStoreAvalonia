using GameStore.Application.Abstractions.Payments;
using GameStore.Application.Common.Exceptions;

namespace GameStore.Tests.Fakes;

/// <summary>Управляемая платёжная система: позволяет сымитировать любой ответ провайдера.</summary>
internal sealed class FakePaymentProvider : IPaymentProvider
{
    public FakePaymentProvider(string name = "mock")
    {
        Name = name;
    }

    public string Name { get; }

    public string DisplayName => Name;

    public bool IsConfigured { get; set; } = true;

    public bool RequiresServerSideVerification { get; set; } = true;

    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

    public decimal? AmountOverride { get; set; }

    public string? ConfirmationUrl { get; set; } = "https://pay.example/confirm";

    public PaymentNotification? Notification { get; set; }

    public int CreateCalls { get; private set; }

    public int GetCalls { get; private set; }

    public int RefundCalls { get; private set; }

    public bool ThrowOnCreate { get; set; }

    public Task<PaymentInitResult> CreatePaymentAsync(
        PaymentRequest request,
        CancellationToken ct = default)
    {
        CreateCalls++;

        if (ThrowOnCreate)
        {
            throw new HttpRequestException("провайдер недоступен");
        }

        return Task.FromResult(new PaymentInitResult(
            $"pay_{CreateCalls}",
            ConfirmationUrl ?? string.Empty,
            PaymentStatus.Pending));
    }

    public Task<PaymentInfo> GetPaymentAsync(string providerPaymentId, CancellationToken ct = default)
    {
        GetCalls++;

        return Task.FromResult(new PaymentInfo(
            providerPaymentId,
            Status,
            AmountOverride ?? 0m,
            "RUB",
            ConfirmationUrl));
    }

    public Task<RefundResult> RefundAsync(
        string providerPaymentId,
        decimal amount,
        CancellationToken ct = default)
    {
        RefundCalls++;
        return Task.FromResult(new RefundResult("refund_1", PaymentStatus.Refunded, amount));
    }

    public PaymentNotification? ParseNotification(
        string rawBody,
        IReadOnlyDictionary<string, string> headers) => Notification;
}

internal sealed class FakePaymentProviderRegistry : IPaymentProviderRegistry
{
    private readonly List<IPaymentProvider> _providers;

    public FakePaymentProviderRegistry(params IPaymentProvider[] providers)
    {
        _providers = providers.ToList();
    }

    public string DefaultProviderName => _providers[0].Name;

    public IReadOnlyList<IPaymentProvider> GetAll() => _providers;

    public IPaymentProvider Resolve(string? name)
    {
        var requested = string.IsNullOrWhiteSpace(name) ? DefaultProviderName : name;

        var provider = _providers.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, requested, StringComparison.OrdinalIgnoreCase));

        if (provider is null)
        {
            throw new PaymentException($"Неизвестный провайдер «{requested}».");
        }

        if (!provider.IsConfigured)
        {
            throw new PaymentException($"Провайдер «{provider.Name}» не настроен.");
        }

        return provider;
    }
}
