using CDTN.BLL.Common;
using CDTN.BLL.Teaching;
using CDTN.BLL.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CDTN.API.Controllers;

/// <summary>
/// Chức năng của giảng viên. Controller chỉ kiểm tra vai trò LECTURER; quyền theo từng lớp/nhóm/chủ đề
/// (giảng viên phụ trách chính, trưởng nhóm, giảng viên hỗ trợ) được kiểm tra ở BLL qua ILecturerAccess.
/// </summary>
[ApiController]
[Route("api/lecturer")]
[Authorize(Roles = "ADMIN,LECTURER")]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class LecturerController(
    ILecturerClassService classes, ITopicService topics, IRequestService requests,
    IStudentGroupService groups, IReportService reports) : ControllerBase
{
    private static ActionResult<ApiResponse<T>> Ok<T>(T data, string? message = null) => new OkObjectResult(ApiResponse<T>.Ok(data, message));
    private static ActionResult<ApiResponse<T>> Created<T>(T data, string? message = null) =>
        new ObjectResult(ApiResponse<T>.Ok(data, message)) { StatusCode = StatusCodes.Status201Created };

    // ---------- Lớp của tôi ----------
    [HttpGet("classes")]
    public async Task<ActionResult<ApiResponse<PagedResult<LecturerClassDto>>>> ListClasses([FromQuery] LecturerClassListQuery q, CancellationToken ct) =>
        Ok(await classes.ListClassesAsync(q, ct));

    [HttpGet("classes/{classId:int}")]
    public async Task<ActionResult<ApiResponse<LecturerClassDto>>> GetClass(int classId, CancellationToken ct) =>
        Ok(await classes.GetClassAsync(classId, ct));

    // ---------- Nhóm giảng viên phụ trách ----------
    [HttpGet("classes/{classId:int}/lecturer-groups")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<LecturerGroupDto>>>> ListGroups(int classId, CancellationToken ct) =>
        Ok(await classes.ListGroupsAsync(classId, ct));

    [HttpPost("classes/{classId:int}/lecturer-groups")]
    public async Task<ActionResult<ApiResponse<LecturerGroupDto>>> CreateGroup(int classId, CreateLecturerGroupRequest r, CancellationToken ct) =>
        Created(await classes.CreateGroupAsync(classId, r, ct), "Đã tạo nhóm giảng viên.");

    [HttpPut("lecturer-groups/{groupId:int}")]
    public async Task<ActionResult<ApiResponse<LecturerGroupDto>>> UpdateGroup(int groupId, LecturerGroupRequest r, CancellationToken ct) =>
        Ok(await classes.UpdateGroupAsync(groupId, r, ct), "Đã cập nhật nhóm giảng viên.");

    [HttpPatch("lecturer-groups/{groupId:int}/status")]
    public async Task<ActionResult<ApiResponse<LecturerGroupDto>>> SetGroupActive(int groupId, SetGroupActiveRequest r, CancellationToken ct) =>
        Ok(await classes.SetGroupActiveAsync(groupId, r.IsActive, ct), r.IsActive ? "Đã bật nhóm." : "Đã tắt nhóm.");

    [HttpDelete("lecturer-groups/{groupId:int}")]
    public async Task<ActionResult<ApiResponse>> DeleteGroup(int groupId, CancellationToken ct)
    {
        await classes.DeleteGroupAsync(groupId, ct);
        return new OkObjectResult(ApiResponse.Ok("Đã xóa nhóm giảng viên."));
    }

    // ---------- Thành viên nhóm ----------
    [HttpPost("lecturer-groups/{groupId:int}/members")]
    public async Task<ActionResult<ApiResponse<LecturerGroupDto>>> AddMember(int groupId, AddGroupMemberRequest r, CancellationToken ct) =>
        Ok(await classes.AddMemberAsync(groupId, r, ct), "Đã thêm giảng viên vào nhóm.");

    [HttpPut("lecturer-groups/{groupId:int}/members/{lecturerId:int}")]
    public async Task<ActionResult<ApiResponse<LecturerGroupDto>>> SetMemberRole(int groupId, int lecturerId, SetMemberRoleRequest r, CancellationToken ct) =>
        Ok(await classes.SetMemberRoleAsync(groupId, lecturerId, r.Role, ct), "Đã cập nhật vai trò thành viên.");

    [HttpDelete("lecturer-groups/{groupId:int}/members/{lecturerId:int}")]
    public async Task<ActionResult<ApiResponse<LecturerGroupDto>>> RemoveMember(int groupId, int lecturerId, CancellationToken ct) =>
        Ok(await classes.RemoveMemberAsync(groupId, lecturerId, ct), "Đã gỡ giảng viên khỏi nhóm.");

    // ---------- Chủ đề ----------
    [HttpGet("classes/{classId:int}/topics")]
    public async Task<ActionResult<ApiResponse<PagedResult<TopicDto>>>> ListTopics(int classId, [FromQuery] TopicListQuery q, CancellationToken ct) =>
        Ok(await topics.ListAsync(classId, q, ct));

    [HttpGet("topics/{topicId:int}")]
    public async Task<ActionResult<ApiResponse<TopicDto>>> GetTopic(int topicId, CancellationToken ct) =>
        Ok(await topics.GetAsync(topicId, ct));

    [HttpPost("lecturer-groups/{groupId:int}/topics")]
    public async Task<ActionResult<ApiResponse<TopicDto>>> CreateTopic(int groupId, TopicUpsertRequest r, CancellationToken ct) =>
        Created(await topics.CreateAsync(groupId, r, ct), "Đã tạo chủ đề (trạng thái nháp). Hãy công bố để sinh viên nhìn thấy.");

    [HttpPut("topics/{topicId:int}")]
    public async Task<ActionResult<ApiResponse<TopicDto>>> UpdateTopic(int topicId, TopicUpsertRequest r, CancellationToken ct) =>
        Ok(await topics.UpdateAsync(topicId, r, ct), "Đã cập nhật chủ đề.");

    [HttpPatch("topics/{topicId:int}/status")]
    public async Task<ActionResult<ApiResponse<HideTopicResult>>> SetTopicStatus(int topicId, SetTopicStatusRequest r, CancellationToken ct) =>
        Ok(await topics.SetStatusAsync(topicId, r.Status, ct),
            r.Status == CDTN.DAL.Enums.TopicStatus.Published ? "Đã công bố chủ đề." : "Đã ẩn chủ đề.");

    [HttpDelete("topics/{topicId:int}")]
    public async Task<ActionResult<ApiResponse>> DeleteTopic(int topicId, CancellationToken ct)
    {
        await topics.DeleteAsync(topicId, ct);
        return new OkObjectResult(ApiResponse.Ok("Đã xóa chủ đề."));
    }

    // ---------- Yêu cầu đăng ký / đề xuất của sinh viên ----------
    [HttpGet("classes/{classId:int}/requests")]
    public async Task<ActionResult<ApiResponse<PagedResult<RequestDto>>>> ListRequests(int classId, [FromQuery] RequestListQuery q, CancellationToken ct) =>
        Ok(await requests.ListAsync(classId, q, ct));

    [HttpGet("requests/{requestId:int}")]
    public async Task<ActionResult<ApiResponse<RequestDto>>> GetRequest(int requestId, CancellationToken ct) =>
        Ok(await requests.GetAsync(requestId, ct));

    [HttpPost("requests/{requestId:int}/approve")]
    public async Task<ActionResult<ApiResponse<ApproveResult>>> Approve(int requestId, ApproveRequestBody body, CancellationToken ct) =>
        Ok(await requests.ApproveAsync(requestId, body, ct), "Đã duyệt yêu cầu.");

    [HttpPost("requests/{requestId:int}/reject")]
    public async Task<ActionResult<ApiResponse<RequestDto>>> Reject(int requestId, RejectRequestBody body, CancellationToken ct) =>
        Ok(await requests.RejectAsync(requestId, body, ct), "Đã từ chối yêu cầu.");

    // ---------- Nhóm sinh viên và tiến độ ----------
    [HttpGet("classes/{classId:int}/student-groups")]
    public async Task<ActionResult<ApiResponse<PagedResult<StudentGroupDto>>>> ListStudentGroups(int classId, [FromQuery] StudentGroupListQuery q, CancellationToken ct) =>
        Ok(await groups.ListAsync(classId, q, ct));

    [HttpGet("student-groups/{groupId:int}")]
    public async Task<ActionResult<ApiResponse<StudentGroupDetailDto>>> GetStudentGroup(int groupId, CancellationToken ct) =>
        Ok(await groups.GetAsync(groupId, ct));

    [HttpPost("student-groups/{groupId:int}/progress")]
    public async Task<ActionResult<ApiResponse<ProgressUpdateDto>>> AddProgress(int groupId, AddProgressRequest r, CancellationToken ct) =>
        Created(await groups.AddProgressAsync(groupId, r, ct), "Đã cập nhật tiến độ.");

    [HttpPost("student-groups/{groupId:int}/unassign")]
    public async Task<ActionResult<ApiResponse<StudentGroupDto>>> UnassignTopic(int groupId, UnassignTopicRequest r, CancellationToken ct) =>
        Ok(await groups.UnassignAsync(groupId, r, ct), "Đã gỡ chủ đề khỏi nhóm sinh viên.");

    [HttpPost("student-groups/{groupId:int}/reservation/extend")]
    public async Task<ActionResult<ApiResponse<ExtendReservationResult>>> ExtendReservation(
        int groupId, ExtendReservationRequest r, CancellationToken ct) =>
        Ok(await groups.ExtendReservationAsync(groupId, r, ct), "Đã gia hạn thời hạn giữ chỗ.");

    /// <summary>Tìm giảng viên để thêm vào nhóm (chỉ giảng viên phụ trách chính của lớp).</summary>
    [HttpGet("classes/{classId:int}/lecturer-lookup")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<LecturerLookupDto>>>> Lookup(
        int classId, [FromQuery] int? groupId, [FromQuery] string? keyword, CancellationToken ct) =>
        Ok(await classes.LookupLecturersAsync(classId, groupId, keyword, ct));

    [HttpPost("classes/{classId:int}/lecturer-groups/{groupId:int}/reports/versions/{versionId:int}/reviews")]
    public async Task<ActionResult<ApiResponse<ReportReviewDto>>> ReviewReport(
        int classId, int groupId, int versionId, ReportReviewRequest request, CancellationToken ct) =>
        Ok(await reports.ReviewAsync(classId, groupId, versionId, request, ct), "Đã lưu đánh giá báo cáo.");

    [HttpGet("classes/{classId:int}/student-groups/{groupId:int}/reports")]
    public async Task<ActionResult<ApiResponse<ReportDto>>> GetReport(int classId, int groupId, CancellationToken ct) =>
        Ok(await reports.GetAsync(classId, groupId, ct));

    [HttpGet("classes/{classId:int}/student-groups/{groupId:int}/reports/versions/{versionId:int}/download")]
    public async Task<IActionResult> DownloadReport(int classId, int groupId, int versionId, CancellationToken ct)
    {
        var file = await reports.OpenFileAsync(classId, groupId, versionId, false, ct);
        return File(file.Content, file.ContentType, file.DownloadName, enableRangeProcessing: true);
    }

    [HttpGet("classes/{classId:int}/student-groups/{groupId:int}/reports/versions/{versionId:int}/preview")]
    public async Task<IActionResult> PreviewReport(int classId, int groupId, int versionId, CancellationToken ct)
    {
        var file = await reports.OpenFileAsync(classId, groupId, versionId, true, ct);
        Response.Headers.ContentDisposition = $"inline; filename*=UTF-8''{Uri.EscapeDataString(file.DownloadName)}";
        return File(file.Content, file.ContentType);
    }

    [HttpGet("classes/{classId:int}/student-groups/{groupId:int}/reports/reviews")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ReportReviewDto>>>> ListReportReviews(int classId, int groupId, CancellationToken ct) =>
        Ok(await reports.ListReviewsAsync(classId, groupId, ct));
}
