using GameStore.Application.Services;
using GameStore.Contracts.Games;
using Microsoft.AspNetCore.Mvc;

namespace GameStore.API.Controllers;

/// <summary>Каталог игр.</summary>
[ApiController]
[Route("api/v1/games")]
public sealed class GamesController : ControllerBase
{
    private readonly IGameService _gameService;

    public GamesController(IGameService gameService)
    {
        _gameService = gameService;
    }

    /// <summary>Каталог с поиском по названию/жанру и пагинацией.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<Contracts.Common.PagedResult<GameDto>>> GetCatalog(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _gameService.GetCatalogAsync(search, page, pageSize, ct);
        return Ok(result);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GameDetailsDto>> GetById([FromRoute] int id, CancellationToken ct)
    {
        var game = await _gameService.GetByIdAsync(id, ct);
        return Ok(game);
    }

    /// <summary>
    /// Добавление игры. TODO: после появления аутентификации закрыть ролью Admin.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GameDetailsDto>> Create(
        [FromBody] CreateGameDto dto,
        CancellationToken ct)
    {
        var created = await _gameService.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GameDetailsDto>> Update(
        [FromRoute] int id,
        [FromBody] UpdateGameDto dto,
        CancellationToken ct)
    {
        var updated = await _gameService.UpdateAsync(id, dto, ct);
        return Ok(updated);
    }

    /// <summary>Мягкое удаление: игра остаётся в истории заказов.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate([FromRoute] int id, CancellationToken ct)
    {
        await _gameService.DeactivateAsync(id, ct);
        return NoContent();
    }
}
