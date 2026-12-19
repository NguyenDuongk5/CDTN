using System.Security.Claims;
using CDTN.BLL.Common;
using CDTN.DAL.Enums;
using Microsoft.IdentityModel.JsonWebTokens;

namespace CDTN.API.Infrastructure;

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public int UserId =>
        int.TryParse(Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id)
            ? id
            : throw AppException.Unauthorized(ErrorCodes.Unauthenticated, "Vui lòng đăng nhập.");

    public UserRole Role =>
        Enum.TryParse<UserRole>(Principal?.FindFirstValue(AppClaims.Role)?.Replace("_", ""), true, out var role)
            ? role
            : throw AppException.Unauthorized(ErrorCodes.Unauthenticated, "Vui lòng đăng nhập.");
}
