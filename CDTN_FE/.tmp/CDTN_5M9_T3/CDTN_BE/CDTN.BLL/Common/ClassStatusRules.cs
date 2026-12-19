using CDTN.DAL.Enums;

namespace CDTN.BLL.Common;

/// <summary>Single source of truth for operations affected by the class lifecycle.</summary>
public static class ClassStatusRules
{
    public static bool CanSubmitRequest(ClassStatus status) => status == ClassStatus.Open;
    public static bool CanApproveRequest(ClassStatus status) => status == ClassStatus.Open;
    public static bool CanResolvePending(ClassStatus status) =>
        status is ClassStatus.Open or ClassStatus.Locked or ClassStatus.Closed;
    public static bool CanAddGroupMember(ClassStatus status) => status == ClassStatus.Open;
    public static bool CanChangeGroupMembership(ClassStatus status) =>
        status is ClassStatus.Open or ClassStatus.Locked;
    public static bool CanStartAssignment(ClassStatus status) => status == ClassStatus.Open;
    public static bool CanReleaseReservation(ClassStatus status) =>
        status is ClassStatus.Open or ClassStatus.Locked;
    public static bool CanExtendReservation(ClassStatus status) => status == ClassStatus.Open;
    public static bool CanSendReservationReminder(ClassStatus status) => status == ClassStatus.Open;
    public static bool CanExpireReservation(ClassStatus status) =>
        status is ClassStatus.Open or ClassStatus.Locked or ClassStatus.Closed;
}
