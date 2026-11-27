using FluentAssertions;
using GameStore.Infrastructure.Security;
using Xunit;

namespace GameStore.Tests.Infrastructure;

public class Pbkdf2PasswordHasherTests
{
    private readonly Pbkdf2PasswordHasher _hasher = new(1_000);

    [Fact]
    public void Hash_and_Verify_roundtrip()
    {
        var hash = _hasher.Hash("super-secret");

        _hasher.Verify("super-secret", hash).Should().BeTrue();
    }

    [Fact]
    public void Verify_rejects_wrong_password()
    {
        var hash = _hasher.Hash("super-secret");

        _hasher.Verify("super-secret2", hash).Should().BeFalse();
    }

    [Fact]
    public void Same_password_produces_different_hashes()
    {
        var first = _hasher.Hash("super-secret");
        var second = _hasher.Hash("super-secret");

        first.Should().NotBe(second, "соль должна быть случайной");
        _hasher.Verify("super-secret", second).Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("plain-text-password")]
    [InlineData("pbkdf2-sha256$abc$def$ghi")]
    [InlineData("md5$1000$abc$def")]
    public void Verify_rejects_malformed_hash(string malformedHash)
    {
        _hasher.Verify("any", malformedHash).Should().BeFalse();
    }

    [Fact]
    public void Hash_contains_algorithm_and_iterations()
    {
        var hash = _hasher.Hash("super-secret");

        hash.Should().StartWith("pbkdf2-sha256$1000$");
    }
}
