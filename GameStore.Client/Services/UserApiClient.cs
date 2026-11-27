using GameStore.Contracts.Common;
using GameStore.Contracts.Users;

namespace GameStore.Client.Services;

public interface IUserApiClient
{
    Task<AuthResultDto> LoginAsync(string username, string password, CancellationToken ct = default);

    Task<UserDto> RegisterAsync(string username, string password, CancellationToken ct = default);

    Task<PagedResult<UserDto>> GetUsersAsync(int page = 1, int pageSize = 50, CancellationToken ct = default);
}

public sealed class UserApiClient : ApiClientBase, IUserApiClient
{
    public UserApiClient(HttpClient httpClient) : base(httpClient)
    {
    }

    public Task<AuthResultDto> LoginAsync(string username, string password, CancellationToken ct = default) =>
        PostAsync<LoginUserDto, AuthResultDto>(
            "users/login",
            new LoginUserDto { Username = username, Password = password },
            ct);

    public Task<UserDto> RegisterAsync(string username, string password, CancellationToken ct = default) =>
        PostAsync<RegisterUserDto, UserDto>(
            "users/register",
            new RegisterUserDto { Username = username, Password = password },
            ct);

    public Task<PagedResult<UserDto>> GetUsersAsync(
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default) =>
        GetAsync<PagedResult<UserDto>>($"users?page={page}&pageSize={pageSize}", ct);
}
