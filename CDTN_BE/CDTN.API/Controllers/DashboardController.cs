using CDTN.BLL.Common;
using CDTN.BLL.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CDTN.API.Controllers;

[ApiController]
[Route("api/dashboard")]
[Authorize(Roles = "ADMIN,LECTURER")]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DashboardController(IDashboardService dashboard) : ControllerBase
{
    [HttpGet("statistics")]
    public async Task<ActionResult<ApiResponse<DashboardStatisticsDto>>> Statistics([FromQuery] DashboardQuery query, CancellationToken ct) =>
        ApiResponse<DashboardStatisticsDto>.Ok(await dashboard.GetAsync(query, ct));
}
