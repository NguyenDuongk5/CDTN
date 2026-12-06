using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CDTN.BLL.Common;
using CDTN.DAL.Conventions;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace CDTN.BLL.Auth;

public interface ITokenService
{
    (string Token, DateTime ExpiresAt) CreateAccessToken(User user, DateTime nowUtc);
    string GenerateRefreshToken();
    string HashRefreshToken(string rawToken);
    TokenValidationParameters GetValidationParameters();
}

public sealed class TokenService(IOptions<JwtOptions> options) : ITokenService
{
    private readonly JwtOptions _opt = options.Value;
    private readonly JsonWebTokenHandler _handler = new();

    private SymmetricSecurityKey SigningKey => new(Encoding.UTF8.GetBytes(_opt.SigningKey));

    public (string Token, DateTime ExpiresAt) CreateAccessToken(User user, DateTime nowUtc)
    {
        var expires = nowUtc.AddMinutes(_opt.AccessTokenMinutes);
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _opt.Issuer,
            Audience = _opt.Audience,
            IssuedAt = nowUtc,
            NotBefore = nowUtc,
            Expires = expires,
            SigningCredentials = new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.UniqueName, user.Username),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
                new Claim(AppClaims.Role, RoleName(user.Role)),
                new Claim(AppClaims.MustChangePassword, user.MustChangePassword ? "true" : "false"),
                new Claim(AppClaims.PasswordVersion, PasswordVersion(user.PasswordChangedAt).ToString())
            ])
        };
        return (_handler.CreateToken(descriptor), expires);
    }

    /// <summary>256 bit ngẫu nhiên, mã hóa base64url để đặt trong cookie.</summary>
    public string GenerateRefreshToken() => Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));

    /// <summary>SHA-256 dạng hex (64 ký tự). Token có entropy cao nên không cần salt/BCrypt.</summary>
    public string HashRefreshToken(string rawToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken))).ToLowerInvariant();

    public TokenValidationParameters GetValidationParameters() => new()
    {
        ValidateIssuer = true,
        ValidIssuer = _opt.Issuer,
        ValidateAudience = true,
        ValidAudience = _opt.Audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = SigningKey,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ValidateLifetime = true,
        RequireExpirationTime = true,
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = JwtRegisteredClaimNames.UniqueName,
        RoleClaimType = AppClaims.Role
    };

    public static string RoleName(UserRole role) => UpperSnakeEnumConverter<UserRole>.ToUpperSnake(role.ToString());

    /// <summary>
    /// "Phiên bản mật khẩu" ghi vào token. Khi đổi/reset mật khẩu giá trị này đổi,
    /// mọi access token cũ bị từ chối dù chưa hết hạn.
    /// </summary>
    public static long PasswordVersion(DateTime? passwordChangedAt) =>
        passwordChangedAt is null ? 0 : new DateTimeOffset(passwordChangedAt.Value, TimeSpan.Zero).ToUnixTimeMilliseconds();
}
