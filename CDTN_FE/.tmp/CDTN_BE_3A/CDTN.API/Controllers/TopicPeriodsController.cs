using CDTN.BLL.Common;
using CDTN.BLL.TopicPeriods;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CDTN.API.Controllers;

[ApiController]
[Route("api/topic-periods")]
[Authorize(Roles = "ADMIN,LECTURER,STUDENT")]
[Produces("application/json")]
public sealed class TopicPeriodsController(ITopicPeriodService periods) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<TopicPeriodDto>>>> List(
        [FromQuery] TopicPeriodListQuery query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResult<TopicPeriodDto>>.Ok(await periods.ListAsync(query, ct)));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiResponse<TopicPeriodDto>>> Get(int id, CancellationToken ct) =>
        Ok(ApiResponse<TopicPeriodDto>.Ok(await periods.GetAsync(id, ct)));

    [HttpPost]
    [Authorize(Roles = "LECTURER")]
    public async Task<ActionResult<ApiResponse<TopicPeriodDto>>> Create(CreateTopicPeriodRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created,
            ApiResponse<TopicPeriodDto>.Ok(await periods.CreateAsync(request, ct), "Đã tạo đợt đăng ký đề tài."));

    [HttpPost("{id:int}/join")]
    [Authorize(Roles = "LECTURER,STUDENT")]
    public async Task<ActionResult<ApiResponse<PeriodMembershipResult>>> Join(int id, CancellationToken ct) =>
        Ok(ApiResponse<PeriodMembershipResult>.Ok(await periods.JoinAsync(id, ct), "Đã tham gia đợt đăng ký đề tài."));

    [HttpPost("{id:int}/leave")]
    [Authorize(Roles = "LECTURER,STUDENT")]
    public async Task<ActionResult<ApiResponse<PeriodMembershipResult>>> Leave(int id, CancellationToken ct) =>
        Ok(ApiResponse<PeriodMembershipResult>.Ok(await periods.LeaveAsync(id, ct), "Đã rời đợt đăng ký đề tài."));

    [HttpGet("{id:int}/members")]
    public async Task<ActionResult<ApiResponse<PagedResult<PeriodMemberDto>>>> ListMembers(
        int id, [FromQuery] PeriodMemberListQuery query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResult<PeriodMemberDto>>.Ok(await periods.ListMembersAsync(id, query, ct)));

    [HttpPut("{id:int}")]
    [Authorize(Roles = "LECTURER")]
    public async Task<ActionResult<ApiResponse<TopicPeriodMutationResult>>> Update(
        int id, UpdateTopicPeriodRequest request, CancellationToken ct) =>
        Ok(ApiResponse<TopicPeriodMutationResult>.Ok(await periods.UpdateAsync(id, request, ct), "Đã cập nhật đợt đăng ký."));

    [HttpPost("{id:int}/lock")]
    [Authorize(Roles = "LECTURER")]
    public async Task<ActionResult<ApiResponse<TopicPeriodMutationResult>>> Lock(int id, CancellationToken ct) =>
        Ok(ApiResponse<TopicPeriodMutationResult>.Ok(await periods.LockAsync(id, ct), "Đã khóa đợt đăng ký."));

    [HttpPost("{id:int}/open")]
    [Authorize(Roles = "LECTURER")]
    public async Task<ActionResult<ApiResponse<TopicPeriodMutationResult>>> Open(int id, CancellationToken ct) =>
        Ok(ApiResponse<TopicPeriodMutationResult>.Ok(await periods.OpenAsync(id, ct), "Đã mở đợt đăng ký."));

    [HttpPost("{id:int}/close")]
    [Authorize(Roles = "LECTURER")]
    public async Task<ActionResult<ApiResponse<TopicPeriodMutationResult>>> Close(int id, CancellationToken ct) =>
        Ok(ApiResponse<TopicPeriodMutationResult>.Ok(await periods.CloseAsync(id, ct), "Đã đóng đợt đăng ký."));

    [HttpPatch("{id:int}/allow-proposal")]
    [Authorize(Roles = "LECTURER")]
    public async Task<ActionResult<ApiResponse<TopicPeriodMutationResult>>> SetAllowProposal(
        int id, SetAllowProposalRequest request, CancellationToken ct) =>
        Ok(ApiResponse<TopicPeriodMutationResult>.Ok(
            await periods.SetAllowProposalAsync(id, request.AllowProposal, ct), "Đã cập nhật quyền đề xuất đề tài."));

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "LECTURER")]
    public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct)
    {
        await periods.DeleteAsync(id, ct);
        return Ok(ApiResponse.Ok("Đã xóa đợt đăng ký."));
    }
}
