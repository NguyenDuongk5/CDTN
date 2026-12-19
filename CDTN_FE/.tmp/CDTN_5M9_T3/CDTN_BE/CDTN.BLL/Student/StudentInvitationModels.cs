using CDTN.BLL.Common;
using CDTN.DAL.Enums;

namespace CDTN.BLL.Students;

public sealed class InvitationCandidateQuery : PageQuery;
public sealed class StudentInvitationListQuery : PageQuery
{
    public InvitationStatus? Status { get; set; }
}

public sealed record InvitationCandidateDto(int StudentId, string StudentCode, string FullName);

public sealed record StudentInvitationDto(
    int Id, int ClassId, string ClassName, int GroupId, string GroupName,
    int InvitedStudentId, string InvitedStudentCode, string InvitedStudentName,
    int InvitedById, string InvitedByName, InvitationStatus Status,
    int TopicId, string? TopicCode, string TopicTitle,
    DateTime CreatedAt, DateTime? RespondedAt,
    bool CanAccept, bool CanDecline, bool CanCancel);

public sealed class CreateStudentInvitationRequest
{
    public int StudentId { get; set; }
}
