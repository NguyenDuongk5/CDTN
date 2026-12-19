using CDTN.BLL.Common;
using CDTN.DAL.Enums;

namespace CDTN.BLL.AI;

public sealed class TopicSuggestionRequest
{
    public string? Field { get; set; }
    public string? Technologies { get; set; }
    public TopicDifficulty? Difficulty { get; set; }
    public string? InitialIdea { get; set; }
    public string? ProblemStatement { get; set; }
    public string? AdditionalRequirements { get; set; }
}

public sealed record TopicSuggestion(
    string Title,
    string Description,
    string Objective,
    IReadOnlyList<string> ExpectedFunctions,
    IReadOnlyList<string> Technologies,
    string Scope,
    TopicDifficulty Difficulty);

public sealed record TopicSuggestionResponse(
    IReadOnlyList<TopicSuggestion> Suggestions,
    DateTime GeneratedAt,
    string CorrelationId);

public sealed record TopicSuggestionCriteria(
    string? Field,
    string? Technologies,
    TopicDifficulty? Difficulty,
    string? InitialIdea,
    string? ProblemStatement,
    string? AdditionalRequirements,
    int SuggestionCount = 3);

public sealed record AiProviderResult(
    IReadOnlyList<TopicSuggestion> Suggestions,
    int? InputTokens = null,
    int? OutputTokens = null,
    decimal? EstimatedCostUsd = null);

public sealed class AiOptions
{
    public const string Section = "Ai";

    public bool Enabled { get; set; }
    public string Provider { get; set; } = "OPENAI";
    public string? Model { get; set; }
    public string BaseUrl { get; set; } = "https://api.openai.com/v1/";
    public string? ApiKey { get; set; }
    public int TimeoutSeconds { get; set; } = 20;
    public int MaxAttempts { get; set; } = 2;
    public int DefaultSuggestions { get; set; } = 3;
    public int MaxSuggestions { get; set; } = 5;
    public int MaxOutputTokens { get; set; } = 2000;
    public decimal? DailyBudgetUsd { get; set; }
    public decimal? MonthlyBudgetUsd { get; set; }
    /// <summary>Chi phí dự trữ cho một request khi provider chưa trả usage; phải được cấu hình cùng budget.</summary>
    public decimal? EstimatedRequestCostUsd { get; set; }
    public bool HardStop { get; set; } = true;
    public bool RequireSharedQuotaStore { get; set; } = true;
    public bool AllowInMemoryQuotaStore { get; set; }
    public int RequestsPerWindow { get; set; } = 5;
    public int WindowMinutes { get; set; } = 10;
    public int BurstSeconds { get; set; } = 10;
    public int ConcurrentLimit { get; set; } = 1;
}

public interface IAiSuggestionProvider
{
    Task<AiProviderResult> GenerateAsync(
        TopicSuggestionCriteria criteria,
        CancellationToken cancellationToken = default);
}

public interface ITopicSuggestionService
{
    Task<TopicSuggestionResponse> GenerateAsync(
        int classId,
        int lecturerGroupId,
        TopicSuggestionRequest request,
        CancellationToken cancellationToken = default);
}

public sealed class AiProviderException(
    string code,
    string message,
    bool transient = false,
    int statusCode = 503) : Exception(message)
{
    public string Code { get; } = code;
    public bool Transient { get; } = transient;
    public int StatusCode { get; } = statusCode;
}

public sealed class DisabledAiSuggestionProvider : IAiSuggestionProvider
{
    public Task<AiProviderResult> GenerateAsync(TopicSuggestionCriteria criteria, CancellationToken cancellationToken = default) =>
        throw new AiProviderException(ErrorCodes.AiProviderUnavailable,
            "Tính năng gợi ý AI chưa được bật hoặc chưa có cấu hình hợp lệ.");
}

public sealed class MockAiSuggestionProvider : IAiSuggestionProvider
{
    public Task<AiProviderResult> GenerateAsync(TopicSuggestionCriteria criteria, CancellationToken cancellationToken = default)
    {
        var field = string.IsNullOrWhiteSpace(criteria.Field) ? "công nghệ thông tin" : criteria.Field;
        IReadOnlyList<TopicSuggestion> suggestions =
        [
            new TopicSuggestion(
                $"Nền tảng hỗ trợ {field}",
                "Giải pháp mẫu dùng để kiểm thử luồng gợi ý chủ đề.",
                "Xây dựng một nguyên mẫu có thể đo lường và trình diễn.",
                ["Quản lý dữ liệu", "Tra cứu và báo cáo"],
                ["ASP.NET Core", "Vue.js"],
                "Một nguyên mẫu trong phạm vi đồ án tốt nghiệp.",
                criteria.Difficulty ?? TopicDifficulty.Medium)
        ];
        return Task.FromResult(new AiProviderResult(suggestions));
    }
}

/// <summary>Deterministic provider used by API tests; never calls an external service.</summary>
public sealed class MockTopicSuggestionProvider : IAiSuggestionProvider
{
    public Task<AiProviderResult> GenerateAsync(TopicSuggestionCriteria criteria, CancellationToken cancellationToken = default)
    {
        var field = string.IsNullOrWhiteSpace(criteria.Field) ? "công nghệ thông tin" : criteria.Field.Trim();
        var count = Math.Clamp(criteria.SuggestionCount, 1, 5);
        var suggestions = Enumerable.Range(1, count).Select(i => new TopicSuggestion(
            $"Nền tảng hỗ trợ {field} {i}",
            "Giải pháp mẫu dùng để kiểm thử luồng gợi ý đề tài.",
            "Xây dựng một nguyên mẫu có thể đo lường và trình diễn.",
            ["Quản lý dữ liệu", "Tra cứu và báo cáo"],
            ["ASP.NET Core", "Vue.js"],
            "Một nguyên mẫu trong phạm vi đồ án tốt nghiệp.",
            criteria.Difficulty ?? TopicDifficulty.Medium)).ToArray();
        return Task.FromResult(new AiProviderResult(suggestions));
    }
}

public interface IAiQuotaGate
{
    Task<IDisposable> AcquireAsync(int userId, AiOptions options, CancellationToken cancellationToken);
}

public interface IAiBudgetGate
{
    Task<IAiBudgetLease> ReserveAsync(AiOptions options, CancellationToken cancellationToken);
}

public interface IAiBudgetLease : IDisposable
{
    Task CommitAsync(decimal? actualCostUsd, CancellationToken cancellationToken);
}

/// <summary>Fallback cho test/dev. Production multi-instance phải thay bằng store dùng chung.</summary>
public sealed class InMemoryAiBudgetGate : IAiBudgetGate
{
    private readonly object sync = new();
    private decimal dailyReserved;
    private decimal monthlyReserved;
    private DateOnly day = DateOnly.FromDateTime(DateTime.UtcNow);
    private (int Year, int Month) month = (DateTime.UtcNow.Year, DateTime.UtcNow.Month);

    public Task<IAiBudgetLease> ReserveAsync(AiOptions options, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (options.HardStop && options.RequireSharedQuotaStore && !options.AllowInMemoryQuotaStore
            && (options.DailyBudgetUsd.HasValue || options.MonthlyBudgetUsd.HasValue))
            throw new AppException(503, ErrorCodes.AiQuotaStoreUnavailable,
                "AI budget store dùng chung chưa được cấu hình cho môi trường nhiều instance.");

        var estimate = options.EstimatedRequestCostUsd;
        if (options.HardStop && (options.DailyBudgetUsd.HasValue || options.MonthlyBudgetUsd.HasValue)
            && (!estimate.HasValue || estimate.Value < 0))
            throw new AppException(503, ErrorCodes.AiProviderUnavailable,
                "AI budget yêu cầu EstimatedRequestCostUsd hợp lệ.");

        var reserved = estimate.GetValueOrDefault();
        lock (sync)
        {
            ResetPeriods();
            if (options.HardStop && ((options.DailyBudgetUsd is { } daily && dailyReserved + reserved > daily)
                || (options.MonthlyBudgetUsd is { } monthly && monthlyReserved + reserved > monthly)))
                throw AppException.Conflict(ErrorCodes.AiBudgetExceeded,
                    "Ngân sách AI ngày hoặc tháng đã đạt giới hạn.");
            dailyReserved += reserved;
            monthlyReserved += reserved;
        }
        return Task.FromResult<IAiBudgetLease>(new Lease(this, options, reserved));
    }

    private void ResetPeriods()
    {
        var now = DateTime.UtcNow;
        var currentDay = DateOnly.FromDateTime(now);
        var currentMonth = (now.Year, now.Month);
        if (day != currentDay) { day = currentDay; dailyReserved = 0; }
        if (month != currentMonth) { month = currentMonth; monthlyReserved = 0; }
    }

    private void Release(decimal reserved, decimal? actual, AiOptions options)
    {
        lock (sync)
        {
            ResetPeriods();
            var actualAmount = actual ?? reserved;
            var delta = actualAmount - reserved;
            dailyReserved += delta;
            monthlyReserved += delta;
            if (options.HardStop && ((options.DailyBudgetUsd is { } daily && dailyReserved > daily)
                || (options.MonthlyBudgetUsd is { } monthly && monthlyReserved > monthly)))
                throw AppException.Conflict(ErrorCodes.AiBudgetExceeded,
                    "Ngân sách AI ngày hoặc tháng đã đạt giới hạn.");
        }
    }

    private sealed class Lease(InMemoryAiBudgetGate owner, AiOptions options, decimal reserved) : IAiBudgetLease
    {
        private int completed;
        public Task CommitAsync(decimal? actualCostUsd, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Interlocked.Exchange(ref completed, 1) == 0)
                owner.Release(reserved, actualCostUsd, options);
            return Task.CompletedTask;
        }
        public void Dispose()
        {
            if (Interlocked.Exchange(ref completed, 1) == 0)
                owner.Release(reserved, null, options);
        }
    }
}

/// <summary>Development/test fallback only. Production multi-instance requires a shared implementation.</summary>
public sealed class InMemoryAiQuotaGate : IAiQuotaGate
{
    private sealed class UserState
    {
        public readonly object Sync = new();
        public readonly SemaphoreSlim Concurrent = new(1, 1);
        public readonly Queue<DateTimeOffset> Requests = new();
    }

    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, UserState> states = new();

    public async Task<IDisposable> AcquireAsync(int userId, AiOptions options, CancellationToken cancellationToken)
    {
        if (options.RequireSharedQuotaStore && !options.AllowInMemoryQuotaStore)
            throw new AppException(503, ErrorCodes.AiQuotaStoreUnavailable,
                "AI đang tạm thời không khả dụng vì chưa cấu hình quota store dùng chung.");

        var state = states.GetOrAdd(userId, _ => new UserState());
        if (!await state.Concurrent.WaitAsync(0, cancellationToken))
            throw AppException.Conflict(ErrorCodes.TooManyRequests,
                "Bạn đang có một yêu cầu AI khác. Vui lòng chờ yêu cầu đó hoàn tất.");

        try
        {
            var now = DateTimeOffset.UtcNow;
            lock (state.Sync)
            {
                var window = TimeSpan.FromMinutes(Math.Max(1, options.WindowMinutes));
                while (state.Requests.Count > 0 && now - state.Requests.Peek() >= window)
                    state.Requests.Dequeue();

                if (state.Requests.Count >= Math.Max(1, options.RequestsPerWindow))
                    throw AppException.Conflict(ErrorCodes.TooManyRequests,
                        "Bạn đã dùng hết số lượt gợi ý AI trong khoảng thời gian hiện tại.");

                if (state.Requests.Count > 0 && now - state.Requests.Last() < TimeSpan.FromSeconds(Math.Max(1, options.BurstSeconds)))
                    throw AppException.Conflict(ErrorCodes.TooManyRequests,
                        "Vui lòng chờ trước khi tạo lại gợi ý AI.");

                state.Requests.Enqueue(now);
            }

            return new Lease(state.Concurrent);
        }
        catch
        {
            state.Concurrent.Release();
            throw;
        }
    }

    private sealed class Lease(SemaphoreSlim semaphore) : IDisposable
    {
        private int released;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref released, 1) == 0)
                semaphore.Release();
        }
    }
}
