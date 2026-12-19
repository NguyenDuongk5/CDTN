using System.Diagnostics;
using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CDTN.BLL.AI;

public sealed class TopicSuggestionService(
    AppDbContext db,
    ICurrentUser currentUser,
    IClassViewAccess classView,
    IAiSuggestionProvider provider,
    IAiQuotaGate quota,
    IAiBudgetGate budget,
    IOptions<AiOptions> options,
    ILogger<TopicSuggestionService> logger) : ITopicSuggestionService
{
    private readonly AiOptions settings = options.Value;

    public async Task<TopicSuggestionResponse> GenerateAsync(
        int classId,
        int lecturerGroupId,
        TopicSuggestionRequest request,
        CancellationToken cancellationToken = default)
    {
        await EnsureEligibleAsync(classId, lecturerGroupId, cancellationToken);
        var criteria = NormalizeAndValidate(request);

        if (!settings.Enabled)
            throw new AppException(503, ErrorCodes.AiProviderUnavailable,
                "Tính năng gợi ý AI chưa được bật.");
        if (!string.Equals(settings.Provider, "OPENAI", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(settings.Provider, "GEMINI", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(settings.Provider, "MOCK", StringComparison.OrdinalIgnoreCase))
            throw new AppException(503, ErrorCodes.AiProviderUnavailable,
                "Nhà cung cấp AI hiện chưa được hỗ trợ.");
        if (settings.MaxSuggestions is < 1 or > 5)
            throw new AppException(503, ErrorCodes.AiProviderUnavailable,
                "Cấu hình số lượng gợi ý AI không hợp lệ.");
        if (settings.DefaultSuggestions is < 1 || settings.DefaultSuggestions > settings.MaxSuggestions)
            throw new AppException(503, ErrorCodes.AiProviderUnavailable,
                "Cấu hình số lượng gợi ý mặc định AI không hợp lệ.");
        criteria = criteria with { SuggestionCount = settings.DefaultSuggestions };

        using var lease = await quota.AcquireAsync(currentUser.UserId, settings, cancellationToken);
        using var budgetLease = await budget.ReserveAsync(settings, cancellationToken);
        var correlationId = Activity.Current?.Id ?? Guid.NewGuid().ToString("N");
        var startedAt = Stopwatch.GetTimestamp();
        var attempts = Math.Clamp(settings.MaxAttempts, 1, 2);
        AiProviderResult? result = null;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(settings.TimeoutSeconds, 1, 20)));

        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                result = await provider.GenerateAsync(criteria, timeout.Token);
                break;
            }
            catch (AiProviderException ex) when (ex.Transient && attempt < attempts)
            {
                logger.LogWarning("AI provider transient failure. CorrelationId={CorrelationId} Attempt={Attempt} Code={Code}",
                    correlationId, attempt, ex.Code);
                await Task.Delay(TimeSpan.FromMilliseconds(100 * attempt), cancellationToken);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new AppException(504, ErrorCodes.AiTimeout,
                    "Nhà cung cấp AI không phản hồi trong thời gian cho phép.");
            }
            catch (AiProviderException ex)
            {
                logger.LogWarning("AI provider failure. CorrelationId={CorrelationId} Code={Code} Status={StatusCode}",
                    correlationId, ex.Code, ex.StatusCode);
                throw new AppException(ex.StatusCode, ex.Code, ex.Message);
            }
        }

        if (result is null)
            throw new AppException(503, ErrorCodes.AiProviderUnavailable,
                "Nhà cung cấp AI không trả về kết quả.");

        var suggestions = ValidateAndNormalizeResult(result.Suggestions, settings.MaxSuggestions);
        await budgetLease.CommitAsync(result.EstimatedCostUsd, cancellationToken);
        logger.LogInformation("AI suggestions generated. CorrelationId={CorrelationId} Provider={Provider} Model={Model} Count={Count} InputTokens={InputTokens} OutputTokens={OutputTokens} LatencyMs={LatencyMs}",
            correlationId, settings.Provider, settings.Model, suggestions.Count, result.InputTokens, result.OutputTokens,
            Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
        return new TopicSuggestionResponse(suggestions, DateTime.UtcNow, correlationId);
    }

    private async Task EnsureEligibleAsync(int classId, int lecturerGroupId, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated)
            throw AppException.Unauthorized(ErrorCodes.Unauthenticated, "Vui lòng đăng nhập.");
        if (currentUser.Role != UserRole.Student)
            throw AppException.Forbidden(ErrorCodes.Forbidden, "Chỉ sinh viên mới được dùng gợi ý chủ đề.");

        var active = await db.Users.AsNoTracking().AnyAsync(u => u.Id == currentUser.UserId
            && u.Role == UserRole.Student && u.IsActive && u.Student != null, ct);
        if (!active)
            throw AppException.Forbidden(ErrorCodes.AccountLocked,
                "Tài khoản sinh viên không tồn tại hoặc đã bị khóa.");

        await classView.RequireVisibleAsync(classId, ct);
        var cls = await db.TopicClasses.AsNoTracking().SingleOrDefaultAsync(c => c.Id == classId, ct)
            ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy lớp chuyên đề.");
        var relation = await db.ClassStudents.AsNoTracking().AnyAsync(s => s.ClassId == classId
            && s.StudentId == currentUser.UserId && s.RemovedAt == null, ct);
        if (!relation)
            throw AppException.NotFound(ErrorCodes.NotFound,
                "Không tìm thấy lớp chuyên đề hoặc bạn không còn quyền truy cập.");

        if (!ClassStatusRules.CanSubmitRequest(cls.Status))
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Lớp chuyên đề hiện không mở đăng ký hoặc đề xuất.");
        if (!cls.AllowProposal)
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Lớp chuyên đề hiện không nhận đề xuất chủ đề mới.");
        if (cls.RegistrationStart is null || cls.RegistrationEnd is null
            || DateTime.UtcNow < AsUtc(cls.RegistrationStart.Value)
            || DateTime.UtcNow >= AsUtc(cls.RegistrationEnd.Value))
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Hiện không nằm trong thời gian đăng ký của lớp chuyên đề.");

        var group = await db.LecturerGroups.AsNoTracking().SingleOrDefaultAsync(g => g.Id == lecturerGroupId, ct);
        if (group is null || group.ClassId != classId || !group.IsActive)
            throw AppException.NotFound(ErrorCodes.NotFound,
                "Không tìm thấy nhóm giảng viên đang hoạt động trong lớp được yêu cầu.");
        if (await db.StudentGroupMembers.AnyAsync(m => m.ClassId == classId
                && m.StudentId == currentUser.UserId && m.LeftAt == null
                && m.Group.Status == StudentGroupStatus.Active, ct))
            throw AppException.Conflict(ErrorCodes.InvalidState,
                "Bạn đã thuộc một nhóm sinh viên đang hoạt động trong lớp này.");
    }

    private static TopicSuggestionCriteria NormalizeAndValidate(TopicSuggestionRequest request)
    {
        var field = Clean(request.Field);
        var technologies = Clean(request.Technologies);
        var initialIdea = Clean(request.InitialIdea);
        var problem = Clean(request.ProblemStatement);
        var additional = Clean(request.AdditionalRequirements);
        var errors = new Dictionary<string, string[]>();
        CheckLength(field, "field", 150, errors);
        CheckLength(technologies, "technologies", 500, errors);
        CheckLength(initialIdea, "initialIdea", 4000, errors);
        CheckLength(problem, "problemStatement", 4000, errors);
        CheckLength(additional, "additionalRequirements", 2000, errors);
        if (request.Difficulty is { } difficulty && !Enum.IsDefined(difficulty))
            errors["difficulty"] = ["Mức độ khó không hợp lệ."];
        if (field is null && technologies is null && initialIdea is null && problem is null && additional is null)
            errors["request"] = ["Cần nhập ít nhất một tiêu chí để tạo gợi ý."];
        if (errors.Count > 0)
            throw AppException.BadRequest(ErrorCodes.ValidationFailed,
                "Dữ liệu gợi ý AI không hợp lệ.", errors);
        return new TopicSuggestionCriteria(field, technologies, request.Difficulty, initialIdea, problem, additional);
    }

    private static IReadOnlyList<TopicSuggestion> ValidateAndNormalizeResult(
        IReadOnlyList<TopicSuggestion>? raw, int maxSuggestions)
    {
        if (raw is null || raw.Count is < 1 or > 5 || raw.Count > maxSuggestions)
            throw new AppException(502, ErrorCodes.AiInvalidResponse,
                "AI trả về số lượng gợi ý không hợp lệ.");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<TopicSuggestion>(raw.Count);
        foreach (var item in raw)
        {
            var title = item.Title?.Trim();
            var description = item.Description?.Trim();
            var objective = item.Objective?.Trim();
            var scope = item.Scope?.Trim();
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(description)
                || string.IsNullOrWhiteSpace(objective) || string.IsNullOrWhiteSpace(scope)
                || !seen.Add(title))
                throw new AppException(502, ErrorCodes.AiInvalidResponse,
                    "AI trả về gợi ý thiếu trường hoặc bị trùng.");
            if (title.Length > 300 || description.Length > 8000 || objective.Length > 8000 || scope.Length > 2000
                || item.ExpectedFunctions is null || item.ExpectedFunctions.Count == 0
                || item.Technologies is null || item.Technologies.Count == 0
                || item.ExpectedFunctions.Any(x => string.IsNullOrWhiteSpace(x) || x.Trim().Length > 500)
                || item.Technologies.Any(x => string.IsNullOrWhiteSpace(x) || x.Trim().Length > 150)
                || !Enum.IsDefined(item.Difficulty))
                throw new AppException(502, ErrorCodes.AiInvalidResponse,
                    "AI trả về gợi ý không đáp ứng giới hạn nghiệp vụ.");
            result.Add(item with
            {
                Title = title,
                Description = description,
                Objective = objective,
                Scope = scope,
                ExpectedFunctions = item.ExpectedFunctions.Select(x => x.Trim()).ToArray(),
                Technologies = item.Technologies.Select(x => x.Trim()).ToArray()
            });
        }
        return result;
    }

    private static void CheckLength(string? value, string field, int max, IDictionary<string, string[]> errors)
    {
        if (value is not null && value.Length > max)
            errors[field] = [$"Trường {field} không được vượt quá {max} ký tự."];
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static DateTime AsUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
