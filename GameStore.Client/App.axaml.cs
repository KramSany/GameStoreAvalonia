using System;
using System.Net.Http;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using GameStore.Client.Configuration;
using GameStore.Client.Services;
using GameStore.Client.Services.Session;
using GameStore.Client.ViewModels;
using GameStore.Client.ViewModels.Pages;
using GameStore.Client.Views.Windows;
using Microsoft.Extensions.DependencyInjection;

namespace GameStore.Client;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var apiSettings = ApiSettings.FromEnvironment();

        var services = new ServiceCollection();

        services.AddSingleton(apiSettings);
        services.AddSingleton<IUserSession, UserSession>();

        // Один HttpClient на приложение; пользователь подставляется обработчиком.
        services.AddSingleton(provider =>
        {
            var session = provider.GetRequiredService<IUserSession>();
            var handler = new CurrentUserHandler(session)
            {
                InnerHandler = new HttpClientHandler()
            };

            return new HttpClient(handler)
            {
                BaseAddress = new Uri(apiSettings.BaseUrl),
                Timeout = TimeSpan.FromSeconds(30)
            };
        });

        services.AddSingleton<IGameApiClient, GameApiClient>();
        services.AddSingleton<IUserApiClient, UserApiClient>();
        services.AddSingleton<IOrderApiClient, OrderApiClient>();
        services.AddSingleton<IPaymentApiClient, PaymentApiClient>();

        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<MainWindowViewModel>();

        // Страницы-разделы живут всё время работы, чтобы не терять поиск и прокрутку.
        services.AddSingleton<StorePageViewModel>();
        services.AddSingleton<OrdersPageViewModel>();
        services.AddSingleton<UserPageViewModel>();

        // Экран оплаты создаётся под конкретный заказ.
        services.AddTransient<CheckoutPageViewModel>();

        Services = services.BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var viewModel = Services.GetRequiredService<MainWindowViewModel>();

            desktop.MainWindow = new MainWindow
            {
                DataContext = viewModel
            };

            Dispatcher.UIThread.Post(async () => await viewModel.InitializeAsync());
        }

        base.OnFrameworkInitializationCompleted();
    }
}
