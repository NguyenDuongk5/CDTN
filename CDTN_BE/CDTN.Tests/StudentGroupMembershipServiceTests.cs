using CDTN.BLL.Common;
using CDTN.BLL.Students;
using CDTN.BLL.Teaching;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.Tests;

file sealed class MembershipCaller(int id) : ICurrentUser
{
    public bool IsAuthenticated => true;
    public int UserId => id;
    public UserRole Role => UserRole.Student;
}

public sealed class StudentGroupMembershipServiceTests
{
    private readonly AppDbContext db = TestHelpers.NewDb();
    private readonly FakeClock clock = new(new DateTime(2026, 11, 19, 8, 0, 0, DateTimeKind.Utc));
    private readonly int classId, groupId, leaderId, memberId, assignmentId;

    public StudentGroupMembershipServiceTests()
    {
        var admin = TestHelpers.AddUser(db, "membership-admin", "abc12345", UserRole.Admin);
        var lecturer = TestHelpers.AddUser(db, "membership-lecturer", "abc12345", UserRole.Lecturer);
        db.Lecturers.Add(new Lecturer { UserId = lecturer.Id, LecturerCode = "MEM-L" });
        leaderId = AddStudent("leader");
        memberId = AddStudent("member");
        var cls = new TopicClass
        {
            Code = "MEM-C", Name = "Lop membership", Semester = "1", AcademicYear = "2026",
            Status = ClassStatus.Open, MainLecturerId = lecturer.Id, CreatedById = admin.Id,
            MinGroupSize = 2, MaxGroupSize = 3,
            RegistrationStart = clock.UtcNow.AddDays(-10), RegistrationEnd = clock.UtcNow.AddDays(-1)
        };
        db.TopicClasses.Add(cls); db.SaveChanges(); classId = cls.Id;
        foreach (var id in new[] { leaderId, memberId })
            db.ClassStudents.Add(new ClassStudent
                { ClassId = classId, StudentId = id, AddedById = admin.Id, AddedAt = clock.UtcNow });
        var lg = new LecturerGroup { ClassId = classId, Name = "GV", CreatedById = lecturer.Id };
        db.LecturerGroups.Add(lg); db.SaveChanges();
        var topic = new Topic
        {
            ClassId = classId, LecturerGroupId = lg.Id, Code = "MEM-T", Title = "Chu de",
            Description = "d", Objective = "o", SupervisorLecturerId = lecturer.Id,
            MaxMember = 3, RegistrationStatus = TopicRegistrationStatus.Open,
            Status = TopicStatus.Published, CreatedById = lecturer.Id
        };
        db.Topics.Add(topic);
        var group = new StudentGroup
            { ClassId = classId, Name = "Nhom", LeaderStudentId = leaderId };
        db.StudentGroups.Add(group); db.SaveChanges(); groupId = group.Id;
        db.StudentGroupMembers.AddRange(
            new StudentGroupMember { GroupId = groupId, ClassId = classId, StudentId = leaderId, JoinedAt = clock.UtcNow },
            new StudentGroupMember { GroupId = groupId, ClassId = classId, StudentId = memberId, JoinedAt = clock.UtcNow });
        var request = new TopicRequest
        {
            ClassId = classId, StudentGroupId = groupId, LecturerGroupId = lg.Id,
            TopicId = topic.Id, Type = RequestType.Register, SubmittedById = leaderId,
            Status = RequestStatus.Approved
        };
        db.TopicRequests.Add(request); db.SaveChanges();
        var assignment = new TopicAssignment
        {
            ClassId = classId, TopicId = topic.Id, StudentGroupId = groupId,
            RequestId = request.Id, AssignedById = lecturer.Id, AssignedAt = clock.UtcNow,
            ProgressStatus = ProgressStatus.NotStarted, ReservationExpiresAt = clock.UtcNow.AddDays(1)
        };
        db.TopicAssignments.Add(assignment); db.SaveChanges(); assignmentId = assignment.Id;
    }

    [Fact]
    public async Task Member_leaves_and_can_be_invited_back_to_same_group()
    {
        var before = await Service(memberId).GetCurrentGroupAsync(classId);
        Assert.True(before!.CanLeave);
        Assert.False(before.CanTransferLeader);

        var left = await Service(memberId).LeaveCurrentGroupAsync(classId);
        Assert.Equal(1, left.ActiveMemberCount);
        Assert.True(left.IsAwaitingMembers);
        Assert.False(left.CanStart);
        var old = await db.StudentGroupMembers.SingleAsync(m => m.StudentId == memberId);
        Assert.Equal(MemberLeaveReason.Left, old.LeaveReason);
        Assert.NotNull(old.LeftAt);
        Assert.Single(db.AuditLogs, a => a.Action == "STUDENT_GROUP_MEMBER_LEFT");

        var invitation = await Invitations(leaderId).CreateAsync(classId,
            new CreateStudentInvitationRequest { StudentId = memberId });
        await Invitations(memberId).AcceptAsync(invitation.Id);
        var history = await db.StudentGroupMembers.Where(m => m.GroupId == groupId && m.StudentId == memberId).ToListAsync();
        Assert.Equal(2, history.Count);
        Assert.Single(history, m => m.LeftAt == null);
    }

    [Fact]
    public async Task Leader_must_transfer_before_leaving()
    {
        var error = await Assert.ThrowsAsync<AppException>(() => Service(leaderId).LeaveCurrentGroupAsync(classId));
        Assert.Equal(ErrorCodes.LeaderTransferRequired, error.Code);
        Assert.Null((await db.StudentGroupMembers.SingleAsync(m => m.StudentId == leaderId)).LeftAt);
    }

    [Fact]
    public async Task Transfer_changes_permissions_and_preserves_history_fields()
    {
        var request = await db.TopicRequests.SingleAsync();
        var originalSubmitter = request.SubmittedById;
        var result = await Service(leaderId).TransferCurrentGroupLeaderAsync(classId,
            new TransferStudentGroupLeaderRequest { NewLeaderStudentId = memberId });
        Assert.True(result.Changed);
        Assert.Equal(memberId, (await db.StudentGroups.FindAsync(groupId))!.LeaderStudentId);
        Assert.Equal(originalSubmitter, (await db.TopicRequests.SingleAsync()).SubmittedById);
        Assert.Single(db.AuditLogs.Where(a => a.Action == "STUDENT_GROUP_LEADER_TRANSFERRED"));
        Assert.Equal(2, db.Notifications.Count(n => n.Type == "GROUP_LEADER_CHANGED"));
        Assert.False((await Service(leaderId).GetCurrentGroupAsync(classId))!.IsLeader);
        Assert.True((await Service(memberId).GetCurrentGroupAsync(classId))!.CanTransferLeader);
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() =>
            Service(leaderId).TransferCurrentGroupLeaderAsync(classId,
                new TransferStudentGroupLeaderRequest { NewLeaderStudentId = memberId }))).StatusCode);
    }

    [Fact]
    public async Task Transfer_to_self_is_idempotent_without_side_effects()
    {
        var result = await Service(leaderId).TransferCurrentGroupLeaderAsync(classId,
            new TransferStudentGroupLeaderRequest { NewLeaderStudentId = leaderId });
        Assert.False(result.Changed);
        Assert.Empty(db.AuditLogs.Where(a => a.Action == "STUDENT_GROUP_LEADER_TRANSFERRED"));
        Assert.Empty(db.Notifications.Where(n => n.Type == "GROUP_LEADER_CHANGED"));
    }

    [Fact]
    public async Task Deadline_blocks_capabilities_leave_and_transfer()
    {
        (await db.TopicAssignments.FindAsync(assignmentId))!.ReservationExpiresAt = clock.UtcNow;
        await db.SaveChangesAsync();
        var leader = await Service(leaderId).GetCurrentGroupAsync(classId);
        var member = await Service(memberId).GetCurrentGroupAsync(classId);
        Assert.False(leader!.CanTransferLeader);
        Assert.False(member!.CanLeave);
        Assert.Equal(ErrorCodes.ReservationExpired,
            (await Assert.ThrowsAsync<AppException>(() => Service(memberId).LeaveCurrentGroupAsync(classId))).Code);
        Assert.Equal(ErrorCodes.ReservationExpired,
            (await Assert.ThrowsAsync<AppException>(() => Service(leaderId).TransferCurrentGroupLeaderAsync(classId,
                new TransferStudentGroupLeaderRequest { NewLeaderStudentId = memberId }))).Code);
    }

    [Fact]
    public async Task Legacy_group_without_active_leader_membership_is_rejected()
    {
        (await db.StudentGroupMembers.SingleAsync(m => m.StudentId == leaderId)).LeftAt = clock.UtcNow;
        await db.SaveChangesAsync();
        var error = await Assert.ThrowsAsync<AppException>(() =>
            Service(memberId).LeaveCurrentGroupAsync(classId));
        Assert.Equal(ErrorCodes.InvalidState, error.Code);
    }

    [Fact]
    public async Task Locked_class_allows_leave_and_transfer_but_not_start()
    {
        (await db.TopicClasses.FindAsync(classId))!.Status = ClassStatus.Locked;
        await db.SaveChangesAsync();

        var leader = await Service(leaderId).GetCurrentGroupAsync(classId);
        var member = await Service(memberId).GetCurrentGroupAsync(classId);
        Assert.False(leader!.CanStart);
        Assert.True(leader.CanTransferLeader);
        Assert.True(member!.CanLeave);

        var startError = await Assert.ThrowsAsync<AppException>(() => Service(leaderId).StartCurrentGroupAsync(classId));
        Assert.Equal(ErrorCodes.InvalidState, startError.Code);
        Assert.True((await Service(leaderId).TransferCurrentGroupLeaderAsync(classId,
            new TransferStudentGroupLeaderRequest { NewLeaderStudentId = memberId })).Changed);
        await Service(leaderId).LeaveCurrentGroupAsync(classId);
    }

    [Fact]
    public async Task Student_reads_own_group_progress_when_class_closed_but_removed_student_cannot()
    {
        var lecturerId = await db.Users.Where(u => u.Role == UserRole.Lecturer).Select(u => u.Id).SingleAsync();
        (await db.TopicAssignments.FindAsync(assignmentId))!.ProgressStatus = ProgressStatus.InProgress;
        (await db.TopicClasses.FindAsync(classId))!.Status = ClassStatus.Closed;
        db.ProgressUpdates.AddRange(
            new ProgressUpdate { AssignmentId = assignmentId, Status = ProgressStatus.InProgress,
                Content = "Cũ", CreatedById = lecturerId, CreatedAt = clock.UtcNow.AddMinutes(-1) },
            new ProgressUpdate { AssignmentId = assignmentId, Status = ProgressStatus.Suspended,
                Content = "Mới", CreatedById = lecturerId, CreatedAt = clock.UtcNow });
        await db.SaveChangesAsync();

        var page = await Service(memberId).ListCurrentGroupProgressAsync(classId,
            new StudentProgressListQuery { Page = 1, PageSize = 1 });
        Assert.Equal(2, page.Total);
        Assert.Equal("Mới", Assert.Single(page.Items).Content);

        (await db.ClassStudents.SingleAsync(x => x.ClassId == classId && x.StudentId == memberId)).RemovedAt = clock.UtcNow;
        await db.SaveChangesAsync();
        var denied = await Assert.ThrowsAsync<AppException>(() => Service(memberId)
            .ListCurrentGroupProgressAsync(classId, new StudentProgressListQuery()));
        Assert.Equal(404, denied.StatusCode);
    }

    private int AddStudent(string name)
    {
        var user = TestHelpers.AddUser(db, "membership-" + name, "abc12345", UserRole.Student);
        db.Students.Add(new Student { UserId = user.Id, StudentCode = "MEM-" + user.Id });
        db.SaveChanges(); return user.Id;
    }

    private StudentClassService Service(int id)
    {
        var caller = new MembershipCaller(id);
        return new StudentClassService(db, caller, new ClassViewAccess(db, caller), clock);
    }

    private StudentInvitationService Invitations(int id) =>
        new(db, new MembershipCaller(id), clock);
}
