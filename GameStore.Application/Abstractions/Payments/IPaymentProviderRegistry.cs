namespace GameStore.Application.Abstractions.Payments;

/// <summary>Реестр доступных платёжных провайдеров (стратегия выбора кассы).</summary>
public interface IPaymentProviderRegistry
{
    /// <summary>Имя провайдера по умолчанию из конфигурации.</summary>
    string DefaultProviderName { get; }

    IReadOnlyList<IPaymentProvider> GetAll();

    /// <summary>
    /// Возвращает провайдера по имени (null/пусто — провайдер по умолчанию).
    /// Бросает <see cref="Common.Exceptions.PaymentException"/>, если провайдер неизвестен или не настроен.
    /// </summary>
    IPaymentProvider Resolve(string? name);
}
