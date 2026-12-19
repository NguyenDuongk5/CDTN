using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.BLL.Teaching;

/// <summary>
/// Một nguồn validation cho mọi đường tạo/cập nhật Topic, kể cả duyệt đề xuất.
/// Database cho phép NULL để giữ legacy; nghiệp vụ mới thì bắt buộc đầy đủ.
/// </summary>
internal static class TopicConfigurationRules
{
    internal sealed record Validated(
        string Code, string Title, string Description, string Objective,
        int SupervisorLecturerId, int MaxMember,
        DateTime? RegistrationStart, DateTime? RegistrationEnd,
        TopicRegistrationStatus RegistrationStatus);

    public static async Task<Validated> ValidateAsync(
        AppDbContext db, int lecturerGroupId, TopicUpsertRequest input,
        int? exceptTopicId = null, CancellationToken ct = default)
    {
        var errors = new Dictionary<string, string[]>();
        var code = Required(input.Code, "code", "Vui lòng nhập mã chủ đề.", errors)?.ToUpperInvariant() ?? "";
        var title = Required(input.Title, "title", "Vui lòng nhập tên chủ đề.", errors) ?? "";
        var description = Required(input.Description, "description", "Vui lòng nhập mô tả chủ đề.", errors) ?? "";
        var objective = Required(input.Objective, "objective", "Vui lòng nhập mục tiêu chủ đề.", errors) ?? "";

        if (code.Length > 50) errors["code"] = ["Mã chủ đề tối đa 50 ký tự."];
        if (title.Length > 300) errors["title"] = ["Tên chủ đề tối đa 300 ký tự."];
        if (description.Length > 8000) errors["description"] = ["Mô tả tối đa 8000 ký tự."];
        if (objective.Length > 8000) errors["objective"] = ["Mục tiêu tối đa 8000 ký tự."];
        if (input.SupervisorLecturerId is null or <= 0)
            errors["supervisorLecturerId"] = ["Vui lòng chọn giảng viên hướng dẫn."];
        if (input.MaxMember is null or <= 0)
            errors["maxMember"] = ["Vui lòng nhập số thành viên tối đa."];
        if (input.RegistrationStatus is null || !Enum.IsDefined(input.RegistrationStatus.Value))
            errors["registrationStatus"] = ["Vui lòng chọn trạng thái đăng ký hợp lệ."];

        if (errors.Count != 0) throw Validation(errors);

        var scope = await db.LecturerGroups.AsNoTracking()
            .Where(g => g.Id == lecturerGroupId)
            .Select(g => new
            {
                g.IsActive,
                g.Class.MinGroupSize,
                g.Class.MaxGroupSize,
                g.Class.RegistrationStart,
                g.Class.RegistrationEnd
            })
            .SingleOrDefaultAsync(ct)
            ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy nhóm giảng viên.");

        if (!scope.IsActive)
            throw AppException.Conflict(ErrorCodes.InvalidState, "Nhóm giảng viên đang bị tắt nên không thể cấu hình chủ đề.");

        var supervisorId = input.SupervisorLecturerId!.Value;
        var validSupervisor = await db.LecturerGroupMembers.AsNoTracking().AnyAsync(m =>
            m.GroupId == lecturerGroupId && m.LecturerId == supervisorId &&
            m.Lecturer.User.IsActive && m.Lecturer.User.Role == UserRole.Lecturer, ct);
        if (!validSupervisor)
            errors["supervisorLecturerId"] = ["Giảng viên hướng dẫn phải là giảng viên đang hoạt động và thuộc nhóm giảng viên của chủ đề."];

        var maxMember = input.MaxMember!.Value;
        if (maxMember < scope.MinGroupSize || maxMember > scope.MaxGroupSize)
            errors["maxMember"] = [$"Số thành viên tối đa phải nằm trong khoảng {scope.MinGroupSize}–{scope.MaxGroupSize} của lớp."];

        if (exceptTopicId is { } topicId)
        {
            var currentMembers = await db.TopicAssignments.AsNoTracking()
                .Where(a => a.TopicId == topicId && a.UnassignedAt == null)
                .SelectMany(a => a.StudentGroup.Members.Where(m => m.LeftAt == null))
                .CountAsync(ct);
            if (maxMember < currentMembers)
                errors["maxMember"] = [$"Số thành viên tối đa không được thấp hơn {currentMembers} thành viên hiện tại."];
        }

        var registrationStart = AsUtc(input.RegistrationStart);
        var registrationEnd = AsUtc(input.RegistrationEnd);
        if (registrationStart is not null && registrationEnd is not null && registrationStart >= registrationEnd)
            errors["registrationEnd"] = ["Thời điểm kết thúc đăng ký chủ đề phải sau thời điểm bắt đầu."];

        var effectiveStart = Later(AsUtc(scope.RegistrationStart), registrationStart);
        var effectiveEnd = Earlier(AsUtc(scope.RegistrationEnd), registrationEnd);
        if (effectiveStart is not null && effectiveEnd is not null && effectiveStart >= effectiveEnd)
            errors["registrationEnd"] = ["Thời gian đăng ký chủ đề không giao với thời gian đăng ký của lớp."];

        if (await db.Topics.AsNoTracking().AnyAsync(t => t.Code == code && t.Id != exceptTopicId, ct))
            errors["code"] = ["Mã chủ đề đã tồn tại trong hệ thống."];

        if (errors.Count != 0) throw Validation(errors);
        return new Validated(code, title, description, objective, supervisorId, maxMember,
            registrationStart, registrationEnd, input.RegistrationStatus!.Value);
    }

    public static bool RequiresCompletion(Topic topic) =>
        string.IsNullOrWhiteSpace(topic.Code)
        || string.IsNullOrWhiteSpace(topic.Objective)
        || topic.SupervisorLecturerId is null
        || topic.MaxMember is null
        || topic.RegistrationStatus is null;

    public static TopicUpsertRequest From(Topic topic) => new()
    {
        Code = topic.Code,
        Title = topic.Title,
        Description = topic.Description,
        Objective = topic.Objective,
        Requirements = topic.Requirements,
        ExpectedOutput = topic.ExpectedOutput,
        Technologies = topic.Technologies,
        Field = topic.Field,
        Difficulty = topic.Difficulty,
        SupervisorLecturerId = topic.SupervisorLecturerId,
        MaxMember = topic.MaxMember,
        RegistrationStart = topic.RegistrationStart,
        RegistrationEnd = topic.RegistrationEnd,
        RegistrationStatus = topic.RegistrationStatus
    };

    private static string? Required(string? value, string field, string message, Dictionary<string, string[]> errors)
    {
        var result = value?.Trim();
        if (string.IsNullOrEmpty(result)) errors[field] = [message];
        return result;
    }

    private static DateTime? AsUtc(DateTime? value)
    {
        if (value is null) return null;
        return value.Value.Kind switch
        {
            DateTimeKind.Utc => value.Value,
            DateTimeKind.Local => value.Value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
        };
    }

    private static DateTime? Later(DateTime? a, DateTime? b) => a is null ? b : b is null ? a : a > b ? a : b;
    private static DateTime? Earlier(DateTime? a, DateTime? b) => a is null ? b : b is null ? a : a < b ? a : b;

    private static AppException Validation(Dictionary<string, string[]> errors) =>
        AppException.BadRequest(ErrorCodes.ValidationFailed, "Thông tin cấu hình chủ đề không hợp lệ.", errors);
}
