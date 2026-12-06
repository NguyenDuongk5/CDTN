using CDTN.BLL.Common;
using CDTN.BLL.TopicPeriods;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CDTN.Tests;

file sealed class PeriodCurrentUser(int id, UserRole role, bool authenticated = true) : ICurrentUser
{
    public bool IsAuthenticated => authenticated;
    public int UserId => id;
    public UserRole Role => role;
}

public class TopicPeriodServiceTests
{
    private static readonly DateTime Now = new(2026, 11, 1, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Lecturer_creates_open_public_period_and_becomes_the_only_owner_member()
    {
        await using var db = TestHelpers.NewDb();
        var lecturer = AddLecturer(db, "gv1", faculty: null);
        var sut = Service(db, lecturer);

        var result = await sut.CreateAsync(Request(isPublic: true));

        Assert.Equal(TopicPeriodStatus.Open, result.Status);
        Assert.True(result.IsPublic);
        Assert.Null(result.FacultyId);
        Assert.Equal(lecturer.Id, result.OwnerId);
        Assert.True(result.IsOwner);
        Assert.Equal(PeriodMemberStatus.Joined, result.MyMembershipStatus);
        Assert.Equal(1, result.JoinedMemberCount);
        var member = Assert.Single(await db.PeriodMembers.ToListAsync());
        Assert.Equal((lecturer.Id, PeriodMemberRole.Owner, PeriodMemberStatus.Joined),
            (member.UserId, member.MemberRole, member.Status));
    }

    [Fact]
    public async Task Faculty_period_uses_the_lecturers_faculty_and_rejects_legacy_lecturer_without_one()
    {
        await using var db = TestHelpers.NewDb();
        var faculty = new Faculty { Code = "CNTT", Name = "Công nghệ thông tin" };
        db.Faculties.Add(faculty);
        await db.SaveChangesAsync();
        var lecturer = AddLecturer(db, "gv1", faculty.Id);

        var created = await Service(db, lecturer).CreateAsync(Request(isPublic: false));
        Assert.Equal(faculty.Id, created.FacultyId);
        Assert.Equal("CNTT", created.FacultyCode);

        var legacy = AddLecturer(db, "legacy", faculty: null);
        var error = await Assert.ThrowsAsync<AppException>(() =>
            Service(db, legacy).CreateAsync(Request(isPublic: false)));
        Assert.Equal(ErrorCodes.ValidationFailed, error.Code);
        Assert.Contains("facultyId", error.Errors!.Keys);
    }

    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Student)]
    public async Task Admin_and_student_cannot_create(UserRole role)
    {
        await using var db = TestHelpers.NewDb();
        var user = TestHelpers.AddUser(db, role.ToString(), "abc12345", role);
        var error = await Assert.ThrowsAsync<AppException>(() => Service(db, user).CreateAsync(Request()));
        Assert.Equal(403, error.StatusCode);
        Assert.Empty(db.TopicPeriods);
    }

    [Fact]
    public async Task Inactive_lecturer_cannot_create()
    {
        await using var db = TestHelpers.NewDb();
        var lecturer = AddLecturer(db, "locked", faculty: null, active: false);
        var error = await Assert.ThrowsAsync<AppException>(() => Service(db, lecturer).CreateAsync(Request()));
        Assert.Equal(ErrorCodes.AccountLocked, error.Code);
        Assert.Empty(db.TopicPeriods);
    }

    [Theory]
    [InlineData(0, 1, 2)]
    [InlineData(1, 2, 1)]
    [InlineData(1, -1, 0)]
    public async Task Invalid_capacity_or_dates_are_rejected(int maxMember, int startDays, int endDays)
    {
        await using var db = TestHelpers.NewDb();
        var lecturer = AddLecturer(db, "gv1", faculty: null);
        var request = Request();
        request.MaxMember = maxMember;
        request.StartDate = Now.AddDays(startDays);
        request.EndDate = Now.AddDays(endDays);

        var error = await Assert.ThrowsAsync<AppException>(() => Service(db, lecturer).CreateAsync(request));
        Assert.Equal(ErrorCodes.ValidationFailed, error.Code);
        Assert.Empty(db.TopicPeriods);
    }

    [Fact]
    public async Task Payload_has_no_owner_or_member_fields_and_owner_always_comes_from_identity()
    {
        Assert.Null(typeof(CreateTopicPeriodRequest).GetProperty("OwnerId"));
        Assert.Null(typeof(CreateTopicPeriodRequest).GetProperty("Members"));

        await using var db = TestHelpers.NewDb();
        var lecturer = AddLecturer(db, "gv1", faculty: null);
        var other = AddLecturer(db, "gv2", faculty: null);
        var created = await Service(db, lecturer).CreateAsync(Request());
        Assert.Equal(lecturer.Id, created.OwnerId);
        Assert.NotEqual(other.Id, created.OwnerId);
    }

    [Fact]
    public async Task List_and_detail_include_caller_context_capacity_and_effective_expiry()
    {
        await using var db = TestHelpers.NewDb();
        var owner = AddLecturer(db, "owner", faculty: null);
        var student = TestHelpers.AddUser(db, "student", "abc12345", UserRole.Student);
        var period = new TopicPeriod
        {
            Name = "Đã hết hạn", OwnerId = owner.Id, IsPublic = true, MaxMember = 3,
            Status = TopicPeriodStatus.Open, StartDate = Now.AddDays(-2), EndDate = Now.AddMinutes(-1)
        };
        db.TopicPeriods.Add(period);
        db.PeriodMembers.Add(new PeriodMember
        {
            Period = period, UserId = owner.Id, MemberRole = PeriodMemberRole.Owner,
            Status = PeriodMemberStatus.Joined, JoinDate = Now.AddDays(-2)
        });
        await db.SaveChangesAsync();

        var studentView = Service(db, student);
        var item = Assert.Single((await studentView.ListAsync(new TopicPeriodListQuery())).Items);
        Assert.Equal(TopicPeriodStatus.Closed, item.Status);
        Assert.False(item.IsRegistrationOpen);
        Assert.False(item.IsOwner);
        Assert.Null(item.MyMembershipStatus);
        Assert.Equal((1, 2), (item.JoinedMemberCount, item.RemainingCapacity));
        Assert.Equal(item, await studentView.GetAsync(period.Id));

        var ownerView = await Service(db, owner).GetAsync(period.Id);
        Assert.True(ownerView.IsOwner);
        Assert.Equal(PeriodMemberStatus.Joined, ownerView.MyMembershipStatus);
        Assert.Equal(TopicPeriodStatus.Open, (await db.TopicPeriods.SingleAsync()).Status);
    }

    [Fact]
    public async Task List_has_stable_newest_first_pagination()
    {
        await using var db = TestHelpers.NewDb();
        var lecturer = AddLecturer(db, "gv1", faculty: null);
        for (var i = 1; i <= 3; i++)
        {
            var p = new TopicPeriod
            {
                Name = $"P{i}", OwnerId = lecturer.Id, IsPublic = true, MaxMember = 1,
                Status = TopicPeriodStatus.Open, StartDate = Now, EndDate = Now.AddDays(2),
                CreatedAt = Now.AddMinutes(i), UpdatedAt = Now.AddMinutes(i)
            };
            db.TopicPeriods.Add(p);
        }
        await db.SaveChangesAsync();

        var result = await Service(db, lecturer).ListAsync(new TopicPeriodListQuery { Page = 2, PageSize = 2 });
        Assert.Equal(3, result.Total);
        Assert.Equal("P1", Assert.Single(result.Items).Name);
    }

    [Fact]
    public async Task Failure_while_saving_owner_member_rolls_back_period()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .AddInterceptors(new RejectOwnerMemberInterceptor())
            .Options;
        await using var db = new AppDbContext(options);
        var lecturer = AddLecturer(db, "gv1", faculty: null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service(db, lecturer).CreateAsync(Request()));
        Assert.Empty(await db.TopicPeriods.AsNoTracking().ToListAsync());
        Assert.Empty(await db.PeriodMembers.AsNoTracking().ToListAsync());
    }

    private static TopicPeriodService Service(AppDbContext db, User user) =>
        new(db, new PeriodCurrentUser(user.Id, user.Role), new FakeClock(Now));

    private static CreateTopicPeriodRequest Request(bool isPublic = true) => new()
    {
        Name = "Đợt đăng ký 1", Description = "Mô tả", IsPublic = isPublic,
        MaxMember = 10, AllowProposal = true, StartDate = Now.AddHours(-1), EndDate = Now.AddDays(7)
    };

    private static User AddLecturer(AppDbContext db, string username, int? faculty, bool active = true)
    {
        var user = TestHelpers.AddUser(db, username, "abc12345", UserRole.Lecturer, active);
        user.FacultyId = faculty;
        db.Lecturers.Add(new Lecturer { UserId = user.Id, LecturerCode = username.ToUpperInvariant() });
        db.SaveChanges();
        return user;
    }

    private sealed class RejectOwnerMemberInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<PeriodMember>().Any(e => e.State == EntityState.Added))
                throw new InvalidOperationException("Simulated owner-member insert failure.");
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}
