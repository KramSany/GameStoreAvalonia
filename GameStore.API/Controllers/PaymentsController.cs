using System.Globalization;
using System.Text;
using GameStore.Application.Abstractions;
using GameStore.Application.Common.Exceptions;
using GameStore.Application.Services;
using GameStore.Contracts.Payments;
using GameStore.Infrastructure.Payments;
using Microsoft.AspNetCore.Mvc;

namespace GameStore.API.Controllers;

/// <summary>
/// Оплата заказов. Контроллер не знает про конкретные кассы — только про <see cref="IPaymentService"/>.
/// </summary>
[ApiController]
[Route("api/v1/payments")]
public sealed class PaymentsController : ControllerBase
{
    private readonly IPaymentService _paymentService;
    private readonly ICurrentUser _currentUser;
    private readonly MockPaymentStore _mockPaymentStore;
    private readonly IHostEnvironment _environment;

    public PaymentsController(
        IPaymentService paymentService,
        ICurrentUser currentUser,
        MockPaymentStore mockPaymentStore,
        IHostEnvironment environment)
    {
        _paymentService = paymentService;
        _currentUser = currentUser;
        _mockPaymentStore = mockPaymentStore;
        _environment = environment;
    }

    /// <summary>Доступные способы оплаты (для выбора в UI).</summary>
    [HttpGet("providers")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<PaymentProviderInfoDto>> GetProviders() =>
        Ok(_paymentService.GetProviders());

    /// <summary>Создать платёж по заказу и получить ссылку на страницу оплаты.</summary>
    [HttpPost("orders/{orderId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<PaymentInitiatedDto>> Initiate(
        [FromRoute] Guid orderId,
        [FromBody] InitiatePaymentDto? dto,
        CancellationToken ct)
    {
        var result = await _paymentService.InitiateAsync(
            orderId, RequireUserId(), dto ?? new InitiatePaymentDto(), ct);

        return Ok(result);
    }

    /// <summary>Проверить статус оплаты (в том числе после возврата со страницы кассы).</summary>
    [HttpGet("orders/{orderId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<PaymentStatusDto>> GetStatus(
        [FromRoute] Guid orderId,
        CancellationToken ct)
    {
        var status = await _paymentService.GetStatusAsync(orderId, RequireUserId(), ct);
        return Ok(status);
    }

    [HttpPost("orders/{orderId:guid}/refund")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PaymentStatusDto>> Refund(
        [FromRoute] Guid orderId,
        CancellationToken ct)
    {
        var status = await _paymentService.RefundAsync(orderId, RequireUserId(), ct);
        return Ok(status);
    }

    /// <summary>
    /// Вебхук платёжной системы. ЮKassa/ЮMoney вызывают его сами, а mock-провайдер —
    /// со своей тестовой страницы оплаты.
    /// </summary>
    [HttpPost("webhook/{provider}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Webhook([FromRoute] string provider, CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        var body = await reader.ReadToEndAsync(ct);

        var headers = Request.Headers.ToDictionary(
            header => header.Key,
            header => header.Value.ToString(),
            StringComparer.OrdinalIgnoreCase);

        var handled = await _paymentService.HandleNotificationAsync(provider, body, headers, ct);

        return handled
            ? Ok(new { received = true })
            : BadRequest(new
            {
                received = false,
                message = "Уведомление не принято: неизвестный платёж, неверная подпись или несовпадение суммы."
            });
    }

    /// <summary>Страница-заглушка тестовой кассы (только Development).</summary>
    [HttpGet("mock/checkout/{paymentId}")]
    public ActionResult MockCheckout([FromRoute] string paymentId)
    {
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        var payment = _mockPaymentStore.Get(paymentId);
        if (payment is null)
        {
            return NotFound();
        }

        var amount = payment.Amount.ToString("0.00", CultureInfo.InvariantCulture);

        var html = $$"""
            <!DOCTYPE html>
            <html lang="ru">
            <head>
              <meta charset="utf-8">
              <title>Тестовая оплата GameStore</title>
              <style>
                body { margin:0; height:100vh; display:flex; align-items:center; justify-content:center;
                       font-family: system-ui, sans-serif; background:#171a21; color:#c7d5e0; }
                .card { background:#1b2838; padding:32px; border-radius:8px; max-width:420px; text-align:center;
                        border:1px solid #2a475e; }
                h1 { font-size:20px; margin:0 0 16px; color:#66c0f4; }
                .amount { font-size:28px; color:#beee11; margin:16px 0; }
                button { padding:12px 24px; margin:6px; border:0; border-radius:4px; cursor:pointer;
                         background:#4c6c2c; color:#fff; font-size:15px; }
                button.secondary { background:#3d4450; }
                #result { margin-top:20px; color:#8f98a0; }
              </style>
            </head>
            <body>
              <div class="card">
                <h1>Тестовая касса</h1>
                <div>Заказ: {{payment.OrderId}}</div>
                <div class="amount">{{amount}} ₽</div>
                <div id="buttons">
                  <button onclick="pay('succeeded')">Оплатить</button>
                  <button class="secondary" onclick="pay('canceled')">Отменить</button>
                </div>
                <div id="result"></div>
              </div>
              <script>
                async function pay(status) {
                  const response = await fetch('/api/v1/payments/webhook/mock', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ providerPaymentId: '{{paymentId}}', status: status, amount: {{amount}} })
                  });
                  document.getElementById('buttons').style.display = 'none';
                  document.getElementById('result').textContent = response.ok
                    ? (status === 'succeeded'
                        ? 'Готово! Вернитесь в приложение и нажмите «Проверить оплату».'
                        : 'Платёж отменён.')
                    : 'Не удалось отправить уведомление об оплате.';
                }
              </script>
            </body>
            </html>
            """;

        return Content(html, "text/html; charset=utf-8");
    }

    /// <summary>Куда касса возвращает покупателя после оплаты.</summary>
    [HttpGet("return")]
    public ActionResult PaymentReturn() => Content(
        """
        <!DOCTYPE html>
        <html lang="ru"><head><meta charset="utf-8"><title>GameStore</title>
        <style>body{margin:0;height:100vh;display:flex;align-items:center;justify-content:center;
        font-family:system-ui,sans-serif;background:#171a21;color:#c7d5e0;text-align:center}</style>
        </head><body><div><h1>Спасибо за покупку!</h1>
        <p>Вернитесь в приложение GameStore — статус заказа обновится автоматически.</p></div></body></html>
        """,
        "text/html; charset=utf-8");

    private int RequireUserId() =>
        _currentUser.UserId
        ?? throw new UnauthorizedException(
            $"Не указан пользователь. Передайте заголовок {Infrastructure.HttpCurrentUser.HeaderName}.");
}
