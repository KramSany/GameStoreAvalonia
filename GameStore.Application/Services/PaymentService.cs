using GameStore.Application.Abstractions;
using GameStore.Application.Abstractions.Payments;
using GameStore.Application.Abstractions.Repositories;
using GameStore.Application.Common.Exceptions;
using GameStore.Application.Mapping;
using GameStore.Contracts.Payments;
using GameStore.Domain.Entities;
using GameStore.Domain.Enums;
using GameStore.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace GameStore.Application.Services;

/// <summary>
/// Оркестрация оплаты. Здесь — правила «что можно оплачивать» и переходы статусов заказа;
/// всё, что специфично для конкретной кассы, спрятано за <see cref="IPaymentProvider"/>.
/// </summary>
public sealed class PaymentService : IPaymentService
{
    private readonly IOrderRepository _orders;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPaymentProviderRegistry _registry;
    private readonly IClock _clock;
    private readonly ILogger<PaymentService> _logger;

    public PaymentService(
        IOrderRepository orders,
        IUnitOfWork unitOfWork,
        IPaymentProviderRegistry registry,
        IClock clock,
        ILogger<PaymentService> logger)
    {
        _orders = orders;
        _unitOfWork = unitOfWork;
        _registry = registry;
        _clock = clock;
        _logger = logger;
    }

    public IReadOnlyList<PaymentProviderInfoDto> GetProviders()
    {
        var defaultName = _registry.DefaultProviderName;

        return _registry.GetAll()
            .Select(provider => new PaymentProviderInfoDto
            {
                Name = provider.Name,
                DisplayName = provider.DisplayName,
                IsConfigured = provider.IsConfigured,
                IsDefault = string.Equals(provider.Name, defaultName, StringComparison.OrdinalIgnoreCase)
            })
            .ToList();
    }

    public async Task<PaymentInitiatedDto> InitiateAsync(
        Guid orderId,
        int userId,
        InitiatePaymentDto dto,
        CancellationToken ct = default)
    {
        var order = await GetOwnedOrderAsync(orderId, userId, ct);

        switch (order.Status)
        {
            case OrderStatus.Paid:
                throw new ConflictException("Заказ уже оплачен.");
            case OrderStatus.Cancelled:
                throw new ConflictException("Заказ отменён — создать платёж нельзя.");
            case OrderStatus.Refunded:
                throw new ConflictException("Заказ уже возвращён.");
        }

        if (order.Items.Count == 0)
        {
            throw new ConflictException("Нельзя оплатить пустой заказ.");
        }

        var provider = _registry.Resolve(dto.Provider);

        // Идемпотентность: повторный клик «Оплатить» не должен создавать второй платёж.
        if (order.Status == OrderStatus.AwaitingPayment
            && string.Equals(order.PaymentProvider, provider.Name, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(order.ProviderPaymentId))
        {
            var existing = await GetPaymentInfoSafeAsync(provider, order.ProviderPaymentId!, ct);

            if (existing.Status == PaymentStatus.Succeeded)
            {
                await MarkPaidAsync(order, ct);
                return BuildInitiated(order, existing.ConfirmationUrl);
            }

            if (existing.Status == PaymentStatus.Pending)
            {
                return BuildInitiated(order, existing.ConfirmationUrl);
            }

            if (existing.Status == PaymentStatus.Canceled)
            {
                order.MarkFailed(existing.FailureReason ?? "Платёж отменён платёжной системой.");
                await _unitOfWork.SaveChangesAsync(ct);
            }
            else
            {
                throw new PaymentException(
                    $"Не удалось определить статус платежа '{order.ProviderPaymentId}' у провайдера «{provider.DisplayName}».");
            }
        }

        var request = new PaymentRequest(
            order.Id,
            order.TotalAmount,
            order.Currency,
            $"Оплата заказа {order.Id:N} в GameStore",
            string.IsNullOrWhiteSpace(dto.ReturnUrl) ? null : dto.ReturnUrl);

        PaymentInitResult result;
        try
        {
            result = await provider.CreatePaymentAsync(request, ct);
        }
        catch (Exception ex) when (ex is not PaymentException)
        {
            throw new PaymentException(
                $"Платёжная система «{provider.DisplayName}» недоступна: {ex.Message}", ex);
        }

        order.StartPayment(provider.Name, result.ProviderPaymentId);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Создан платёж {PaymentId} через {Provider} для заказа {OrderId} на сумму {Amount} {Currency}",
            result.ProviderPaymentId, provider.Name, order.Id, order.TotalAmount, order.Currency);

        return new PaymentInitiatedDto
        {
            OrderId = order.Id,
            Provider = provider.Name,
            ProviderPaymentId = result.ProviderPaymentId,
            ConfirmationUrl = result.ConfirmationUrl,
            Status = order.Status.ToContract()
        };
    }

    public async Task<PaymentStatusDto> GetStatusAsync(
        Guid orderId,
        int userId,
        CancellationToken ct = default)
    {
        var order = await GetOwnedOrderAsync(orderId, userId, ct);

        if (string.IsNullOrWhiteSpace(order.PaymentProvider) || string.IsNullOrWhiteSpace(order.ProviderPaymentId))
        {
            return BuildStatus(order, order.TotalAmount);
        }

        var provider = _registry.Resolve(order.PaymentProvider);
        var info = await GetPaymentInfoSafeAsync(provider, order.ProviderPaymentId!, ct);

        if (info.Status == PaymentStatus.Succeeded && order.Status != OrderStatus.Paid)
        {
            await MarkPaidAsync(order, ct);
        }
        else if (info.Status == PaymentStatus.Canceled && order.Status == OrderStatus.AwaitingPayment)
        {
            order.MarkFailed(info.FailureReason ?? "Платёж отменён платёжной системой.");
            await _unitOfWork.SaveChangesAsync(ct);
        }
        else if (info.Status == PaymentStatus.Refunded && order.Status == OrderStatus.Paid)
        {
            order.MarkRefunded();
            await _unitOfWork.SaveChangesAsync(ct);
        }

        return BuildStatus(order, info.Amount);
    }

    public async Task<PaymentStatusDto> RefundAsync(
        Guid orderId,
        int userId,
        CancellationToken ct = default)
    {
        var order = await GetOwnedOrderAsync(orderId, userId, ct);

        if (order.Status != OrderStatus.Paid)
        {
            throw new ConflictException("Возврат возможен только для оплаченного заказа.");
        }

        if (string.IsNullOrWhiteSpace(order.PaymentProvider) || string.IsNullOrWhiteSpace(order.ProviderPaymentId))
        {
            throw new ConflictException("У заказа нет данных о платеже.");
        }

        var provider = _registry.Resolve(order.PaymentProvider);

        try
        {
            await provider.RefundAsync(order.ProviderPaymentId!, order.TotalAmount, ct);
        }
        catch (Exception ex) when (ex is not PaymentException)
        {
            throw new PaymentException(
                $"Не удалось оформить возврат через «{provider.DisplayName}»: {ex.Message}", ex);
        }

        order.MarkRefunded();
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Оформлен возврат по заказу {OrderId} через {Provider}", order.Id, provider.Name);

        return BuildStatus(order, order.TotalAmount);
    }

    public async Task<bool> HandleNotificationAsync(
        string providerName,
        string rawBody,
        IReadOnlyDictionary<string, string> headers,
        CancellationToken ct = default)
    {
        IPaymentProvider provider;
        try
        {
            provider = _registry.Resolve(providerName);
        }
        catch (PaymentException ex)
        {
            _logger.LogWarning(ex, "Вебхук от неизвестного/ненастроенного провайдера {Provider}", providerName);
            return false;
        }

        var notification = provider.ParseNotification(rawBody, headers);
        if (notification is null)
        {
            _logger.LogWarning("Вебхук {Provider}: неверная подпись или неизвестный формат", provider.Name);
            return false;
        }

        var order = await _orders.GetByProviderPaymentIdAsync(provider.Name, notification.ProviderPaymentId, ct);
        if (order is null)
        {
            _logger.LogWarning(
                "Вебхук {Provider}: заказ для платежа {PaymentId} не найден",
                provider.Name, notification.ProviderPaymentId);
            return false;
        }

        // Вебхук — только сигнал. Если провайдер не подписывает уведомления,
        // авторитетный статус запрашиваем у его API, иначе оплату можно подделать.
        var status = notification.Status;
        var amount = notification.Amount;

        if (provider.RequiresServerSideVerification)
        {
            var verified = await provider.GetPaymentAsync(notification.ProviderPaymentId, ct);
            status = verified.Status;
            amount = verified.Amount;
        }

        // Защита от подмены суммы: оплата должна совпадать с суммой заказа.
        if (amount is { } paidAmount && Math.Abs(paidAmount - order.TotalAmount) > 0.01m)
        {
            _logger.LogError(
                "Вебхук {Provider}: сумма платежа {Amount} не совпадает с суммой заказа {OrderAmount} ({OrderId})",
                provider.Name, paidAmount, order.TotalAmount, order.Id);
            return false;
        }

        try
        {
            switch (status)
            {
                case PaymentStatus.Succeeded:
                    if (order.Status == OrderStatus.Paid)
                    {
                        return true; // повторное уведомление — уже обработано
                    }

                    await MarkPaidAsync(order, ct);
                    break;

                case PaymentStatus.Canceled:
                    if (order.Status == OrderStatus.AwaitingPayment)
                    {
                        order.MarkFailed("Платёж отменён платёжной системой.");
                        await _unitOfWork.SaveChangesAsync(ct);
                    }

                    break;

                case PaymentStatus.Refunded:
                    if (order.Status == OrderStatus.Paid)
                    {
                        order.MarkRefunded();
                        await _unitOfWork.SaveChangesAsync(ct);
                    }

                    break;

                default:
                    // Pending и прочие промежуточные статусы: уведомление принято, заказ не меняем.
                    break;
            }
        }
        catch (DomainException ex)
        {
            // Например, оплата пришла по отменённому заказу: не роняем вебхук, но фиксируем в логах.
            _logger.LogWarning(ex, "Вебхук {Provider}: переход статуса заказа {OrderId} отклонён", provider.Name, order.Id);
        }

        return true;
    }

    private async Task MarkPaidAsync(Order order, CancellationToken ct)
    {
        order.MarkPaid(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Заказ {OrderId} оплачен через {Provider}, платёж {PaymentId}",
            order.Id, order.PaymentProvider, order.ProviderPaymentId);
    }

    private async Task<PaymentInfo> GetPaymentInfoSafeAsync(
        IPaymentProvider provider,
        string providerPaymentId,
        CancellationToken ct)
    {
        try
        {
            return await provider.GetPaymentAsync(providerPaymentId, ct);
        }
        catch (Exception ex) when (ex is not PaymentException)
        {
            throw new PaymentException(
                $"Не удалось получить статус платежа у «{provider.DisplayName}»: {ex.Message}", ex);
        }
    }

    private async Task<Order> GetOwnedOrderAsync(Guid orderId, int userId, CancellationToken ct)
    {
        var order = await _orders.GetWithItemsAsync(orderId, ct)
                    ?? throw NotFoundException.For("Заказ", orderId);

        if (order.UserId != userId)
        {
            throw new ForbiddenException("Заказ принадлежит другому пользователю.");
        }

        return order;
    }

    private static PaymentInitiatedDto BuildInitiated(Order order, string? confirmationUrl) => new()
    {
        OrderId = order.Id,
        Provider = order.PaymentProvider ?? string.Empty,
        ProviderPaymentId = order.ProviderPaymentId ?? string.Empty,
        ConfirmationUrl = confirmationUrl ?? string.Empty,
        Status = order.Status.ToContract()
    };

    private static PaymentStatusDto BuildStatus(Order order, decimal amount) => new()
    {
        OrderId = order.Id,
        Provider = order.PaymentProvider ?? string.Empty,
        ProviderPaymentId = order.ProviderPaymentId ?? string.Empty,
        Status = order.Status.ToContract(),
        IsPaid = order.Status == OrderStatus.Paid,
        Amount = amount,
        FailureReason = order.FailureReason
    };
}
