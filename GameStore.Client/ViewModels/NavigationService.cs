using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.DependencyInjection;

namespace GameStore.Client.ViewModels;

public interface INavigationService
{
    PageViewModelBase? CurrentPage { get; }

    Task ShowStoreAsync();

    Task ShowOrdersAsync();

    Task ShowUserAsync();

    Task ShowCheckoutAsync(Guid orderId);

    Task ReloadCurrentAsync();
}

/// <summary>Навигация между страницами. Страницы создаются через DI.</summary>
public sealed partial class NavigationService : ObservableObject, INavigationService
{
    private readonly IServiceProvider _services;

    [ObservableProperty]
    private PageViewModelBase? _currentPage;

    public NavigationService(IServiceProvider services)
    {
        _services = services;
    }

    public Task ShowStoreAsync() => ShowPageAsync(_services.GetRequiredService<Pages.StorePageViewModel>());

    public Task ShowOrdersAsync() => ShowPageAsync(_services.GetRequiredService<Pages.OrdersPageViewModel>());

    public Task ShowUserAsync() => ShowPageAsync(_services.GetRequiredService<Pages.UserPageViewModel>());

    public async Task ShowCheckoutAsync(Guid orderId)
    {
        var page = _services.GetRequiredService<Pages.CheckoutPageViewModel>();
        page.SetOrder(orderId);
        await ShowPageAsync(page);
    }

    public Task ReloadCurrentAsync() => CurrentPage?.LoadAsync() ?? Task.CompletedTask;

    private async Task ShowPageAsync(PageViewModelBase page)
    {
        CurrentPage = page;
        await page.LoadAsync();
    }
}
