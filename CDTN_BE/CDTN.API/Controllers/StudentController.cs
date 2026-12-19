using CDTN.BLL.AI;
using CDTN.BLL.Common;
using CDTN.BLL.Students;
using CDTN.BLL.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CDTN.API.Controllers;

[ApiController]
[Route("api/student")]
[Authorize(Roles = "STUDENT")]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StudentController(
    IStudentClassService classes,
    IStudentInvitationService invitations,
    ITopicSuggestionService aiSuggestions,
    IReportService reports) : ControllerBase
{
    [HttpGet("classes")]
    public async Task<ActionResult<ApiResponse<PagedResult<StudentClassDto>>>> ListClasses(
        [FromQuery] StudentClassListQuery query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResult<StudentClassDto>>.Ok(await classes.ListAsync(query, ct)));

    [HttpGet("classes/{classId:int}")]
    public async Task<ActionResult<ApiResponse<StudentClassDto>>> GetClass(int classId, CancellationToken ct) =>
        Ok(ApiResponse<StudentClassDto>.Ok(await classes.GetAsync(classId, ct)));

    [HttpGet("classes/{classId:int}/my-group")]
    public async Task<ActionResult<ApiResponse<StudentCurrentGroupDto?>>> GetCurrentGroup(
        int classId, CancellationToken ct) =>
        Ok(ApiResponse<StudentCurrentGroupDto?>.Ok(await classes.GetCurrentGroupAsync(classId, ct)));

    [HttpGet("classes/{classId:int}/my-group/progress")]
    public async Task<ActionResult<ApiResponse<PagedResult<StudentProgressUpdateDto>>>> ListCurrentGroupProgress(
        int classId, [FromQuery] StudentProgressListQuery query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResult<StudentProgressUpdateDto>>.Ok(
            await classes.ListCurrentGroupProgressAsync(classId, query, ct)));

    [HttpPost("classes/{classId:int}/my-group/start")]
    public async Task<ActionResult<ApiResponse<StartAssignmentResult>>> StartCurrentGroup(
        int classId, CancellationToken ct) =>
        Ok(ApiResponse<StartAssignmentResult>.Ok(
            await classes.StartCurrentGroupAsync(classId, ct), "Nhóm đã bắt đầu thực hiện chủ đề."));

    [HttpPost("classes/{classId:int}/my-group/leave")]
    public async Task<ActionResult<ApiResponse<LeaveStudentGroupResult>>> LeaveCurrentGroup(
        int classId, CancellationToken ct) =>
        Ok(ApiResponse<LeaveStudentGroupResult>.Ok(
            await classes.LeaveCurrentGroupAsync(classId, ct), "Đã rời nhóm sinh viên."));

    [HttpPost("classes/{classId:int}/my-group/leader/transfer")]
    public async Task<ActionResult<ApiResponse<TransferStudentGroupLeaderResult>>> TransferCurrentGroupLeader(
        int classId, TransferStudentGroupLeaderRequest request, CancellationToken ct) =>
        Ok(ApiResponse<TransferStudentGroupLeaderResult>.Ok(
            await classes.TransferCurrentGroupLeaderAsync(classId, request, ct), "Đã cập nhật trưởng nhóm sinh viên."));

    [HttpGet("classes/{classId:int}/my-group/invitation-candidates")]
    public async Task<ActionResult<ApiResponse<PagedResult<InvitationCandidateDto>>>> ListInvitationCandidates(
        int classId, [FromQuery] InvitationCandidateQuery query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResult<InvitationCandidateDto>>.Ok(await invitations.ListCandidatesAsync(classId, query, ct)));

    [HttpGet("classes/{classId:int}/my-group/invitations")]
    public async Task<ActionResult<ApiResponse<PagedResult<StudentInvitationDto>>>> ListOutgoingInvitations(
        int classId, [FromQuery] StudentInvitationListQuery query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResult<StudentInvitationDto>>.Ok(await invitations.ListOutgoingAsync(classId, query, ct)));

    [HttpPost("classes/{classId:int}/my-group/invitations")]
    public async Task<ActionResult<ApiResponse<StudentInvitationDto>>> CreateInvitation(
        int classId, CreateStudentInvitationRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created,
            ApiResponse<StudentInvitationDto>.Ok(await invitations.CreateAsync(classId, request, ct), "Đã gửi lời mời."));

    [HttpPost("classes/{classId:int}/my-group/invitations/{invitationId:int}/cancel")]
    public async Task<ActionResult<ApiResponse<StudentInvitationDto>>> CancelInvitation(
        int classId, int invitationId, CancellationToken ct) =>
        Ok(ApiResponse<StudentInvitationDto>.Ok(await invitations.CancelAsync(classId, invitationId, ct), "Đã thu hồi lời mời."));

    [HttpGet("invitations")]
    public async Task<ActionResult<ApiResponse<PagedResult<StudentInvitationDto>>>> ListReceivedInvitations(
        [FromQuery] StudentInvitationListQuery query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResult<StudentInvitationDto>>.Ok(await invitations.ListReceivedAsync(query, ct)));

    [HttpGet("invitations/{invitationId:int}")]
    public async Task<ActionResult<ApiResponse<StudentInvitationDto>>> GetReceivedInvitation(
        int invitationId, CancellationToken ct) =>
        Ok(ApiResponse<StudentInvitationDto>.Ok(await invitations.GetReceivedAsync(invitationId, ct)));

    [HttpPost("invitations/{invitationId:int}/accept")]
    public async Task<ActionResult<ApiResponse<StudentInvitationDto>>> AcceptInvitation(
        int invitationId, CancellationToken ct) =>
        Ok(ApiResponse<StudentInvitationDto>.Ok(await invitations.AcceptAsync(invitationId, ct), "Đã tham gia nhóm."));

    [HttpPost("invitations/{invitationId:int}/decline")]
    public async Task<ActionResult<ApiResponse<StudentInvitationDto>>> DeclineInvitation(
        int invitationId, CancellationToken ct) =>
        Ok(ApiResponse<StudentInvitationDto>.Ok(await invitations.DeclineAsync(invitationId, ct), "Đã từ chối lời mời."));

    [HttpGet("classes/{classId:int}/requests")]
    public async Task<ActionResult<ApiResponse<PagedResult<StudentRequestTrackingDto>>>> ListRequests(
        int classId, [FromQuery] StudentRequestListQuery query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResult<StudentRequestTrackingDto>>.Ok(
            await classes.ListRequestsAsync(classId, query, ct)));

    [HttpGet("classes/{classId:int}/requests/{requestId:int}")]
    public async Task<ActionResult<ApiResponse<StudentRequestTrackingDto>>> GetRequest(
        int classId, int requestId, CancellationToken ct) =>
        Ok(ApiResponse<StudentRequestTrackingDto>.Ok(
            await classes.GetRequestAsync(classId, requestId, ct)));

    [HttpGet("classes/{classId:int}/lecturer-groups")]
    public async Task<ActionResult<ApiResponse<PagedResult<StudentLecturerGroupDto>>>> ListLecturerGroups(
        int classId, [FromQuery] StudentLecturerGroupListQuery query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResult<StudentLecturerGroupDto>>.Ok(
            await classes.ListLecturerGroupsAsync(classId, query, ct)));

    [HttpGet("classes/{classId:int}/lecturer-groups/{groupId:int}/topics")]
    public async Task<ActionResult<ApiResponse<PagedResult<StudentTopicDto>>>> ListTopics(
        int classId, int groupId, [FromQuery] StudentTopicListQuery query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResult<StudentTopicDto>>.Ok(
            await classes.ListTopicsAsync(classId, groupId, query, ct)));

    [HttpGet("classes/{classId:int}/lecturer-groups/{groupId:int}/topics/{topicId:int}")]
    public async Task<ActionResult<ApiResponse<StudentTopicDto>>> GetTopic(
        int classId, int groupId, int topicId, CancellationToken ct) =>
        Ok(ApiResponse<StudentTopicDto>.Ok(await classes.GetTopicAsync(classId, groupId, topicId, ct)));

    [HttpPost("classes/{classId:int}/lecturer-groups/{groupId:int}/topics/{topicId:int}/register")]
    public async Task<ActionResult<ApiResponse<StudentTopicRequestDto>>> SubmitRegistration(
        int classId, int groupId, int topicId, SubmitTopicRegistrationRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, ApiResponse<StudentTopicRequestDto>.Ok(
            await classes.SubmitRegistrationAsync(classId, groupId, topicId, request, ct),
            "Đã gửi yêu cầu đăng ký chủ đề."));

    [HttpPost("classes/{classId:int}/lecturer-groups/{groupId:int}/ai/topic-suggestions")]
    public async Task<ActionResult<ApiResponse<TopicSuggestionResponse>>> GenerateTopicSuggestions(
        int classId, int groupId, TopicSuggestionRequest request, CancellationToken ct) =>
        Ok(ApiResponse<TopicSuggestionResponse>.Ok(
            await aiSuggestions.GenerateAsync(classId, groupId, request, ct)));

    [HttpPost("classes/{classId:int}/lecturer-groups/{groupId:int}/proposals")]
    public async Task<ActionResult<ApiResponse<StudentTopicRequestDto>>> SubmitProposal(
        int classId, int groupId, SubmitTopicProposalRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, ApiResponse<StudentTopicRequestDto>.Ok(
            await classes.SubmitProposalAsync(classId, groupId, request, ct),
            "Đã gửi đề xuất chủ đề."));

    [HttpPost("classes/{classId:int}/lecturer-groups/{groupId:int}/reports")]
    [RequestSizeLimit(50 * 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<ReportDto>>> UploadReport(
        int classId, int groupId, IFormFile file, CancellationToken ct)
    {
        if (file is null) throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Vui lòng chọn tệp báo cáo.");
        var result = await reports.UploadAsync(classId, groupId, file.OpenReadStream(), file.FileName,
            file.ContentType, file.Length, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<ReportDto>.Ok(result, "Đã nộp báo cáo."));
    }

    [HttpGet("classes/{classId:int}/lecturer-groups/{groupId:int}/reports")]
    public async Task<ActionResult<ApiResponse<ReportDto>>> GetReport(int classId, int groupId, CancellationToken ct) =>
        Ok(ApiResponse<ReportDto>.Ok(await reports.GetAsync(classId, groupId, ct)));

    [HttpGet("classes/{classId:int}/lecturer-groups/{groupId:int}/reports/versions")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ReportVersionDto>>>> ListReportVersions(int classId, int groupId, CancellationToken ct) =>
        Ok(ApiResponse<IReadOnlyList<ReportVersionDto>>.Ok(await reports.ListVersionsAsync(classId, groupId, ct)));

    [HttpGet("classes/{classId:int}/lecturer-groups/{groupId:int}/reports/versions/{versionId:int}/download")]
    public async Task<IActionResult> DownloadReport(int classId, int groupId, int versionId, CancellationToken ct)
    {
        var file = await reports.OpenFileAsync(classId, groupId, versionId, false, ct);
        return File(file.Content, file.ContentType, file.DownloadName, enableRangeProcessing: true);
    }

    [HttpGet("classes/{classId:int}/lecturer-groups/{groupId:int}/reports/versions/{versionId:int}/preview")]
    public async Task<IActionResult> PreviewReport(int classId, int groupId, int versionId, CancellationToken ct)
    {
        var file = await reports.OpenFileAsync(classId, groupId, versionId, true, ct);
        Response.Headers.ContentDisposition = $"inline; filename*=UTF-8''{Uri.EscapeDataString(file.DownloadName)}";
        return File(file.Content, file.ContentType);
    }

    [HttpGet("classes/{classId:int}/lecturer-groups/{groupId:int}/reports/reviews")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ReportReviewDto>>>> ListReportReviews(int classId, int groupId, CancellationToken ct) =>
        Ok(ApiResponse<IReadOnlyList<ReportReviewDto>>.Ok(await reports.ListReviewsAsync(classId, groupId, ct)));
}
