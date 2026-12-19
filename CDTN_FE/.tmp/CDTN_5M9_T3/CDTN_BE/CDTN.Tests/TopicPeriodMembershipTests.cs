using CDTN.BLL.Common;
using CDTN.BLL.TopicPeriods;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.Tests;

file sealed class MemberCurrentUser(int id, UserRole role) : ICurrentUser
{
    public bool IsAuthenticated => true;
    public int UserId => id;
    public UserRole Role => role;
}

public class TopicPeriodMembershipTests
{
    private static readonly DateTime Now = new(2026, 11, 2, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Public_period_accepts_student_without_faculty_and_join_is_idempotent()
    {
        await using var db = TestHelpers.NewDb();
        var owner = Lecturer(db, "owner");
        var student = Student(db, "legacy", faculty: null);
        var period = Period(db, owner, isPublic: true, max: 2);
        var sut = Service(db, student);

        var first = await sut.JoinAsync(period.Id);
        var second = await sut.JoinAsync(period.Id);

        Assert.True(first.Changed);
        Assert.False(second.Changed);
        Assert.Equal(PeriodMemberRole.Student, first.Member.MemberRole);
        Assert.Equal(2, await db.PeriodMembers.CountAsync());
        Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.Action == "PERIOD_MEMBER_JOINED"));
    }

    [Fact]
    public async Task Faculty_period_accepts_matching_faculty_and_rejects_other_or_null_faculty()
    {
        await using var db = TestHelpers.NewDb();
        var f1 = Faculty(db, "F1");
        var f2 = Faculty(db, "F2");
        var owner = Lecturer(db, "owner", f1.Id);
        var period = Period(db, owner, isPublic: false, max: 4, faculty: f1.Id);
        var matching = Student(db, "matching", f1.Id);
        var other = Student(db, "other", f2.Id);
        var legacy = Student(db, "legacy", null);

        Assert.True((await Service(db, matching).JoinAsync(period.Id)).Changed);
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => Service(db, other).JoinAsync(period.Id))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => Service(db, legacy).JoinAsync(period.Id))).StatusCode);
    }

    [Theory]
    [InlineData(TopicPeriodStatus.Locked, -1, 1)]
    [InlineData(TopicPeriodStatus.Closed, -1, 1)]
    [InlineData(TopicPeriodStatus.Open, 1, 2)]
    [InlineData(TopicPeriodStatus.Open, -2, -1)]
    public async Task Join_rejects_non_open_or_outside_registration_window(TopicPeriodStatus status, int startDays, int endDays)
    {
        await using var db = TestHelpers.NewDb();
        var owner = Lecturer(db, "owner");
        var student = Student(db, "student");
        var period = Period(db, owner, true, 2, status: status, start: Now.AddDays(startDays), end: Now.AddDays(endDays));
        var error = await Assert.ThrowsAsync<AppException>(() => Service(db, student).JoinAsync(period.Id));
        Assert.Equal(ErrorCodes.InvalidState, error.Code);
        Assert.Single(db.PeriodMembers);
    }

    [Fact]
    public async Task Owner_counts_toward_capacity_and_full_period_is_rejected()
    {
        await using var db = TestHelpers.NewDb();
        var owner = Lecturer(db, "owner");
        var student = Student(db, "student");
        var period = Period(db, owner, true, max: 1);
        var error = await Assert.ThrowsAsync<AppException>(() => Service(db, student).JoinAsync(period.Id));
        Assert.Equal(ErrorCodes.InUse, error.Code);
        Assert.Contains("maxMember", error.Errors!.Keys);
    }

    [Fact]
    public async Task Left_member_rejoins_same_row_and_clears_leave_date()
    {
        await using var db = TestHelpers.NewDb();
        var owner = Lecturer(db, "owner");
        var student = Student(db, "student");
        var period = Period(db, owner, true, 2);
        var sut = Service(db, student);
        await sut.JoinAsync(period.Id);
        var originalId = (await db.PeriodMembers.SingleAsync(m => m.UserId == student.Id)).Id;
        Assert.True((await sut.LeaveAsync(period.Id)).Changed);
        Assert.False((await sut.LeaveAsync(period.Id)).Changed);

        var rejoined = await sut.JoinAsync(period.Id);
        var row = await db.PeriodMembers.SingleAsync(m => m.UserId == student.Id);
        Assert.Equal(originalId, row.Id);
        Assert.Null(row.LeaveDate);
        Assert.Equal(PeriodMemberStatus.Joined, row.Status);
        Assert.Equal(2, await db.AuditLogs.CountAsync(a => a.Action == "PERIOD_MEMBER_JOINED"));
        Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.Action == "PERIOD_MEMBER_LEFT"));
        Assert.True(rejoined.Changed);
    }

    [Fact]
    public async Task Owner_cannot_leave_and_never_member_gets_clear_error()
    {
        await using var db = TestHelpers.NewDb();
        var owner = Lecturer(db, "owner");
        var outsider = Student(db, "outsider");
        var period = Period(db, owner, true, 3);
        Assert.Equal(ErrorCodes.InvalidState,
            (await Assert.ThrowsAsync<AppException>(() => Service(db, owner).LeaveAsync(period.Id))).Code);
        Assert.Equal(ErrorCodes.InvalidState,
            (await Assert.ThrowsAsync<AppException>(() => Service(db, outsider).LeaveAsync(period.Id))).Code);
    }

    [Fact]
    public async Task Leave_is_allowed_after_period_closes()
    {
        await using var db = TestHelpers.NewDb();
        var owner = Lecturer(db, "owner");
        var student = Student(db, "student");
        var period = Period(db, owner, true, 2);
        var sut = Service(db, student);
        await sut.JoinAsync(period.Id);
        period.Status = TopicPeriodStatus.Closed;
        period.EndDate = Now.AddDays(-1);
        period.StartDate = Now.AddDays(-2);
        await db.SaveChangesAsync();
        Assert.True((await sut.LeaveAsync(period.Id)).Changed);
    }

    [Fact]
    public async Task Member_list_enforces_access_filter_and_returns_only_safe_fields()
    {
        await using var db = TestHelpers.NewDb();
        var faculty = Faculty(db, "F1");
        var owner = Lecturer(db, "owner", faculty.Id);
        var member = Student(db, "member", faculty.Id);
        member.Email = "private@example.test";
        member.Phone = "secret";
        var outsider = Student(db, "outsider");
        var admin = TestHelpers.AddUser(db, "admin", "abc12345", UserRole.Admin);
        var period = Period(db, owner, true, 3);
        await Service(db, member).JoinAsync(period.Id);
        await Service(db, member).LeaveAsync(period.Id);

        await Assert.ThrowsAsync<AppException>(() => Service(db, outsider).ListMembersAsync(period.Id, new PeriodMemberListQuery()));
        var ownerJoined = await Service(db, owner).ListMembersAsync(period.Id, new PeriodMemberListQuery());
        Assert.Equal(owner.Id, Assert.Single(ownerJoined.Items).UserId);
        var ownerLeft = await Service(db, owner).ListMembersAsync(period.Id,
            new PeriodMemberListQuery { Status = PeriodMemberStatus.Left });
        Assert.Equal(member.Id, Assert.Single(ownerLeft.Items).UserId);
        var adminLeft = await Service(db, admin).ListMembersAsync(period.Id,
            new PeriodMemberListQuery { Status = PeriodMemberStatus.Left });
        Assert.Single(adminLeft.Items);

        var properties = typeof(PeriodMemberDto).GetProperties().Select(p => p.Name).ToHashSet();
        Assert.DoesNotContain("Email", properties);
        Assert.DoesNotContain("Phone", properties);
        Assert.DoesNotContain("Username", properties);
    }

    [Fact]
    public async Task Joined_non_owner_cannot_view_left_members()
    {
        await using var db = TestHelpers.NewDb();
        var owner = Lecturer(db, "owner");
        var member = Student(db, "member");
        var left = Student(db, "left");
        var period = Period(db, owner, true, 3);
        await Service(db, member).JoinAsync(period.Id);
        await Service(db, left).JoinAsync(period.Id);
        await Service(db, left).LeaveAsync(period.Id);
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => Service(db, member).ListMembersAsync(
            period.Id, new PeriodMemberListQuery { Status = PeriodMemberStatus.Left }))).StatusCode);
    }

    [Fact]
    public async Task Admin_and_inactive_accounts_cannot_join()
    {
        await using var db = TestHelpers.NewDb();
        var owner = Lecturer(db, "owner");
        var admin = TestHelpers.AddUser(db, "admin", "abc12345", UserRole.Admin);
        var inactive = Student(db, "inactive", active: false);
        var period = Period(db, owner, true, 3);
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => Service(db, admin).JoinAsync(period.Id))).StatusCode);
        Assert.Equal(ErrorCodes.AccountLocked,
            (await Assert.ThrowsAsync<AppException>(() => Service(db, inactive).JoinAsync(period.Id))).Code);
    }

    private static TopicPeriodService Service(AppDbContext db, User user) =>
        new(db, new MemberCurrentUser(user.Id, user.Role), new FakeClock(Now));

    private static Faculty Faculty(AppDbContext db, string code)
    {
        var f = new Faculty { Code = code, Name = "Khoa " + code };
        db.Faculties.Add(f); db.SaveChanges(); return f;
    }

    private static User Lecturer(AppDbContext db, string name, int? faculty = null, bool active = true)
    {
        var u = TestHelpers.AddUser(db, name, "abc12345", UserRole.Lecturer, active);
        u.FacultyId = faculty;
        db.Lecturers.Add(new Lecturer { UserId = u.Id, LecturerCode = name.ToUpperInvariant() });
        db.SaveChanges(); return u;
    }

    private static User Student(AppDbContext db, string name, int? faculty = null, bool active = true)
    {
        var u = TestHelpers.AddUser(db, name, "abc12345", UserRole.Student, active);
        u.FacultyId = faculty;
        db.Students.Add(new Student { UserId = u.Id, StudentCode = name.ToUpperInvariant() });
        db.SaveChanges(); return u;
    }

    private static TopicPeriod Period(AppDbContext db, User owner, bool isPublic, int max, int? faculty = null,
        TopicPeriodStatus status = TopicPeriodStatus.Open, DateTime? start = null, DateTime? end = null)
    {
        var p = new TopicPeriod
        {
            Name = "Đợt", OwnerId = owner.Id, IsPublic = isPublic, FacultyId = faculty,
            MaxMember = max, Status = status, StartDate = start ?? Now.AddDays(-1), EndDate = end ?? Now.AddDays(1)
        };
        db.TopicPeriods.Add(p);
        db.PeriodMembers.Add(new PeriodMember
        {
            Period = p, UserId = owner.Id, MemberRole = PeriodMemberRole.Owner,
            Status = PeriodMemberStatus.Joined, JoinDate = Now.AddDays(-1)
        });
        db.SaveChanges(); return p;
    }
}
