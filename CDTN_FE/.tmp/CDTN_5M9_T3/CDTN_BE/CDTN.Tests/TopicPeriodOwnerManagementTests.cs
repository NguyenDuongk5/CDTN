using CDTN.BLL.Common;
using CDTN.BLL.TopicPeriods;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.Tests;

file sealed class OwnerCurrentUser(int id, UserRole role) : ICurrentUser
{
    public bool IsAuthenticated => true;
    public int UserId => id;
    public UserRole Role => role;
}

public class TopicPeriodOwnerManagementTests
{
    private static readonly DateTime Now = new(2026, 11, 2, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Update_changes_allowed_fields_and_dto_cannot_change_owner_scope_or_status()
    {
        await using var db = TestHelpers.NewDb();
        var owner = Lecturer(db, "owner");
        var period = Period(db, owner, start: Now.AddDays(1));
        var sut = Service(db, owner);
        var request = Update(period, "Tên mới", 5, Now.AddDays(2), Now.AddDays(4));

        var result = await sut.UpdateAsync(period.Id, request);

        Assert.True(result.Changed);
        Assert.Equal("Tên mới", result.Period.Name);
        Assert.Equal(owner.Id, result.Period.OwnerId);
        Assert.True(result.Period.IsPublic);
        Assert.Null(typeof(UpdateTopicPeriodRequest).GetProperty("OwnerId"));
        Assert.Null(typeof(UpdateTopicPeriodRequest).GetProperty("Status"));
        Assert.Null(typeof(UpdateTopicPeriodRequest).GetProperty("IsPublic"));
        Assert.Null(typeof(UpdateTopicPeriodRequest).GetProperty("FacultyId"));
    }

    [Fact]
    public async Task Started_period_keeps_start_date_but_can_extend_end_date()
    {
        await using var db = TestHelpers.NewDb();
        var owner = Lecturer(db, "owner");
        var period = Period(db, owner, start: Now.AddDays(-1));
        var sut = Service(db, owner);

        var changedStart = Update(period, period.Name, period.MaxMember, Now.AddHours(-1), Now.AddDays(3));
        var error = await Assert.ThrowsAsync<AppException>(() => sut.UpdateAsync(period.Id, changedStart));
        Assert.Contains("startDate", error.Errors!.Keys);

        var valid = Update(period, period.Name, period.MaxMember, period.StartDate, Now.AddDays(3));
        Assert.True((await sut.UpdateAsync(period.Id, valid)).Changed);
    }

    [Fact]
    public async Task Cannot_shrink_below_joined_count_or_use_invalid_dates()
    {
        await using var db = TestHelpers.NewDb();
        var owner = Lecturer(db, "owner");
        var member = Student(db, "member");
        var period = Period(db, owner, max: 3, start: Now.AddDays(1));
        AddMember(db, period, member);
        var sut = Service(db, owner);

        var shrink = await Assert.ThrowsAsync<AppException>(() => sut.UpdateAsync(period.Id,
            Update(period, period.Name, 1, period.StartDate, period.EndDate)));
        Assert.Contains("maxMember", shrink.Errors!.Keys);
        var invalid = await Assert.ThrowsAsync<AppException>(() => sut.UpdateAsync(period.Id,
            Update(period, period.Name, 3, Now.AddDays(3), Now.AddDays(2))));
        Assert.Contains("endDate", invalid.Errors!.Keys);
    }

    [Theory]
    [InlineData(TopicPeriodStatus.Closed, 1)]
    [InlineData(TopicPeriodStatus.Open, -1)]
    [InlineData(TopicPeriodStatus.Locked, -1)]
    public async Task Closed_or_effectively_expired_period_cannot_be_updated(TopicPeriodStatus status, int endDays)
    {
        await using var db = TestHelpers.NewDb();
        var owner = Lecturer(db, "owner");
        var period = Period(db, owner, status: status, start: Now.AddDays(-2), end: Now.AddDays(endDays));
        var error = await Assert.ThrowsAsync<AppException>(() => Service(db, owner).UpdateAsync(period.Id,
            Update(period, "Không được", 2, period.StartDate, Now.AddDays(3))));
        Assert.Equal(ErrorCodes.InvalidState, error.Code);
    }

    [Fact]
    public async Task Lock_open_close_transitions_are_valid_and_idempotent_without_duplicate_audit()
    {
        await using var db = TestHelpers.NewDb();
        var owner = Lecturer(db, "owner");
        var period = Period(db, owner, start: Now.AddDays(1));
        var sut = Service(db, owner);

        Assert.True((await sut.LockAsync(period.Id)).Changed);
        Assert.False((await sut.LockAsync(period.Id)).Changed);
        Assert.True((await sut.OpenAsync(period.Id)).Changed);
        Assert.False((await sut.OpenAsync(period.Id)).Changed);
        Assert.True((await sut.CloseAsync(period.Id)).Changed);
        Assert.False((await sut.CloseAsync(period.Id)).Changed);
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "TOPIC_PERIOD_LOCKED"));
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "TOPIC_PERIOD_OPENED"));
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "TOPIC_PERIOD_CLOSED"));
        Assert.Equal(ErrorCodes.InvalidState,
            (await Assert.ThrowsAsync<AppException>(() => sut.OpenAsync(period.Id))).Code);
    }

    [Fact]
    public async Task Expired_open_is_effectively_closed_and_cannot_be_reopened()
    {
        await using var db = TestHelpers.NewDb();
        var owner = Lecturer(db, "owner");
        var period = Period(db, owner, start: Now.AddDays(-2), end: Now.AddDays(-1));
        var sut = Service(db, owner);
        Assert.False((await sut.CloseAsync(period.Id)).Changed);
        Assert.Equal(ErrorCodes.InvalidState,
            (await Assert.ThrowsAsync<AppException>(() => sut.OpenAsync(period.Id))).Code);
        Assert.Equal(TopicPeriodStatus.Open, (await db.TopicPeriods.SingleAsync()).Status);
    }

    [Fact]
    public async Task Allow_proposal_is_supported_open_or_locked_and_is_idempotent()
    {
        await using var db = TestHelpers.NewDb();
        var owner = Lecturer(db, "owner");
        var period = Period(db, owner, allowProposal: false);
        var sut = Service(db, owner);
        Assert.True((await sut.SetAllowProposalAsync(period.Id, true)).Changed);
        Assert.False((await sut.SetAllowProposalAsync(period.Id, true)).Changed);
        await sut.LockAsync(period.Id);
        Assert.True((await sut.SetAllowProposalAsync(period.Id, false)).Changed);
        Assert.Equal(2, await db.AuditLogs.CountAsync(x => x.Action == "TOPIC_PERIOD_ALLOW_PROPOSAL_CHANGED"));
        await sut.CloseAsync(period.Id);
        Assert.Equal(ErrorCodes.InvalidState,
            (await Assert.ThrowsAsync<AppException>(() => sut.SetAllowProposalAsync(period.Id, true))).Code);
    }

    [Fact]
    public async Task Outsider_admin_and_inactive_owner_cannot_mutate()
    {
        await using var db = TestHelpers.NewDb();
        var owner = Lecturer(db, "owner");
        var outsider = Lecturer(db, "outsider");
        var admin = TestHelpers.AddUser(db, "admin", "abc12345", UserRole.Admin);
        var period = Period(db, owner);
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => Service(db, outsider).LockAsync(period.Id))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => Service(db, admin).LockAsync(period.Id))).StatusCode);
        owner.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Equal(ErrorCodes.AccountLocked,
            (await Assert.ThrowsAsync<AppException>(() => Service(db, owner).LockAsync(period.Id))).Code);
    }

    [Fact]
    public async Task Delete_owner_only_period_succeeds_and_preserves_audit()
    {
        await using var db = TestHelpers.NewDb();
        var owner = Lecturer(db, "owner");
        var period = Period(db, owner);
        await Service(db, owner).DeleteAsync(period.Id);
        Assert.Empty(db.TopicPeriods);
        Assert.Empty(db.PeriodMembers);
        var audit = Assert.Single(db.AuditLogs);
        Assert.Equal("TOPIC_PERIOD_DELETED", audit.Action);
        Assert.Equal(period.Id.ToString(), audit.EntityId);
    }

    [Theory]
    [InlineData(PeriodMemberStatus.Joined)]
    [InlineData(PeriodMemberStatus.Left)]
    public async Task Delete_rejects_any_other_member_even_if_left(PeriodMemberStatus status)
    {
        await using var db = TestHelpers.NewDb();
        var owner = Lecturer(db, "owner");
        var member = Student(db, "member");
        var period = Period(db, owner);
        AddMember(db, period, member, status);
        var error = await Assert.ThrowsAsync<AppException>(() => Service(db, owner).DeleteAsync(period.Id));
        Assert.Equal(ErrorCodes.InUse, error.Code);
        Assert.Single(db.TopicPeriods);
    }

    [Fact]
    public async Task No_op_update_creates_no_audit()
    {
        await using var db = TestHelpers.NewDb();
        var owner = Lecturer(db, "owner");
        var period = Period(db, owner, start: Now.AddDays(1));
        var result = await Service(db, owner).UpdateAsync(period.Id,
            Update(period, period.Name, period.MaxMember, period.StartDate, period.EndDate));
        Assert.False(result.Changed);
        Assert.Empty(db.AuditLogs);
    }

    private static TopicPeriodService Service(AppDbContext db, User user) =>
        new(db, new OwnerCurrentUser(user.Id, user.Role), new FakeClock(Now));

    private static UpdateTopicPeriodRequest Update(TopicPeriod p, string name, int max, DateTime start, DateTime end) =>
        new() { Name = name, Description = p.Description, MaxMember = max, StartDate = start, EndDate = end };

    private static User Lecturer(AppDbContext db, string name)
    {
        var u = TestHelpers.AddUser(db, name, "abc12345", UserRole.Lecturer);
        db.Lecturers.Add(new Lecturer { UserId = u.Id, LecturerCode = name.ToUpperInvariant() });
        db.SaveChanges(); return u;
    }

    private static User Student(AppDbContext db, string name)
    {
        var u = TestHelpers.AddUser(db, name, "abc12345", UserRole.Student);
        db.Students.Add(new Student { UserId = u.Id, StudentCode = name.ToUpperInvariant() });
        db.SaveChanges(); return u;
    }

    private static TopicPeriod Period(AppDbContext db, User owner, int max = 3,
        TopicPeriodStatus status = TopicPeriodStatus.Open, DateTime? start = null, DateTime? end = null,
        bool allowProposal = true)
    {
        var p = new TopicPeriod
        {
            Name = "Đợt", Description = "Mô tả", OwnerId = owner.Id, IsPublic = true,
            MaxMember = max, Status = status, AllowProposal = allowProposal,
            StartDate = start ?? Now.AddDays(-1), EndDate = end ?? Now.AddDays(2)
        };
        db.TopicPeriods.Add(p);
        db.PeriodMembers.Add(new PeriodMember
        {
            Period = p, UserId = owner.Id, MemberRole = PeriodMemberRole.Owner,
            Status = PeriodMemberStatus.Joined, JoinDate = Now.AddDays(-1)
        });
        db.SaveChanges(); return p;
    }

    private static void AddMember(AppDbContext db, TopicPeriod period, User user,
        PeriodMemberStatus status = PeriodMemberStatus.Joined)
    {
        db.PeriodMembers.Add(new PeriodMember
        {
            PeriodId = period.Id, UserId = user.Id, MemberRole = PeriodMemberRole.Student,
            Status = status, JoinDate = Now.AddHours(-1), LeaveDate = status == PeriodMemberStatus.Left ? Now : null
        });
        db.SaveChanges();
    }
}
