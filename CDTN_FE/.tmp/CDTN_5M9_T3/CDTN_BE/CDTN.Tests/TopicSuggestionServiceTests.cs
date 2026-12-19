using CDTN.BLL.AI;
using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CDTN.Tests;

public sealed class TopicSuggestionServiceTests
{
    [Fact]
    public async Task BudgetStopsARequestBeforeProviderCall()
    {
        var gate = new InMemoryAiBudgetGate();
        var error = await Assert.ThrowsAsync<AppException>(() => gate.ReserveAsync(
            new AiOptions { DailyBudgetUsd = 0, EstimatedRequestCostUsd = 0.01m, AllowInMemoryQuotaStore = true, RequireSharedQuotaStore = false },
            CancellationToken.None));
        Assert.Equal(ErrorCodes.AiBudgetExceeded, error.Code);
    }

    [Fact]
    public async Task ValidStudentGetsSuggestionsWithoutCreatingBusinessRecords()
    {
        await using var db = TestHelpers.NewDb();
        var student = TestHelpers.AddUser(db, "ai_student", "pw", UserRole.Student);
        student.Student = new Student { UserId = student.Id, StudentCode = "AI001" };
        var @class = new TopicClass
        {
            Code = "AI", Name = "AI class", Semester = "S1", AcademicYear = "2026", CreatedById = student.Id, Status = ClassStatus.Open,
            RegistrationStart = DateTime.UtcNow.AddDays(-1), RegistrationEnd = DateTime.UtcNow.AddDays(1),
            AllowProposal = true, MinGroupSize = 1, MaxGroupSize = 4
        };
        db.TopicClasses.Add(@class);
        await db.SaveChangesAsync();
        db.ClassStudents.Add(new ClassStudent { ClassId = @class.Id, StudentId = student.Id, AddedById = student.Id, AddedAt = DateTime.UtcNow });
        db.LecturerGroups.Add(new LecturerGroup { ClassId = @class.Id, Name = "Group", IsActive = true, CreatedById = student.Id });
        await db.SaveChangesAsync();
        var group = await db.LecturerGroups.SingleAsync();

        var current = new TestCurrentUser(student.Id, UserRole.Student);
        var access = new ClassViewAccess(db, current);
        var provider = new MockTopicSuggestionProvider();
        var options = Options.Create(new AiOptions { Enabled = true, Provider = "MOCK", AllowInMemoryQuotaStore = true, RequireSharedQuotaStore = false });
        var service = new TopicSuggestionService(db, current, access, provider, new InMemoryAiQuotaGate(), new InMemoryAiBudgetGate(), options, NullLogger<TopicSuggestionService>.Instance);

        var result = await service.GenerateAsync(@class.Id, group.Id, new TopicSuggestionRequest { Field = "Education", InitialIdea = "A learning assistant" }, CancellationToken.None);

        Assert.Equal(3, result.Suggestions.Count);
        Assert.Empty(db.Topics);
        Assert.Empty(db.TopicRequests);
    }

    [Fact]
    public async Task EmptyCriteriaIsRejectedBeforeProviderCall()
    {
        await using var db = TestHelpers.NewDb();
        var student = TestHelpers.AddUser(db, "ai_student_empty", "pw", UserRole.Student);
        student.Student = new Student { UserId = student.Id, StudentCode = "AI002" };
        var @class = new TopicClass { Code = "AI2", Name = "AI class", Semester = "S1", AcademicYear = "2026", CreatedById = student.Id, Status = ClassStatus.Open, RegistrationStart = DateTime.UtcNow.AddDays(-1), RegistrationEnd = DateTime.UtcNow.AddDays(1), AllowProposal = true, MinGroupSize = 1, MaxGroupSize = 4 };
        db.TopicClasses.Add(@class); await db.SaveChangesAsync();
        db.ClassStudents.Add(new ClassStudent { ClassId = @class.Id, StudentId = student.Id, AddedById = student.Id, AddedAt = DateTime.UtcNow });
        var lg = new LecturerGroup { ClassId = @class.Id, Name = "Group", IsActive = true, CreatedById = student.Id };
        db.LecturerGroups.Add(lg); await db.SaveChangesAsync();
        var current = new TestCurrentUser(student.Id, UserRole.Student);
        var service = new TopicSuggestionService(db, current, new ClassViewAccess(db, current), new ThrowingProvider(), new InMemoryAiQuotaGate(), new InMemoryAiBudgetGate(), Options.Create(new AiOptions { Enabled = true, Provider = "MOCK", AllowInMemoryQuotaStore = true, RequireSharedQuotaStore = false }), NullLogger<TopicSuggestionService>.Instance);
        var error = await Assert.ThrowsAsync<AppException>(() => service.GenerateAsync(@class.Id, lg.Id, new TopicSuggestionRequest(), CancellationToken.None));
        Assert.Equal(ErrorCodes.ValidationFailed, error.Code);
    }

    [Fact]
    public async Task GroupFromAnotherClassIsNotFound()
    {
        await using var db = TestHelpers.NewDb();
        var student = TestHelpers.AddUser(db, "ai_student_scope", "pw", UserRole.Student);
        student.Student = new Student { UserId = student.Id, StudentCode = "AI003" };
        var c1 = new TopicClass { Code = "C1", Name = "C1", Semester = "S1", AcademicYear = "2026", CreatedById = student.Id, Status = ClassStatus.Open, RegistrationStart = DateTime.UtcNow.AddDays(-1), RegistrationEnd = DateTime.UtcNow.AddDays(1), AllowProposal = true, MinGroupSize = 1, MaxGroupSize = 4 };
        var c2 = new TopicClass { Code = "C2", Name = "C2", Semester = "S1", AcademicYear = "2026", CreatedById = student.Id, Status = ClassStatus.Open, RegistrationStart = DateTime.UtcNow.AddDays(-1), RegistrationEnd = DateTime.UtcNow.AddDays(1), AllowProposal = true, MinGroupSize = 1, MaxGroupSize = 4 };
        db.TopicClasses.AddRange(c1, c2); await db.SaveChangesAsync();
        db.ClassStudents.Add(new ClassStudent { ClassId = c1.Id, StudentId = student.Id, AddedById = student.Id, AddedAt = DateTime.UtcNow });
        var group = new LecturerGroup { ClassId = c2.Id, Name = "Other", IsActive = true, CreatedById = student.Id };
        db.LecturerGroups.Add(group); await db.SaveChangesAsync();
        var current = new TestCurrentUser(student.Id, UserRole.Student);
        var service = new TopicSuggestionService(db, current, new ClassViewAccess(db, current), new MockTopicSuggestionProvider(), new InMemoryAiQuotaGate(), new InMemoryAiBudgetGate(), Options.Create(new AiOptions { Enabled = true, Provider = "MOCK", AllowInMemoryQuotaStore = true, RequireSharedQuotaStore = false }), NullLogger<TopicSuggestionService>.Instance);
        var error = await Assert.ThrowsAsync<AppException>(() => service.GenerateAsync(c1.Id, group.Id, new TopicSuggestionRequest { Field = "X" }, CancellationToken.None));
        Assert.Equal(ErrorCodes.NotFound, error.Code);
    }

    private sealed class ThrowingProvider : IAiSuggestionProvider
    {
        public Task<AiProviderResult> GenerateAsync(TopicSuggestionCriteria criteria, CancellationToken cancellationToken) => throw new InvalidOperationException("must not call provider");
    }

    private sealed class TestCurrentUser(int id, UserRole role) : ICurrentUser
    {
        public bool IsAuthenticated => true;
        public int UserId => id;
        public UserRole Role => role;
    }
}
