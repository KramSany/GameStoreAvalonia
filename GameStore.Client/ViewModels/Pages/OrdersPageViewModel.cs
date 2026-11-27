using System.Collections.ObjectModel;
using GameStore.Client.Services;
using GameStore.Client.Services.Session;
using GameStore.Client.ViewModels.Items;
using GameStore.Contracts.Orders;
using CommunityToolkit.Mvvm.Input;

namespace GameStore.Client.ViewModels.Pages;

/// <summary>История заказов пользователя и быстрые действия.</summary>
public sealed partial class OrdersPageViewModel : PageViewModelBase
{
    private readonly IOrderApiClient _orderApiClient;
    private readonly IPaymentApiClient _paymentApiClient;
    private readonly INavigationService _navigation;
    private readonly IUserSession _session;

    private readonly ObservableCollection<OrderRowViewModel> _orders = new();

    public OrdersPageViewModel(
        IOrderApiClient orderApiClient,
        IPaymentApiClient paymentApiClient,
        INavigationService navigation,
        IUserSession session)
    {
        _orderApiClient = orderApiClient;
        _paymentApiClient = paymentApiClient;
        _navigation = navigation;
        _session = session;
    }

    public override string Title => "Мои заказы";

    public ObservableCollection<OrderRowViewModel> Orders => _orders;

    public bool IsAuthenticated => _session.IsAuthenticated;

    public override Task LoadAsync(CancellationToken ct = default) => RunGuardedAsync(async () =>
    {
        if (!_session.IsAuthenticated)
        {
            ErrorMessage = "Войдите в аккаунт, чтобы увидеть свои заказы.";
            return;
        }

        var result = await _orderApiClient.GetMineAsync(ct: ct);

        _orders.Clear();
        foreach (var order in result.Items)
        {
            _orders.Add(new OrderRowViewModel(
                order,
                OpenCheckoutCommand,
                CancelCommand,
                RefundCommand));
        }
    });

    [RelayCommand]
    private Task OpenCheckoutAsync(OrderDto? order) =>
        order is null ? Task.CompletedTask : _navigation.ShowCheckoutAsync(order.Id);

    [RelayCommand]
    private Task CancelAsync(OrderDto? order) => RunGuardedAsync(async () =>
    {
        if (order is null)
        {
            return;
        }

        await _orderApiClient.CancelAsync(order.Id);
        await LoadAsync();
    });

    [RelayCommand]
    private Task RefundAsync(OrderDto? order) => RunGuardedAsync(async () =>
    {
        if (order is null)
        {
            return;
        }

        await _paymentApiClient.RefundAsync(order.Id);
        await LoadAsync();
    });
}
