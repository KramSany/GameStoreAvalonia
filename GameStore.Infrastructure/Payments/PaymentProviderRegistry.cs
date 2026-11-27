using GameStore.Application.Abstractions.Payments;
using GameStore.Application.Common.Exceptions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GameStore.Infrastructure.Payments;

/// <summary>
/// Выбор кассы по имени. Новый провайдер достаточно зарегистрировать в DI —
/// этот класс и сервисы оплаты менять не нужно.
/// </summary>
public sealed class PaymentProviderRegistry : IPaymentProviderRegistry
{
    private readonly IReadOnlyList<IPaymentProvider> _providers;
    private readonly PaymentOptions _options;
    private readonly ILogger<PaymentProviderRegistry> _logger;

    public PaymentProviderRegistry(
        IEnumerable<IPaymentProvider> providers,
        IOptions<PaymentOptions> options,
        ILogger<PaymentProviderRegistry> logger)
    {
        _providers = providers.ToList();
        _options = options.Value;
        _logger = logger;
    }

    public string DefaultProviderName => _options.DefaultProvider;

    public IReadOnlyList<IPaymentProvider> GetAll() => _providers;

    public IPaymentProvider Resolve(string? name)
    {
        var requested = string.IsNullOrWhiteSpace(name)
            ? _options.DefaultProvider
            : name.Trim();

        var provider = _providers.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, requested, StringComparison.OrdinalIgnoreCase));

        if (provider is null)
        {
            throw new PaymentException(
                $"Неизвестный платёжный провайдер «{requested}». Доступны: {string.Join(", ", _providers.Select(p => p.Name))}.");
        }

        if (!provider.IsConfigured)
        {
            throw new PaymentException(
                $"Платёжный провайдер «{provider.DisplayName}» не настроен: проверьте раздел Payments в конфигурации.");
        }

        _logger.LogDebug("Выбран платёжный провайдер {Provider}", provider.Name);
        return provider;
    }
}
