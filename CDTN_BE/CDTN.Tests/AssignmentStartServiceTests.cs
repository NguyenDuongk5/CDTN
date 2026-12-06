using CDTN.BLL.Common;
using CDTN.BLL.Students;
using CDTN.BLL.Teaching;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.Tests;

file sealed class StartCaller(int id) : ICurrentUser
{
    public bool IsAuthenticated => true;
    public int UserId => id;
    public UserRole Role => UserRole.Student;
}

public sealed class AssignmentStartServiceTests
{
    private readonly AppDbContext db = TestHelpers.NewDb();
    private readonly FakeClock clock = new(new DateTime(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc));
    private readonly int classId, groupId, leaderId, memberId, assignmentId;

    public AssignmentStartServiceTests()
    {
        var admin = TestHelpers.AddUser(db, "start-admin", "abc12345", UserRole.Admin);
        var lecturer = TestHelpers.AddUser(db, "start-lecturer", "abc12345", UserRole.Lecturer);
        db.Lecturers.Add(new Lecturer { UserId = lecturer.Id, LecturerCode = "START-L" });
        leaderId = AddStudent("leader"); memberId = AddStudent("member");
        var cls = new TopicClass
        {
            Code = "START-C", Name = "Lớp bắt đầu", Semester = "1", AcademicYear = "2026",
            Status = ClassStatus.Open, MainLecturerId = lecturer.Id, CreatedById = admin.Id,
            MinGroupSize = 2, MaxGroupSize = 3,
            RegistrationStart = clock.UtcNow.AddDays(-10), RegistrationEnd = clock.UtcNow.AddDays(-1)
        };
        db.TopicClasses.Add(cls); db.SaveChanges(); classId = cls.Id;
        foreach (var id in new[] { leaderId, memberId })
            db.ClassStudents.Add(new ClassStudent { ClassId = classId, StudentId = id, AddedById = admin.Id, AddedAt = clock.UtcNow });
        var lg = new LecturerGroup { ClassId = classId, Name = "GV", CreatedById = lecturer.Id };
        db.LecturerGroups.Add(lg); db.SaveChanges();
        var topic = new Topic { ClassId = classId, LecturerGroupId = lg.Id, Code = "START-T", Title = "Chủ đề", Description = "d", Objective = "o", SupervisorLecturerId = lecturer.Id, MaxMember = 3, RegistrationStatus = TopicRegistrationStatus.Open, Status = TopicStatus.Published, CreatedById = lecturer.Id };
        db.Topics.Add(topic);
        var group = new StudentGroup { ClassId = classId, Name = "Nhóm", LeaderStudentId = leaderId };
        db.StudentGroups.Add(group); db.SaveChanges(); groupId = group.Id;
        db.StudentGroupMembers.AddRange(
            new StudentGroupMember { GroupId = groupId, ClassId = classId, StudentId = leaderId, JoinedAt = clock.UtcNow },
            new StudentGroupMember { GroupId = groupId, ClassId = classId, StudentId = memberId, JoinedAt = clock.UtcNow });
        var request = new TopicRequest { ClassId = classId, StudentGroupId = groupId, LecturerGroupId = lg.Id, TopicId = topic.Id, Type = RequestType.Register, SubmittedById = leaderId, Status = RequestStatus.Approved };
        db.TopicRequests.Add(request); db.SaveChanges();
        var assignment = new TopicAssignment { ClassId = classId, TopicId = topic.Id, StudentGroupId = groupId, RequestId = request.Id, AssignedById = lecturer.Id, AssignedAt = clock.UtcNow, ProgressStatus = ProgressStatus.NotStarted };
        db.TopicAssignments.Add(assignment);
        db.StudentGroupInvitations.Add(new StudentGroupInvitation { ClassId = classId, GroupId = groupId, InvitedStudentId = memberId, InvitedById = leaderId, Status = InvitationStatus.Pending });
        db.SaveChanges(); assignmentId = assignment.Id;
    }

    [Fact]
    public async Task Leader_starts_after_registration_end_atomically()
    {
        var before = await Service(leaderId).GetCurrentGroupAsync(classId);
        Assert.True(before!.CanStart); Assert.True(before.IsAwaitingMembers is false);
        var result = await Service(leaderId).StartCurrentGroupAsync(classId);
        Assert.Equal(ProgressStatus.InProgress, result.ProgressStatus);
        Assert.Equal(leaderId, result.StartedById);
        Assert.Equal(ProgressStatus.InProgress, (await db.TopicAssignments.FindAsync(assignmentId))!.ProgressStatus);
        Assert.Single(db.ProgressUpdates.Where(x => x.AssignmentId == assignmentId));
        Assert.Single(db.AuditLogs.Where(x => x.Action == "ASSIGNMENT_STARTED"));
        Assert.Equal(InvitationStatus.Cancelled, (await db.StudentGroupInvitations.SingleAsync()).Status);
        Assert.False((await Service(leaderId).GetCurrentGroupAsync(classId))!.CanStart);
    }

    [Fact]
    public async Task Missing_member_is_rejected()
    {
        (await db.StudentGroupMembers.SingleAsync(m => m.StudentId == memberId)).LeftAt = clock.UtcNow;
        await db.SaveChangesAsync();
        var error = await Assert.ThrowsAsync<AppException>(() => Service(leaderId).StartCurrentGroupAsync(classId));
        Assert.Equal(ErrorCodes.InsufficientMembers, error.Code);
    }

    [Fact]
    public async Task Invalid_member_is_rejected()
    {
        (await db.Users.FindAsync(memberId))!.IsActive = false; await db.SaveChangesAsync();
        var error = await Assert.ThrowsAsync<AppException>(() => Service(leaderId).StartCurrentGroupAsync(classId));
        Assert.Equal(ErrorCodes.InvalidMember, error.Code);
    }

    [Fact]
    public async Task Closed_class_and_non_leader_are_rejected()
    {
        var outsider = AddStudent("outsider");
        db.ClassStudents.Add(new ClassStudent { ClassId = classId, StudentId = outsider, AddedById = leaderId, AddedAt = clock.UtcNow });
        await db.SaveChangesAsync();
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => Service(outsider).StartCurrentGroupAsync(classId))).StatusCode);
        (await db.TopicClasses.FindAsync(classId))!.Status = ClassStatus.Closed; await db.SaveChangesAsync();
        Assert.Equal(ErrorCodes.InvalidState, (await Assert.ThrowsAsync<AppException>(() => Service(leaderId).StartCurrentGroupAsync(classId))).Code);
    }

    [Fact]
    public async Task Legacy_topic_without_max_member_is_rejected()
    {
        (await db.Topics.SingleAsync()).MaxMember = null; await db.SaveChangesAsync();
        Assert.Equal(ErrorCodes.InvalidState, (await Assert.ThrowsAsync<AppException>(() => Service(leaderId).StartCurrentGroupAsync(classId))).Code);
    }

    [Fact]
    public async Task Deadline_equal_to_now_blocks_start_and_capability()
    {
        (await db.TopicAssignments.FindAsync(assignmentId))!.ReservationExpiresAt = clock.UtcNow;
        await db.SaveChangesAsync();

        var current = await Service(leaderId).GetCurrentGroupAsync(classId);
        Assert.True(current!.IsReservationExpired);
        Assert.False(current.CanStart);
        var error = await Assert.ThrowsAsync<AppException>(() => Service(leaderId).StartCurrentGroupAsync(classId));
        Assert.Equal(ErrorCodes.ReservationExpired, error.Code);
        Assert.Empty(db.ProgressUpdates.Where(x => x.AssignmentId == assignmentId));
    }

    [Fact]
    public async Task Deadline_after_now_allows_start_and_legacy_null_remains_allowed()
    {
        var assignment = (await db.TopicAssignments.FindAsync(assignmentId))!;
        assignment.ReservationExpiresAt = clock.UtcNow.AddSeconds(1);
        await db.SaveChangesAsync();
        Assert.True((await Service(leaderId).GetCurrentGroupAsync(classId))!.CanStart);

        assignment.ReservationExpiresAt = null;
        await db.SaveChangesAsync();
        Assert.True((await Service(leaderId).GetCurrentGroupAsync(classId))!.CanStart);
    }

    private int AddStudent(string name)
    {
        var user = TestHelpers.AddUser(db, "start-" + name, "abc12345", UserRole.Student);
        db.Students.Add(new Student { UserId = user.Id, StudentCode = "START-" + user.Id }); db.SaveChanges(); return user.Id;
    }
    private StudentClassService Service(int id)
    {
        var caller = new StartCaller(id);
        return new StudentClassService(db, caller, new ClassViewAccess(db, caller), clock);
    }
}
