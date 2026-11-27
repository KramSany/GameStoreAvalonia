using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GameStore.Client.Services;
using GameStore.Client.Services.Session;
using GameStore.Contracts.Orders;
using GameStore.Contracts.Payments;

namespace GameStore.Client.ViewModels.Pages;

/// <summary>
/// Оформление оплаты: показывает заказ, даёт выбрать кассу и проверить оплату.
/// Конкретная касса определяется на сервере — клиент её не знает.
/// </summary>
public sealed partial class CheckoutPageViewModel : PageViewModelBase
{
    private readonly IOrderApiClient _orderApiClient;
    private readonly IPaymentApiClient _paymentApiClient;
    private readonly INavigationService _navigation;
    private readonly IUserSession _session;

    private Guid _orderId;

    [ObservableProperty]
    private OrderDto? _order;

    [ObservableProperty]
    private PaymentProviderInfoDto? _selectedProvider;

    [ObservableProperty]
    private string? _statusMessage;

    [ObservableProperty]
    private string? _confirmationUrl;

    public CheckoutPageViewModel(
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

    public override string Title => "Оплата";

    public ObservableCollection<PaymentProviderInfoDto> Providers { get; } = new();

    public void SetOrder(Guid orderId) => _orderId = orderId;

    public bool CanPay => Order is not null
                          && Order.Status is OrderStatus.Pending or OrderStatus.Failed
                          && SelectedProvider is { IsConfigured: true };

    public IReadOnlyList<OrderItemDto> Items => Order?.Items ?? Array.Empty<OrderItemDto>();

    public decimal TotalAmount => Order?.TotalAmount ?? 0m;

    public bool IsPaid => Order?.Status == OrderStatus.Paid;

    public bool CanCancelOrder => Order is not null
                                  && Order.Status is OrderStatus.Pending or OrderStatus.Failed;

    public bool HasConfirmationUrl => !string.IsNullOrWhiteSpace(ConfirmationUrl);

    public bool HasStatusMessage => !string.IsNullOrWhiteSpace(StatusMessage);

    partial void OnStatusMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasStatusMessage));

    public string StatusText => Order?.Status switch
    {
        OrderStatus.Pending => "Ожидает оплаты",
        OrderStatus.AwaitingPayment => "Ожидает подтверждения оплаты",
        OrderStatus.Paid => "Оплачен",
        OrderStatus.Failed => "Ошибка оплаты",
        OrderStatus.Cancelled => "Отменён",
        OrderStatus.Refunded => "Возврат средств",
        _ => "—"
    };

    partial void OnOrderChanged(OrderDto? value)
    {
        OnPropertyChanged(nameof(Items));
        OnPropertyChanged(nameof(TotalAmount));
        OnPropertyChanged(nameof(IsPaid));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(CanPay));
        OnPropertyChanged(nameof(CanCancelOrder));
    }

    partial void OnConfirmationUrlChanged(string? value) =>
        OnPropertyChanged(nameof(HasConfirmationUrl));

    partial void OnSelectedProviderChanged(PaymentProviderInfoDto? value) =>
        OnPropertyChanged(nameof(CanPay));

    public override Task LoadAsync(CancellationToken ct = default) => RunGuardedAsync(async () =>
    {
        if (!_session.IsAuthenticated)
        {
            ErrorMessage = "Войдите в аккаунт, чтобы оформить заказ.";
            return;
        }

        Order = await _orderApiClient.GetAsync(_orderId, ct);

        if (Providers.Count == 0)
        {
            var providers = await _paymentApiClient.GetProvidersAsync(ct);
            foreach (var provider in providers)
            {
                Providers.Add(provider);
            }

            SelectedProvider = Providers.FirstOrDefault(provider => provider.IsConfigured)
                               ?? Providers.FirstOrDefault();
        }

        OnPropertyChanged(nameof(CanPay));
    });

    [RelayCommand]
    private Task PayAsync() => RunGuardedAsync(async () =>
    {
        if (Order is null || !CanPay)
        {
            return;
        }

        var initiated = await _paymentApiClient.InitiateAsync(_orderId, SelectedProvider?.Name);
        ConfirmationUrl = initiated.ConfirmationUrl;

        Order = await _orderApiClient.GetAsync(_orderId);
        OnPropertyChanged(nameof(CanPay));

        StatusMessage = "Открываю страницу оплаты в браузере. После оплаты нажмите «Проверить оплату».";
        OpenInBrowser(initiated.ConfirmationUrl);
    });

    [RelayCommand]
    private Task CheckPaymentAsync() => RunGuardedAsync(async () =>
    {
        var status = await _paymentApiClient.GetStatusAsync(_orderId);

        Order = await _orderApiClient.GetAsync(_orderId);
        OnPropertyChanged(nameof(CanPay));

        StatusMessage = status.IsPaid
            ? "Оплата получена. Спасибо за покупку!"
            : $"Статус платежа: {status.Status}. Если вы уже оплатили — подождите пару секунд и проверьте снова.";
    });

    [RelayCommand]
    private Task CancelOrderAsync() => RunGuardedAsync(async () =>
    {
        Order = await _orderApiClient.CancelAsync(_orderId);
        StatusMessage = "Заказ отменён.";
        OnPropertyChanged(nameof(CanPay));
    });

    [RelayCommand]
    private Task BackToStoreAsync() => _navigation.ShowStoreAsync();

    [RelayCommand]
    private Task OpenOrdersAsync() => _navigation.ShowOrdersAsync();

    private static void OpenInBrowser(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(uri.ToString()) { UseShellExecute = true });
        }
        catch (Exception)
        {
            // Браузер может быть недоступен — ссылка всё равно показана в интерфейсе.
        }
    }
}
