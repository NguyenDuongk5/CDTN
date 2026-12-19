using CDTN.BLL.Auth;
using CDTN.BLL.Common;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.IdentityModel.JsonWebTokens;

namespace CDTN.Tests;

public class TokenServiceTests
{
    private readonly TokenService _sut = new(TestHelpers.Opt(TestHelpers.Jwt()));

    private static User SampleUser() => new()
    {
        Id = 42,
        Username = "gv001",
        Role = UserRole.Lecturer,
        MustChangePassword = true,
        PasswordChangedAt = new DateTime(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc)
    };

    [Fact]
    public async Task Access_token_contains_expected_claims_and_validates()
    {
        var now = DateTime.UtcNow;
        var (token, expires) = _sut.CreateAccessToken(SampleUser(), now);

        Assert.Equal(now.AddMinutes(15), expires);

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, _sut.GetValidationParameters());
        Assert.True(result.IsValid, result.Exception?.Message);
        Assert.Equal("42", result.Claims[JwtRegisteredClaimNames.Sub]);
        Assert.Equal("LECTURER", result.Claims[AppClaims.Role]);
        Assert.Equal("true", result.Claims[AppClaims.MustChangePassword]);
        Assert.Equal(TokenService.PasswordVersion(SampleUser().PasswordChangedAt).ToString(),
            result.Claims[AppClaims.PasswordVersion]);
    }

    [Fact]
    public async Task Expired_token_is_rejected()
    {
        var (token, _) = _sut.CreateAccessToken(SampleUser(), DateTime.UtcNow.AddHours(-1));
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, _sut.GetValidationParameters());
        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Token_signed_with_another_key_is_rejected()
    {
        var other = TestHelpers.Jwt();
        other.SigningKey = "another-signing-key-0123456789-abcdefghijklmnopqrstuvwxyz";
        var (token, _) = new TokenService(TestHelpers.Opt(other)).CreateAccessToken(SampleUser(), DateTime.UtcNow);

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, _sut.GetValidationParameters());
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Refresh_tokens_are_random_and_hash_is_stable_sha256_hex()
    {
        var a = _sut.GenerateRefreshToken();
        var b = _sut.GenerateRefreshToken();
        Assert.NotEqual(a, b);
        Assert.True(a.Length >= 43);

        var hash = _sut.HashRefreshToken(a);
        Assert.Equal(64, hash.Length);
        Assert.Matches("^[0-9a-f]{64}$", hash);
        Assert.Equal(hash, _sut.HashRefreshToken(a));
        Assert.NotEqual(hash, _sut.HashRefreshToken(b));
    }

    [Fact]
    public void Short_signing_key_is_detected()
    {
        var opt = TestHelpers.Jwt();
        opt.SigningKey = "too-short";
        Assert.False(opt.HasValidSigningKey);
        Assert.True(TestHelpers.Jwt().HasValidSigningKey);
    }
}
