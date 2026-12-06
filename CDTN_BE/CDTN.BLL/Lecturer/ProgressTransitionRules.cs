using CDTN.DAL.Enums;

namespace CDTN.BLL.Teaching;

public static class ProgressTransitionRules
{
    public static bool CanAddNote(ProgressStatus status) =>
        status is ProgressStatus.InProgress or ProgressStatus.Suspended;

    public static IReadOnlyList<ProgressStatus> AllowedTransitions(ProgressStatus status) => status switch
    {
        ProgressStatus.InProgress => [ProgressStatus.Suspended, ProgressStatus.Completed],
        ProgressStatus.Suspended => [ProgressStatus.InProgress],
        _ => []
    };

    public static bool CanTransition(ProgressStatus current, ProgressStatus target) =>
        AllowedTransitions(current).Contains(target);
}
