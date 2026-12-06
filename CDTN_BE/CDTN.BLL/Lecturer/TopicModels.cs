using System.ComponentModel.DataAnnotations;
using CDTN.BLL.Common;
using CDTN.DAL.Enums;

namespace CDTN.BLL.Teaching;

public sealed class TopicListQuery : PageQuery
{
    /// <summary>Lọc theo một nhóm giảng viên (chỉ nhóm mà người gọi được phép xem).</summary>
    public int? GroupId { get; set; }

    public TopicStatus? Status { get; set; }
    public TopicDifficulty? Difficulty { get; set; }
}

public sealed record TopicDto(
    int Id, int ClassId, int LecturerGroupId, string LecturerGroupName,
    string? Code, string Title, string Description, string? Objective,
    string? Requirements, string? ExpectedOutput,
    string? Technologies, string? Field, TopicDifficulty Difficulty, TopicSource Source, TopicStatus Status,
    int? SupervisorLecturerId, string? SupervisorLecturerName, int? MaxMember,
    DateTime? RegistrationStart, DateTime? RegistrationEnd, TopicRegistrationStatus? RegistrationStatus,
    string CreatedByName, DateTime CreatedAt, DateTime UpdatedAt,
    int PendingRequestCount, int? ActiveStudentGroupId, string? ActiveStudentGroupName)
{
    /// <summary>Người gọi có sửa/ẩn được chủ đề này không (theo vai trò trong nhóm và trạng thái lớp).</summary>
    public bool CanEdit { get; init; }

    /// <summary>True với dữ liệu legacy còn thiếu ít nhất một trường bắt buộc của hợp đồng chủ đề mới.</summary>
    public bool RequiresCompletion { get; init; }
}

public class TopicInput
{
    [MaxLength(50, ErrorMessage = "Mã chủ đề tối đa 50 ký tự.")]
    public string? Code { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên chủ đề.")]
    [MaxLength(300, ErrorMessage = "Tên chủ đề tối đa 300 ký tự.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mô tả chủ đề.")]
    [MaxLength(8000, ErrorMessage = "Mô tả tối đa 8000 ký tự.")]
    public string Description { get; set; } = string.Empty;

    [MaxLength(8000, ErrorMessage = "Mục tiêu tối đa 8000 ký tự.")]
    public string? Objective { get; set; }

    [MaxLength(8000, ErrorMessage = "Yêu cầu tối đa 8000 ký tự.")]
    public string? Requirements { get; set; }

    [MaxLength(8000, ErrorMessage = "Sản phẩm dự kiến tối đa 8000 ký tự.")]
    public string? ExpectedOutput { get; set; }

    [MaxLength(500, ErrorMessage = "Công nghệ tối đa 500 ký tự.")]
    public string? Technologies { get; set; }

    [MaxLength(150, ErrorMessage = "Lĩnh vực tối đa 150 ký tự.")]
    public string? Field { get; set; }

    public TopicDifficulty Difficulty { get; set; } = TopicDifficulty.Medium;

    public int? SupervisorLecturerId { get; set; }
    public int? MaxMember { get; set; }
    public DateTime? RegistrationStart { get; set; }
    public DateTime? RegistrationEnd { get; set; }
    public TopicRegistrationStatus? RegistrationStatus { get; set; }
}

public sealed class TopicUpsertRequest : TopicInput;

public sealed class SetTopicStatusRequest
{
    /// <summary>Chỉ nhận PUBLISHED hoặc HIDDEN. Chủ đề mới tạo ở trạng thái nháp (DRAFT).</summary>
    public TopicStatus Status { get; set; }
}

public sealed record HideTopicResult(TopicDto Topic, int RejectedRequests);
