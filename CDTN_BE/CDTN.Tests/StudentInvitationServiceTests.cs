using CDTN.BLL.Common;
using CDTN.BLL.Students;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.Tests;

file sealed class StudentCaller(int id) : ICurrentUser
{
    public bool IsAuthenticated => true;
    public int UserId => id;
    public UserRole Role => UserRole.Student;
}

public sealed class StudentInvitationServiceTests
{
    private readonly AppDbContext db = TestHelpers.NewDb();
    private readonly FakeClock clock = new(new DateTime(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc));
    private readonly int classId, groupId, leaderId, candidateId, secondCandidateId;

    public StudentInvitationServiceTests()
    {
        var admin = TestHelpers.AddUser(db, "inv-admin", "abc12345", UserRole.Admin);
        leaderId = AddStudent("leader");
        candidateId = AddStudent("candidate");
        secondCandidateId = AddStudent("candidate2");
        var lecturer = TestHelpers.AddUser(db, "inv-lecturer", "abc12345", UserRole.Lecturer);
        db.Lecturers.Add(new Lecturer { UserId = lecturer.Id, LecturerCode = "INV-L" });
        var cls = new TopicClass
        {
            Code = "INV-CLASS", Name = "Lớp lời mời", Semester = "1", AcademicYear = "2026",
            Status = ClassStatus.Open, MainLecturerId = lecturer.Id, CreatedById = admin.Id,
            MinGroupSize = 2, MaxGroupSize = 3,
            RegistrationStart = clock.UtcNow.AddDays(-10), RegistrationEnd = clock.UtcNow.AddDays(-1)
        };
        db.TopicClasses.Add(cls);
        db.SaveChanges();
        classId = cls.Id;
        foreach (var id in new[] { leaderId, candidateId, secondCandidateId })
            db.ClassStudents.Add(new ClassStudent { ClassId = classId, StudentId = id, AddedById = lecturer.Id, AddedAt = clock.UtcNow });
        var lg = new LecturerGroup { ClassId = classId, Name = "Nhóm GV", CreatedById = lecturer.Id };
        db.LecturerGroups.Add(lg);
        db.SaveChanges();
        db.LecturerGroupMembers.Add(new LecturerGroupMember { GroupId = lg.Id, LecturerId = lecturer.Id, Role = LecturerGroupRole.Leader, AssignedById = lecturer.Id, AssignedAt = clock.UtcNow });
        var topic = new Topic
        {
            ClassId = classId, LecturerGroupId = lg.Id, Code = "INV-TOPIC", Title = "Chủ đề lời mời",
            Description = "Mô tả", Objective = "Mục tiêu", SupervisorLecturerId = lecturer.Id,
            MaxMember = 3, Status = TopicStatus.Published, RegistrationStatus = TopicRegistrationStatus.Open,
            CreatedById = lecturer.Id
        };
        db.Topics.Add(topic);
        var sg = new StudentGroup { ClassId = classId, Name = "Nhóm SV", LeaderStudentId = leaderId, Status = StudentGroupStatus.Active };
        db.StudentGroups.Add(sg);
        db.SaveChanges();
        groupId = sg.Id;
        db.StudentGroupMembers.Add(new StudentGroupMember { GroupId = groupId, ClassId = classId, StudentId = leaderId, JoinedAt = clock.UtcNow });
        db.TopicAssignments.Add(new TopicAssignment { ClassId = classId, TopicId = topic.Id, StudentGroupId = groupId, AssignedById = lecturer.Id, AssignedAt = clock.UtcNow, ProgressStatus = ProgressStatus.NotStarted });
        db.SaveChanges();
    }

    [Fact]
    public async Task Leader_can_invite_after_registration_end_and_candidate_can_accept()
    {
        var sent = await Service(leaderId).CreateAsync(classId, new() { StudentId = candidateId });
        var accepted = await Service(candidateId).AcceptAsync(sent.Id);

        Assert.Equal(InvitationStatus.Accepted, accepted.Status);
        Assert.True(await db.StudentGroupMembers.AnyAsync(m => m.GroupId == groupId && m.StudentId == candidateId && m.LeftAt == null));
        Assert.Equal(2, await db.StudentGroupMembers.CountAsync(m => m.GroupId == groupId && m.LeftAt == null));
    }

    [Fact]
    public async Task Accepting_terminal_invitation_returns_invalid_state()
    {
        var sent = await Service(leaderId).CreateAsync(classId, new() { StudentId = candidateId });
        await Service(candidateId).DeclineAsync(sent.Id);

        var error = await Assert.ThrowsAsync<AppException>(() => Service(candidateId).AcceptAsync(sent.Id));
        Assert.Equal(409, error.StatusCode);
        Assert.Equal(ErrorCodes.InvalidState, error.Code);
    }

    [Fact]
    public async Task Pending_invitation_with_existing_membership_returns_already_in_group()
    {
        var sent = await Service(leaderId).CreateAsync(classId, new() { StudentId = candidateId });
        var other = new StudentGroup { ClassId = classId, Name = "Nhóm khác", LeaderStudentId = candidateId };
        db.StudentGroups.Add(other);
        db.SaveChanges();
        db.StudentGroupMembers.Add(new StudentGroupMember { GroupId = other.Id, ClassId = classId, StudentId = candidateId, JoinedAt = clock.UtcNow });
        db.SaveChanges();

        var error = await Assert.ThrowsAsync<AppException>(() => Service(candidateId).AcceptAsync(sent.Id));
        Assert.Equal(ErrorCodes.AlreadyInGroup, error.Code);
    }

    [Fact]
    public async Task Last_slot_is_rechecked_when_accepting()
    {
        var first = await Service(leaderId).CreateAsync(classId, new() { StudentId = candidateId });
        var second = await Service(leaderId).CreateAsync(classId, new() { StudentId = secondCandidateId });
        await Service(candidateId).AcceptAsync(first.Id);
        var topic = await db.Topics.SingleAsync();
        topic.MaxMember = 2;
        await db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<AppException>(() => Service(secondCandidateId).AcceptAsync(second.Id));
        Assert.Equal(ErrorCodes.GroupFull, error.Code);
        Assert.Equal(InvitationStatus.Pending, (await db.StudentGroupInvitations.FindAsync(second.Id))!.Status);
    }

    [Fact]
    public async Task Duplicate_invitation_is_rejected_and_decline_is_terminal()
    {
        var sent = await Service(leaderId).CreateAsync(classId, new() { StudentId = candidateId });
        var duplicate = await Assert.ThrowsAsync<AppException>(() =>
            Service(leaderId).CreateAsync(classId, new() { StudentId = candidateId }));
        Assert.Equal(409, duplicate.StatusCode);

        await Service(candidateId).DeclineAsync(sent.Id);
        var repeated = await Assert.ThrowsAsync<AppException>(() => Service(candidateId).DeclineAsync(sent.Id));
        Assert.Equal(ErrorCodes.InvalidState, repeated.Code);
    }

    [Fact]
    public async Task Closed_class_rejects_new_invitation()
    {
        (await db.TopicClasses.FindAsync(classId))!.Status = ClassStatus.Closed;
        await db.SaveChangesAsync();
        var error = await Assert.ThrowsAsync<AppException>(() =>
            Service(leaderId).CreateAsync(classId, new() { StudentId = candidateId }));
        Assert.Equal(ErrorCodes.InvalidState, error.Code);
    }

    [Fact]
    public async Task Locked_class_blocks_send_and_accept_but_allows_cancel_and_decline()
    {
        var cancelInvitation = await Service(leaderId).CreateAsync(classId, new() { StudentId = candidateId });
        var declineInvitation = await Service(leaderId).CreateAsync(classId, new() { StudentId = secondCandidateId });
        (await db.TopicClasses.FindAsync(classId))!.Status = ClassStatus.Locked;
        await db.SaveChangesAsync();

        Assert.Equal(ErrorCodes.InvalidState, (await Assert.ThrowsAsync<AppException>(() =>
            Service(leaderId).CreateAsync(classId, new() { StudentId = secondCandidateId }))).Code);
        Assert.Equal(ErrorCodes.InvalidState, (await Assert.ThrowsAsync<AppException>(() =>
            Service(candidateId).AcceptAsync(cancelInvitation.Id))).Code);
        Assert.Equal(InvitationStatus.Cancelled,
            (await Service(leaderId).CancelAsync(classId, cancelInvitation.Id)).Status);
        Assert.Equal(InvitationStatus.Declined,
            (await Service(secondCandidateId).DeclineAsync(declineInvitation.Id)).Status);
    }

    [Fact]
    public async Task Leader_can_cancel_pending_invitation_but_non_leader_cannot()
    {
        var sent = await Service(leaderId).CreateAsync(classId, new() { StudentId = candidateId });
        var forbidden = await Assert.ThrowsAsync<AppException>(() =>
            Service(secondCandidateId).CancelAsync(classId, sent.Id));
        Assert.Equal(404, forbidden.StatusCode);

        var cancelled = await Service(leaderId).CancelAsync(classId, sent.Id);
        Assert.Equal(InvitationStatus.Cancelled, cancelled.Status);
        Assert.NotNull(cancelled.RespondedAt);
    }

    [Fact]
    public async Task Invitation_keeps_original_sender_name_after_leader_transfer_for_pending_and_cancelled()
    {
        var sent = await Service(leaderId).CreateAsync(classId, new() { StudentId = candidateId });
        var originalLeaderName = (await db.Users.FindAsync(leaderId))!.FullName;
        var group = (await db.StudentGroups.FindAsync(groupId))!;
        group.LeaderStudentId = secondCandidateId;
        db.StudentGroupMembers.Add(new StudentGroupMember
        {
            GroupId = groupId, ClassId = classId, StudentId = secondCandidateId, JoinedAt = clock.UtcNow
        });
        await db.SaveChangesAsync();

        var pending = (await Service(secondCandidateId).ListOutgoingAsync(classId, new())).Items.Single(x => x.Id == sent.Id);
        Assert.Equal(leaderId, pending.InvitedById);
        Assert.Equal(originalLeaderName, pending.InvitedByName);
        Assert.Equal(secondCandidateId, (await db.StudentGroups.FindAsync(groupId))!.LeaderStudentId);

        var cancelled = await Service(secondCandidateId).CancelAsync(classId, sent.Id);
        Assert.Equal(InvitationStatus.Cancelled, cancelled.Status);
        Assert.Equal(leaderId, cancelled.InvitedById);
        Assert.Equal(originalLeaderName, cancelled.InvitedByName);
    }

    private int AddStudent(string name)
    {
        var user = TestHelpers.AddUser(db, "inv-" + name, "abc12345", UserRole.Student);
        db.Students.Add(new Student { UserId = user.Id, StudentCode = "INV-" + user.Id });
        db.SaveChanges();
        return user.Id;
    }

    private StudentInvitationService Service(int studentId) => new(db, new StudentCaller(studentId), clock);
}
