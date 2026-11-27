namespace GameStore.Infrastructure.Payments;

/// <summary>Настройки оплаты (секция <c>Payments</c> в appsettings.json).</summary>
public sealed class PaymentOptions
{
    public const string SectionName = "Payments";

    /// <summary>Провайдер, который используется, если клиент не выбрал способ оплаты.</summary>
    public string DefaultProvider { get; set; } = MockPaymentProvider.ProviderName;

    public MockPaymentOptions Mock { get; set; } = new();

    public YooKassaOptions YooKassa { get; set; } = new();

    public YooMoneyOptions YooMoney { get; set; } = new();
}

public sealed class MockPaymentOptions
{
    /// <summary>Включать тестовую кассу. В production обязательно false.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Внешний адрес API — из него строится ссылка на тестовую страницу оплаты.</summary>
    public string PublicBaseUrl { get; set; } = "http://localhost:5066";
}

public sealed class YooKassaOptions
{
    /// <summary>shopId из личного кабинета ЮKassa.</summary>
    public string? ShopId { get; set; }

    /// <summary>Секретный ключ API.</summary>
    public string? SecretKey { get; set; }

    public string ApiBaseUrl { get; set; } = "https://api.yookassa.ru/v3";

    /// <summary>Куда вернуть покупателя после оплаты.</summary>
    public string ReturnUrl { get; set; } = "http://localhost:5066/api/v1/payments/return";

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ShopId) && !string.IsNullOrWhiteSpace(SecretKey);
}

public sealed class YooMoneyOptions
{
    /// <summary>Номер кошелька получателя (41001...).</summary>
    public string? Receiver { get; set; }

    /// <summary>Секрет для проверки подписи HTTP-уведомлений.</summary>
    public string? Secret { get; set; }

    public string QuickPayUrl { get; set; } = "https://yoomoney.ru/quickpay/confirm.xml";

    public string ReturnUrl { get; set; } = "http://localhost:5066/api/v1/payments/return";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Receiver);
}
