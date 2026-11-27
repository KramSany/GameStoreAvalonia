using GameStore.Application.Abstractions;
using GameStore.Application.Abstractions.Payments;
using GameStore.Application.Abstractions.Repositories;
using GameStore.Infrastructure.Payments;
using GameStore.Infrastructure.Persistence;
using GameStore.Infrastructure.Persistence.Repositories;
using GameStore.Infrastructure.Security;
using GameStore.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace GameStore.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Регистрация БД, репозиториев, хешера и платёжных провайдеров.</summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = "Data Source=gamestore.db";
        }

        services.AddDbContext<GameStoreDbContext>(options => options.UseSqlite(connectionString));

        // DbContext сам реализует IUnitOfWork — отдельный класс не нужен.
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<GameStoreDbContext>());

        services.AddScoped<IGameRepository, GameRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();

        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();

        return services.AddPayments(configuration);
    }

    private static IServiceCollection AddPayments(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var paymentOptions = ReadPaymentOptions(configuration);
        services.AddSingleton<IOptions<PaymentOptions>>(Options.Create(paymentOptions));

        // Один HttpClient на процесс: таймауты и заголовки задаются в провайдерах.
        services.AddSingleton(_ => new HttpClient { Timeout = TimeSpan.FromSeconds(30) });

        services.AddSingleton<MockPaymentStore>();
        services.AddSingleton<IPaymentProvider, MockPaymentProvider>();
        services.AddSingleton<IPaymentProvider, YooKassaPaymentProvider>();
        services.AddSingleton<IPaymentProvider, YooMoneyPaymentProvider>();
        services.AddSingleton<IPaymentProviderRegistry, PaymentProviderRegistry>();

        return services;
    }

    /// <summary>
    /// Читаем настройки вручную: Infrastructure — библиотека без ASP.NET Core,
    /// поэтому не тянем extra-пакеты ради биндинга.
    /// </summary>
    private static PaymentOptions ReadPaymentOptions(IConfiguration configuration)
    {
        var section = configuration.GetSection(PaymentOptions.SectionName);

        return new PaymentOptions
        {
            DefaultProvider = section["DefaultProvider"] ?? MockPaymentProvider.ProviderName,
            Mock = new MockPaymentOptions
            {
                // По умолчанию выключено: тестовая касса не должна работать в production.
                Enabled = bool.TryParse(section["Mock:Enabled"], out var enabled) && enabled,
                PublicBaseUrl = section["Mock:PublicBaseUrl"] ?? "http://localhost:5066"
            },
            YooKassa = new YooKassaOptions
            {
                ShopId = section["YooKassa:ShopId"],
                SecretKey = section["YooKassa:SecretKey"],
                ApiBaseUrl = section["YooKassa:ApiBaseUrl"] ?? "https://api.yookassa.ru/v3",
                ReturnUrl = section["YooKassa:ReturnUrl"] ?? "http://localhost:5066/api/v1/payments/return"
            },
            YooMoney = new YooMoneyOptions
            {
                Receiver = section["YooMoney:Receiver"],
                Secret = section["YooMoney:Secret"],
                QuickPayUrl = section["YooMoney:QuickPayUrl"] ?? "https://yoomoney.ru/quickpay/confirm.xml",
                ReturnUrl = section["YooMoney:ReturnUrl"] ?? "http://localhost:5066/api/v1/payments/return"
            }
        };
    }
}
