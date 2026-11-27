using GameStore.Contracts.Common;
using GameStore.Contracts.Users;

namespace GameStore.Application.Services;

public interface IUserService
{
    Task<UserDto> RegisterAsync(RegisterUserDto dto, CancellationToken ct = default);

    Task<AuthResultDto> LoginAsync(LoginUserDto dto, CancellationToken ct = default);

    Task<UserDto> GetByIdAsync(int id, CancellationToken ct = default);

    Task<PagedResult<UserDto>> GetListAsync(int page, int pageSize, CancellationToken ct = default);
}
