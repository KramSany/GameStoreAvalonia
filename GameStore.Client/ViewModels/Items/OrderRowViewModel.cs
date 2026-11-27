using System.Windows.Input;
using GameStore.Contracts.Orders;

namespace GameStore.Client.ViewModels.Items;

/// <summary>Строка списка заказов: готовые к показу подписи и флаги доступных действий.</summary>
public sealed class OrderRowViewModel
{
    public OrderRowViewModel(
        OrderDto order,
        ICommand payCommand,
        ICommand cancelCommand,
        ICommand refundCommand)
    {
        Order = order;
        PayCommand = payCommand;
        CancelCommand = cancelCommand;
        RefundCommand = refundCommand;
    }

    public OrderDto Order { get; }

    public ICommand PayCommand { get; }

    public ICommand CancelCommand { get; }

    public ICommand RefundCommand { get; }

    public string StatusText => Order.Status switch
    {
        OrderStatus.Pending => "Ожидает оплаты",
        OrderStatus.AwaitingPayment => "Ожидает подтверждения",
        OrderStatus.Paid => "Оплачен",
        OrderStatus.Failed => "Ошибка оплаты",
        OrderStatus.Cancelled => "Отменён",
        OrderStatus.Refunded => "Возврат средств",
        _ => Order.Status.ToString()
    };

    public string ItemsSummary => Order.Items.Count == 0
        ? "—"
        : string.Join(", ", Order.Items.Select(item => $"{item.GameName} × {item.Quantity}"));

    public decimal TotalAmount => Order.TotalAmount;

    public DateTime CreatedAtLocal => Order.CreatedAtUtc.ToLocalTime();

    public bool CanPay => Order.Status is OrderStatus.Pending or OrderStatus.AwaitingPayment or OrderStatus.Failed;

    public bool CanCancel => Order.Status is OrderStatus.Pending or OrderStatus.Failed;

    public bool CanRefund => Order.Status == OrderStatus.Paid;

    public bool HasError => !string.IsNullOrWhiteSpace(Order.FailureReason);
}
