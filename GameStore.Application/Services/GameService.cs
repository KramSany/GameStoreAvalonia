using GameStore.Application.Abstractions;
using GameStore.Application.Abstractions.Repositories;
using GameStore.Application.Common.Exceptions;
using GameStore.Application.Mapping;
using GameStore.Contracts.Common;
using GameStore.Contracts.Games;
using GameStore.Domain.Entities;

namespace GameStore.Application.Services;

public sealed class GameService : IGameService
{
    private const int MaxPageSize = 100;

    private readonly IGameRepository _games;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public GameService(IGameRepository games, IUnitOfWork unitOfWork, IClock clock)
    {
        _games = games;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<PagedResult<GameDto>> GetCatalogAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var (items, totalCount) = await _games.SearchAsync(search, (page - 1) * pageSize, pageSize, ct);

        return new PagedResult<GameDto>
        {
            Items = items.Select(game => game.ToDto()).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<GameDetailsDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var game = await _games.GetByIdAsync(id, ct)
                   ?? throw NotFoundException.For("Игра", id);

        return game.ToDetailsDto();
    }

    public async Task<GameDetailsDto> CreateAsync(CreateGameDto dto, CancellationToken ct = default)
    {
        var normalizedName = (dto.Name ?? string.Empty).Trim();

        if (await _games.NameExistsAsync(normalizedName, ct))
        {
            throw new ConflictException($"Игра с названием «{normalizedName}» уже есть в каталоге.");
        }

        var game = Game.Create(normalizedName, dto.Genre, dto.Description, dto.Price, _clock.UtcNow);

        _games.Add(game);
        await _unitOfWork.SaveChangesAsync(ct);

        return game.ToDetailsDto();
    }

    public async Task<GameDetailsDto> UpdateAsync(int id, UpdateGameDto dto, CancellationToken ct = default)
    {
        var game = await _games.GetByIdAsync(id, ct)
                   ?? throw NotFoundException.For("Игра", id);

        game.Update(dto.Name, dto.Genre, dto.Description, dto.Price);
        await _unitOfWork.SaveChangesAsync(ct);

        return game.ToDetailsDto();
    }

    public async Task DeactivateAsync(int id, CancellationToken ct = default)
    {
        var game = await _games.GetByIdAsync(id, ct)
                   ?? throw NotFoundException.For("Игра", id);

        game.Deactivate();
        await _unitOfWork.SaveChangesAsync(ct);
    }
}
