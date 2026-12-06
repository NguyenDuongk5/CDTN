namespace CDTN.DAL.Enums;

// Enum được lưu trong DB dưới dạng chuỗi UPPER_SNAKE_CASE (vd: NotStarted -> "NOT_STARTED").
// Các generated column trong cấu hình EF tham chiếu trực tiếp các chuỗi này, nên KHÔNG đổi tên enum tùy tiện.

public enum UserRole { Admin, Lecturer, Student }

public enum TopicPeriodStatus { Open, Locked, Closed }

public enum PeriodMemberRole { Owner, Lecturer, Student }

public enum PeriodMemberStatus { Joined, Left }

public enum ClassStatus
{
    Draft = 0,
    Open = 1,
    Closed = 2,
    Locked = 3
}

public enum ApprovalPolicy { GroupLeader, AnyGroupMember, MainLecturerOnly }

public enum LecturerGroupRole { Leader, Support }

public enum TopicDifficulty { Easy, Medium, Hard }

public enum TopicSource { Lecturer, Proposal }

public enum TopicStatus { Draft, Published, Hidden }

/// <summary>Trạng thái tiếp nhận đăng ký, độc lập với trạng thái soạn thảo/hiển thị của chủ đề.</summary>
public enum TopicRegistrationStatus { Open, Locked }

public enum StudentGroupStatus { Active, Disbanded }

public enum MemberLeaveReason { Left, Removed, Disbanded }

public enum InvitationStatus { Pending, Accepted, Declined, Cancelled }

public enum RequestType { Register, Proposal }

public enum RequestStatus { Pending, Approved, Rejected, Cancelled }

public enum RequestClosedReason
{
    Reviewed,          // Giảng viên duyệt hoặc từ chối
    StudentCancelled,  // Sinh viên tự hủy
    TopicTaken,        // Tự từ chối vì chủ đề đã có nhóm được duyệt
    TopicHidden,       // Tự từ chối vì chủ đề bị ẩn
    ClassClosed,       // Tự hủy khi đóng lớp
    GroupDisbanded     // Tự hủy khi giải tán nhóm
}

// Giả định: các giai đoạn tiến độ, cần xác nhận lại với quy định của khoa.
public enum ProgressStatus { NotStarted, InProgress, Completed, Suspended }
