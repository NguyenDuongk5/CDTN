using CDTN.DAL.Enums;

namespace CDTN.BLL.Dashboard;

public sealed class DashboardQuery
{
    public int? ClassId { get; set; }
}

public sealed record DashboardClassOption(int Id, string Code, string Name, ClassStatus Status);
public sealed record ClassStatusStatistics(int Total, int Draft, int Open, int Locked, int Closed);
public sealed record AssignmentProgressStatistics(int Total, int NotStarted, int InProgress, int Suspended, int Completed);
public sealed record DashboardStatisticsDto(
    int? AppliedClassId,
    IReadOnlyList<DashboardClassOption> Classes,
    ClassStatusStatistics ClassCounts,
    int TopicCount,
    int PendingRequestCount,
    int ActiveStudentGroupCount,
    AssignmentProgressStatistics AssignmentCounts);
