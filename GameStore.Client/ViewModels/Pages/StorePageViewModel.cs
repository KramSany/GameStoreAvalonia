using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GameStore.Client.Services;
using GameStore.Client.Services.Session;
using GameStore.Client.ViewModels.Items;
using GameStore.Contracts.Games;
using GameStore.Contracts.Orders;

namespace GameStore.Client.ViewModels.Pages;

/// <summary>Каталог: поиск, список игр, покупка в один клик.</summary>
public sealed partial class StorePageViewModel : PageViewModelBase
{
    private readonly IGameApiClient _gameApiClient;
    private readonly IOrderApiClient _orderApiClient;
    private readonly INavigationService _navigation;
    private readonly IUserSession _session;

    [ObservableProperty]
    private string? _searchText;

    public StorePageViewModel(
        IGameApiClient gameApiClient,
        IOrderApiClient orderApiClient,
        INavigationService navigation,
        IUserSession session)
    {
        _gameApiClient = gameApiClient;
        _orderApiClient = orderApiClient;
        _navigation = navigation;
        _session = session;
    }

    public override string Title => "Магазин";

    public ObservableCollection<GameCardViewModel> Games { get; } = new();

    public override Task LoadAsync(CancellationToken ct = default) => RunGuardedAsync(async () =>
    {
        var catalog = await _gameApiClient.GetCatalogAsync(SearchText, ct);

        Games.Clear();
        foreach (var game in catalog.Items)
        {
            Games.Add(new GameCardViewModel(game, BuyCommand));
        }
    });

    [RelayCommand]
    private Task SearchAsync() => LoadAsync();

    [RelayCommand]
    private async Task BuyAsync(GameDto? game)
    {
        if (game is null || IsBusy)
        {
            return;
        }

        if (!_session.IsAuthenticated)
        {
            ErrorMessage = "Сначала войдите в аккаунт — раздел «Аккаунт» в меню слева.";
            return;
        }

        await RunGuardedAsync(async () =>
        {
            var order = await _orderApiClient.CreateAsync(
                new[] { new CreateOrderItemDto { GameId = game.Id, Quantity = 1 } });

            await _navigation.ShowCheckoutAsync(order.Id);
        });
    }
}
