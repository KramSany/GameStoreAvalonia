using GameStore.Application.Abstractions;
using GameStore.Application.Abstractions.Repositories;
using GameStore.Application.Common.Exceptions;
using GameStore.Application.Mapping;
using GameStore.Contracts.Common;
using GameStore.Contracts.Users;
using GameStore.Domain.Entities;

namespace GameStore.Application.Services;

public sealed class UserService : IUserService
{
    private const int MinPasswordLength = 6;
    private const int MaxPageSize = 100;

    private readonly IUserRepository _users;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IClock _clock;
    private readonly IJwtTokenService _jwtTokenService;

    // Хеш-пустышка: проверяем его, когда пользователь не найден,
    // чтобы время ответа не выдавало существование логина.
    private readonly string _dummyHash;

    public UserService(
        IUserRepository users,
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        IClock clock,
        IJwtTokenService  jwtTokenService)
    {
        _users = users;
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _clock = clock;
        _dummyHash = passwordHasher.Hash(Guid.NewGuid().ToString("N"));
        _jwtTokenService = jwtTokenService;
    }

    public async Task<UserDto> RegisterAsync(RegisterUserDto dto, CancellationToken ct = default)
    {
        var username = User.NormalizeUsername(dto.Username);

        if (string.IsNullOrWhiteSpace(dto.Password) || dto.Password.Length < MinPasswordLength)
        {
            throw new ValidationException($"Пароль должен содержать минимум {MinPasswordLength} символов.");
        }

        if (await _users.GetByUsernameAsync(username, ct) is not null)
        {
            throw new ConflictException($"Пользователь «{username}» уже зарегистрирован.");
        }

        var user = User.Register(username, _passwordHasher.Hash(dto.Password), _clock.UtcNow);

        _users.Add(user);
        await _unitOfWork.SaveChangesAsync(ct);

        return user.ToDto();
    }

    public async Task<AuthResultDto> LoginAsync(LoginUserDto dto, CancellationToken ct = default)
    {
        var user = await _users.GetByUsernameAsync((dto.Username ?? string.Empty).Trim(), ct);

        if (user is null)
        {
            _passwordHasher.Verify(dto.Password ?? string.Empty, _dummyHash);
            throw new UnauthorizedException("Неверный логин или пароль.");
        }

        if (!_passwordHasher.Verify(dto.Password ?? string.Empty, user.PasswordHash))
        {
            throw new UnauthorizedException("Неверный логин или пароль.");
        }

        return user.ToAuthResult();
    }

    public async Task<UserDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(id, ct)
                   ?? throw NotFoundException.For("Пользователь", id);

        return user.ToDto();
    }

    public async Task<PagedResult<UserDto>> GetListAsync(int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var (items, totalCount) = await _users.ListAsync((page - 1) * pageSize, pageSize, ct);

        return new PagedResult<UserDto>
        {
            Items = items.Select(user => user.ToDto()).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }
}
