using GameStore.Application.Abstractions;
using GameStore.Application.Common.Exceptions;
using GameStore.Application.Services;
using GameStore.Contracts.Common;
using GameStore.Contracts.Orders;
using Microsoft.AspNetCore.Mvc;

namespace GameStore.API.Controllers;

/// <summary>Заказы текущего пользователя.</summary>
[ApiController]
[Route("api/v1/orders")]
public sealed class OrdersController : ControllerBase
{
    private readonly IOrderService _orderService;
    private readonly ICurrentUser _currentUser;

    public OrdersController(IOrderService orderService, ICurrentUser currentUser)
    {
        _orderService = orderService;
        _currentUser = currentUser;
    }

    /// <summary>Создание заказа. Цены берутся из каталога на сервере.</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<OrderDto>> Create(
        [FromBody] CreateOrderDto dto,
        CancellationToken ct)
    {
        var order = await _orderService.CreateAsync(RequireUserId(), dto, ct);
        return CreatedAtAction(nameof(GetById), new { id = order.Id }, order);
    }

    /// <summary>Мои заказы (новые сверху).</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<OrderDto>>> GetMine(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var orders = await _orderService.GetUserOrdersAsync(RequireUserId(), page, pageSize, ct);
        return Ok(orders);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDto>> GetById([FromRoute] Guid id, CancellationToken ct)
    {
        var order = await _orderService.GetAsync(id, RequireUserId(), ct);
        return Ok(order);
    }

    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderDto>> Cancel([FromRoute] Guid id, CancellationToken ct)
    {
        var order = await _orderService.CancelAsync(id, RequireUserId(), ct);
        return Ok(order);
    }

    private int RequireUserId() =>
        _currentUser.UserId
        ?? throw new UnauthorizedException(
            $"Не указан пользователь. Передайте заголовок {Infrastructure.HttpCurrentUser.HeaderName}.");
}
