using System.ComponentModel.DataAnnotations;
using CDTN.BLL.Common;
using CDTN.DAL.Enums;

namespace CDTN.BLL.TopicPeriods;

public sealed class CreateTopicPeriodRequest
{
    [Required(ErrorMessage = "Vui lòng nhập tên đợt đăng ký đề tài.")]
    [MaxLength(200, ErrorMessage = "Tên đợt tối đa 200 ký tự.")]
    public string Name { get; set; } = string.Empty;

    [MaxLength(2000, ErrorMessage = "Mô tả tối đa 2000 ký tự.")]
    public string? Description { get; set; }

    public bool IsPublic { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Số thành viên tối đa phải từ 1 trở lên.")]
    public int MaxMember { get; set; }

    public bool AllowProposal { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
}

public sealed class TopicPeriodListQuery : PageQuery;

public sealed class UpdateTopicPeriodRequest
{
    [Required(ErrorMessage = "Vui lòng nhập tên đợt đăng ký đề tài.")]
    [MaxLength(200, ErrorMessage = "Tên đợt tối đa 200 ký tự.")]
    public string Name { get; set; } = string.Empty;

    [MaxLength(2000, ErrorMessage = "Mô tả tối đa 2000 ký tự.")]
    public string? Description { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Số thành viên tối đa phải từ 1 trở lên.")]
    public int MaxMember { get; set; }

    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
}

public sealed class SetAllowProposalRequest
{
    public bool AllowProposal { get; set; }
}

public sealed class PeriodMemberListQuery : PageQuery
{
    public PeriodMemberStatus Status { get; set; } = PeriodMemberStatus.Joined;
}

public sealed record PeriodMemberDto(
    int UserId,
    string FullName,
    PeriodMemberRole MemberRole,
    int? FacultyId,
    string? FacultyCode,
    string? FacultyName,
    PeriodMemberStatus Status,
    DateTime JoinDate,
    DateTime? LeaveDate);

public sealed record PeriodMembershipResult(PeriodMemberDto Member, bool Changed);

public sealed record TopicPeriodMutationResult(TopicPeriodDto Period, bool Changed);

public sealed record TopicPeriodDto(
    int Id,
    string Name,
    string? Description,
    int OwnerId,
    string OwnerName,
    bool IsPublic,
    int? FacultyId,
    string? FacultyCode,
    string? FacultyName,
    int MaxMember,
    int JoinedMemberCount,
    int RemainingCapacity,
    TopicPeriodStatus Status,
    bool IsRegistrationOpen,
    bool AllowProposal,
    DateTime StartDate,
    DateTime EndDate,
    PeriodMemberStatus? MyMembershipStatus,
    bool IsOwner,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public static class TopicPeriodRules
{
    public static TopicPeriodStatus EffectiveStatus(TopicPeriodStatus storedStatus, DateTime endDate, DateTime utcNow) =>
        storedStatus == TopicPeriodStatus.Closed || utcNow >= endDate
            ? TopicPeriodStatus.Closed
            : storedStatus;

    public static bool IsRegistrationOpen(TopicPeriodStatus effectiveStatus, DateTime startDate, DateTime endDate, DateTime utcNow) =>
        effectiveStatus == TopicPeriodStatus.Open && utcNow >= startDate && utcNow < endDate;
}
