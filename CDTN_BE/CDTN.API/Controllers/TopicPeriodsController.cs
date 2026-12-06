using CDTN.BLL.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CDTN.API.Controllers;

/// <summary>
/// Compatibility endpoint for the retired TopicPeriod/Owner workflow.
/// The internal model is intentionally retained until a separate data-retirement plan is approved.
/// </summary>
[ApiController]
[Route("api/topic-periods")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class TopicPeriodsController : ControllerBase
{
    internal const string RetiredCode = "TOPIC_PERIOD_RETIRED";
    internal const string RetiredMessage =
        "Chức năng đợt đăng ký đề tài đã ngừng sử dụng theo tài liệu nghiệp vụ mới.";

    [AcceptVerbs("GET", "POST", "PUT", "PATCH", "DELETE")]
    [Route("")]
    [Route("{**path}")]
    public IActionResult Gone() => StatusCode(StatusCodes.Status410Gone, new ErrorResponse
    {
        Code = RetiredCode,
        Message = RetiredMessage,
        TraceId = HttpContext.TraceIdentifier
    });
}
