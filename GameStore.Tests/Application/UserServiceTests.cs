using FluentAssertions;
using GameStore.Application.Abstractions;
using GameStore.Application.Common.Exceptions;
using GameStore.Application.Services;
using GameStore.Contracts.Users;
using GameStore.Infrastructure.Security;
using GameStore.Tests.Fakes;
using Xunit;

namespace GameStore.Tests.Application;

public class UserServiceTests
{
    private readonly InMemoryUserRepository _users = new();
    private readonly InMemoryUnitOfWork _unitOfWork = new();
    private readonly FakeClock _clock = new();
    private readonly IJwtTokenService _jwtTokenService;

    // Мало итераций — тесты не должны страдать от криптографии.
    private readonly Pbkdf2PasswordHasher _hasher = new(1_000);

    private UserService CreateService() => new(_users, _unitOfWork, _hasher, _clock, _jwtTokenService);
// todo Продолжтьб делать Application слой + тесты(Токены входа)
    [Fact]
    public async Task Register_stores_hash_instead_of_plain_password()
    {
        var service = CreateService();

        var created = await service.RegisterAsync(new RegisterUserDto
        {
            Username = "player_one",
            Password = "super-secret"
        });

        created.Username.Should().Be("player_one");

        var stored = _users.Users.Single();
        stored.PasswordHash.Should().NotBe("super-secret");
        stored.PasswordHash.Should().StartWith("pbkdf2-sha256$");
        _hasher.Verify("super-secret", stored.PasswordHash).Should().BeTrue();
        _unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Register_rejects_duplicate_username()
    {
        var service = CreateService();
        var dto = new RegisterUserDto { Username = "player_one", Password = "super-secret" };

        await service.RegisterAsync(dto);

        var act = () => service.RegisterAsync(dto);

        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Register_rejects_too_short_password()
    {
        var service = CreateService();

        var act = () => service.RegisterAsync(new RegisterUserDto
        {
            Username = "player_one",
            Password = "123"
        });

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task Login_returns_user_for_valid_credentials()
    {
        var service = CreateService();
        await service.RegisterAsync(new RegisterUserDto { Username = "player_one", Password = "super-secret" });

        var result = await service.LoginAsync(new LoginUserDto
        {
            Username = "player_one",
            Password = "super-secret"
        });

        result.Username.Should().Be("player_one");
        result.UserId.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Login_rejects_wrong_password()
    {
        var service = CreateService();
        await service.RegisterAsync(new RegisterUserDto { Username = "player_one", Password = "super-secret" });

        var act = () => service.LoginAsync(new LoginUserDto
        {
            Username = "player_one",
            Password = "wrong-password"
        });

        await act.Should().ThrowAsync<UnauthorizedException>();
    }

    [Fact]
    public async Task Login_rejects_unknown_user()
    {
        var service = CreateService();

        var act = () => service.LoginAsync(new LoginUserDto
        {
            Username = "nobody",
            Password = "super-secret"
        });

        await act.Should().ThrowAsync<UnauthorizedException>();
    }
}
