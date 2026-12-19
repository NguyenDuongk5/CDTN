using CDTN.BLL.Common;
using CDTN.BLL.Students;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.Tests;

file sealed class StudentScopeUser(int id) : ICurrentUser
{
    public bool IsAuthenticated => true;
    public int UserId => id;
    public UserRole Role => UserRole.Student;
}

public sealed class StudentTopicCatalogTests
{
    private readonly AppDbContext db = TestHelpers.NewDb();
    private readonly int adminId;
    private readonly int studentId;
    private readonly int removedId;
    private readonly int sameFacultyId;
    private readonly int lecturerId;
    private readonly int inactiveLecturerId;
    private readonly TopicClass visibleClass;
    private readonly TopicClass otherClass;
    private readonly LecturerGroup activeGroup;
    private readonly LecturerGroup inactiveGroup;
    private readonly LecturerGroup otherGroup;
    private readonly Topic publishedLocked;
    private readonly Topic draft;
    private readonly Topic hidden;

    public StudentTopicCatalogTests()
    {
        var faculty = new Faculty { Code = "F5A", Name = "Faculty 5A" };
        db.Faculties.Add(faculty); db.SaveChanges();
        adminId = AddUser("admin-5a", UserRole.Admin, faculty.Id);
        lecturerId = AddLecturer("lecturer-5a", faculty.Id);
        inactiveLecturerId = AddLecturer("inactive-lecturer-5a", faculty.Id);
        db.Users.Find(inactiveLecturerId)!.IsActive = false;
        studentId = AddStudent("student-5a", faculty.Id);
        removedId = AddStudent("removed-5a", faculty.Id);
        sameFacultyId = AddStudent("same-faculty-5a", faculty.Id);

        visibleClass = NewClass("VISIBLE-5A", faculty.Id);
        otherClass = NewClass("OTHER-5A", faculty.Id);
        db.TopicClasses.AddRange(visibleClass, otherClass); db.SaveChanges();
        db.ClassStudents.AddRange(
            new ClassStudent { ClassId = visibleClass.Id, StudentId = studentId, AddedById = adminId, AddedAt = DateTime.UtcNow },
            new ClassStudent { ClassId = visibleClass.Id, StudentId = removedId, AddedById = adminId, AddedAt = DateTime.UtcNow.AddDays(-1), RemovedAt = DateTime.UtcNow, RemovedById = adminId });

        activeGroup = NewGroup(visibleClass.Id, "Active", true);
        inactiveGroup = NewGroup(visibleClass.Id, "Inactive", false);
        otherGroup = NewGroup(otherClass.Id, "Other", true);
        db.LecturerGroups.AddRange(activeGroup, inactiveGroup, otherGroup); db.SaveChanges();
        db.LecturerGroupMembers.AddRange(
            new LecturerGroupMember { GroupId = activeGroup.Id, LecturerId = lecturerId,
                Role = LecturerGroupRole.Leader, AssignedById = lecturerId, AssignedAt = DateTime.UtcNow },
            new LecturerGroupMember { GroupId = activeGroup.Id, LecturerId = inactiveLecturerId,
                Role = LecturerGroupRole.Support, AssignedById = lecturerId, AssignedAt = DateTime.UtcNow });
        db.SaveChanges();

        publishedLocked = NewTopic(visibleClass.Id, activeGroup.Id, "PUB-LOCK", TopicStatus.Published, TopicRegistrationStatus.Locked);
        draft = NewTopic(visibleClass.Id, activeGroup.Id, "DRAFT", TopicStatus.Draft, TopicRegistrationStatus.Open);
        hidden = NewTopic(visibleClass.Id, activeGroup.Id, "HIDDEN", TopicStatus.Hidden, TopicRegistrationStatus.Open);
        db.Topics.AddRange(publishedLocked, draft, hidden,
            NewTopic(visibleClass.Id, inactiveGroup.Id, "INACTIVE", TopicStatus.Published, TopicRegistrationStatus.Open),
            NewTopic(otherClass.Id, otherGroup.Id, "OTHER", TopicStatus.Published, TopicRegistrationStatus.Open));
        db.SaveChanges();
    }

    [Fact]
    public async Task Lists_only_active_groups_and_filters_before_paging()
    {
        var page = await Service(studentId).ListLecturerGroupsAsync(visibleClass.Id,
            new StudentLecturerGroupListQuery { Page = 1, PageSize = 1 });
        var item = Assert.Single(page.Items);
        Assert.Equal(1, page.Total);
        Assert.Equal(activeGroup.Id, item.Id);
        Assert.Equal(1, item.PublishedTopicCount);
        var lecturer = Assert.Single(item.Lecturers);
        Assert.Equal(lecturerId, lecturer.LecturerId);
        Assert.Equal(LecturerGroupRole.Leader, lecturer.Role);
    }

    [Fact]
    public async Task Topic_detail_returns_only_current_assignment_group_and_active_members()
    {
        var memberId = AddStudent("member-5m3", visibleClass.FacultyId!.Value);
        db.ClassStudents.Add(new ClassStudent { ClassId = visibleClass.Id, StudentId = memberId,
            AddedById = adminId, AddedAt = DateTime.UtcNow });
        var oldGroup = new StudentGroup { ClassId = visibleClass.Id, Name = "Old group",
            LeaderStudentId = removedId, Status = StudentGroupStatus.Disbanded, DisbandedAt = DateTime.UtcNow };
        var currentGroup = new StudentGroup { ClassId = visibleClass.Id, Name = "Current group",
            LeaderStudentId = studentId, Status = StudentGroupStatus.Active };
        db.StudentGroups.AddRange(oldGroup, currentGroup); db.SaveChanges();
        db.StudentGroupMembers.AddRange(
            new StudentGroupMember { GroupId = oldGroup.Id, ClassId = visibleClass.Id,
                StudentId = removedId, JoinedAt = DateTime.UtcNow.AddDays(-2), LeftAt = DateTime.UtcNow.AddDays(-1) },
            new StudentGroupMember { GroupId = currentGroup.Id, ClassId = visibleClass.Id,
                StudentId = studentId, JoinedAt = DateTime.UtcNow.AddMinutes(-2) },
            new StudentGroupMember { GroupId = currentGroup.Id, ClassId = visibleClass.Id,
                StudentId = memberId, JoinedAt = DateTime.UtcNow.AddMinutes(-1) });
        var oldRequest = new TopicRequest { ClassId = visibleClass.Id, LecturerGroupId = activeGroup.Id,
            StudentGroupId = oldGroup.Id, TopicId = publishedLocked.Id, Type = RequestType.Register,
            SubmittedById = removedId, Status = RequestStatus.Approved };
        var currentRequest = new TopicRequest { ClassId = visibleClass.Id, LecturerGroupId = activeGroup.Id,
            StudentGroupId = currentGroup.Id, TopicId = publishedLocked.Id, Type = RequestType.Register,
            SubmittedById = studentId, Status = RequestStatus.Approved };
        db.TopicRequests.AddRange(oldRequest, currentRequest); db.SaveChanges();
        db.TopicAssignments.AddRange(
            new TopicAssignment { ClassId = visibleClass.Id, TopicId = publishedLocked.Id,
                StudentGroupId = oldGroup.Id, RequestId = oldRequest.Id, AssignedById = lecturerId,
                AssignedAt = DateTime.UtcNow.AddDays(-2), ProgressStatus = ProgressStatus.NotStarted,
                UnassignedAt = DateTime.UtcNow.AddDays(-1), UnassignReason = "Released" },
            new TopicAssignment { ClassId = visibleClass.Id, TopicId = publishedLocked.Id,
                StudentGroupId = currentGroup.Id, RequestId = currentRequest.Id, AssignedById = lecturerId,
                AssignedAt = DateTime.UtcNow, ProgressStatus = ProgressStatus.Suspended });
        db.SaveChanges();

        var topic = await Service(studentId).GetTopicAsync(visibleClass.Id, activeGroup.Id, publishedLocked.Id);

        Assert.NotNull(topic.CurrentAssignment);
        Assert.Equal(currentGroup.Id, topic.CurrentAssignment.StudentGroupId);
        Assert.Equal("Current group", topic.CurrentAssignment.StudentGroupName);
        Assert.Equal(ProgressStatus.Suspended, topic.CurrentAssignment.ProgressStatus);
        Assert.Equal(2, topic.CurrentAssignment.Members.Count);
        Assert.True(topic.CurrentAssignment.Members.Single(x => x.StudentId == studentId).IsLeader);
        Assert.DoesNotContain(topic.CurrentAssignment.Members, x => x.StudentId == removedId);
    }

    [Fact]
    public async Task Lists_only_published_topics_but_keeps_locked_and_nullable_legacy_fields()
    {
        var page = await Service(studentId).ListTopicsAsync(visibleClass.Id, activeGroup.Id,
            new StudentTopicListQuery { Page = 1, PageSize = 1 });
        var topic = Assert.Single(page.Items);
        Assert.Equal(1, page.Total);
        Assert.Equal(publishedLocked.Id, topic.Id);
        Assert.Equal(TopicStatus.Published, topic.Status);
        Assert.Equal(TopicRegistrationStatus.Locked, topic.RegistrationStatus);
        Assert.Equal(lecturerId, topic.SupervisorLecturerId);
        Assert.False(topic.RequiresCompletion);
        Assert.DoesNotContain(page.Items, t => t.Id == draft.Id || t.Id == hidden.Id);
    }

    [Fact]
    public async Task Detail_requires_visible_class_and_exact_active_group_topic_chain()
    {
        Assert.Equal(publishedLocked.Id,
            (await Service(studentId).GetTopicAsync(visibleClass.Id, activeGroup.Id, publishedLocked.Id)).Id);
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() =>
            Service(studentId).GetTopicAsync(visibleClass.Id, otherGroup.Id, publishedLocked.Id))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() =>
            Service(studentId).GetTopicAsync(otherClass.Id, activeGroup.Id, publishedLocked.Id))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() =>
            Service(studentId).GetTopicAsync(visibleClass.Id, activeGroup.Id, draft.Id))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() =>
            Service(studentId).ListTopicsAsync(visibleClass.Id, inactiveGroup.Id, new StudentTopicListQuery()))).StatusCode);
    }

    [Fact]
    public async Task Removed_and_same_faculty_students_are_not_granted_access()
    {
        foreach (var id in new[] { removedId, sameFacultyId })
        {
            Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() =>
                Service(id).ListLecturerGroupsAsync(visibleClass.Id, new StudentLecturerGroupListQuery()))).StatusCode);
            Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() =>
                Service(id).GetTopicAsync(visibleClass.Id, activeGroup.Id, publishedLocked.Id))).StatusCode);
        }
    }

    [Fact]
    public async Task Current_group_returns_only_active_members_and_marks_leader()
    {
        var memberId = AddStudent("member-5c", visibleClass.FacultyId!.Value);
        db.ClassStudents.Add(new ClassStudent
        {
            ClassId = visibleClass.Id, StudentId = memberId, AddedById = adminId, AddedAt = DateTime.UtcNow
        });
        db.SaveChanges();
        var group = new StudentGroup
        {
            ClassId = visibleClass.Id, Name = "Group 5C", LeaderStudentId = studentId,
            Status = StudentGroupStatus.Active
        };
        db.StudentGroups.Add(group); db.SaveChanges();
        db.StudentGroupMembers.AddRange(
            new StudentGroupMember
            {
                GroupId = group.Id, ClassId = visibleClass.Id, StudentId = studentId,
                JoinedAt = DateTime.UtcNow.AddMinutes(-2)
            },
            new StudentGroupMember
            {
                GroupId = group.Id, ClassId = visibleClass.Id, StudentId = memberId,
                JoinedAt = DateTime.UtcNow.AddMinutes(-1)
            },
            new StudentGroupMember
            {
                GroupId = group.Id, ClassId = visibleClass.Id, StudentId = removedId,
                JoinedAt = DateTime.UtcNow.AddDays(-1), LeftAt = DateTime.UtcNow,
                LeaveReason = MemberLeaveReason.Left
            });
        db.SaveChanges();

        var result = await Service(studentId).GetCurrentGroupAsync(visibleClass.Id);

        Assert.NotNull(result);
        Assert.Equal(group.Id, result.Id);
        Assert.True(result.IsLeader);
        Assert.Equal(2, result.Members.Count);
        Assert.True(result.Members[0].IsLeader);
        Assert.DoesNotContain(result.Members, m => m.StudentId == removedId);
    }

    [Fact]
    public async Task Current_group_returns_null_when_authorized_student_has_no_group()
    {
        Assert.Null(await Service(studentId).GetCurrentGroupAsync(visibleClass.Id));
    }

    [Fact]
    public async Task Current_group_hides_class_from_removed_or_same_faculty_student()
    {
        foreach (var id in new[] { removedId, sameFacultyId })
            Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() =>
                Service(id).GetCurrentGroupAsync(visibleClass.Id))).StatusCode);
    }

    [Fact]
    public async Task Student_can_submit_register_and_proposal_without_creating_group()
    {
        var openTopic = NewTopic(visibleClass.Id, activeGroup.Id, "OPEN-5E2", TopicStatus.Published, TopicRegistrationStatus.Open);
        db.Topics.Add(openTopic); db.SaveChanges();

        var register = await Service(studentId).SubmitRegistrationAsync(visibleClass.Id, activeGroup.Id, openTopic.Id,
            new SubmitTopicRegistrationRequest { StudentNote = "  Xin đăng ký  " });
        var proposal = await Service(studentId).SubmitProposalAsync(visibleClass.Id, activeGroup.Id,
            new SubmitTopicProposalRequest
            {
                Title = "  Đề xuất mới  ", Description = "  Mô tả  ", Objective = "  Mục tiêu  ",
                Difficulty = TopicDifficulty.Medium
            });

        Assert.Equal((RequestType.Register, RequestStatus.Pending, (int?)null),
            (register.Type, register.Status, register.StudentGroupId));
        Assert.Equal((RequestType.Proposal, RequestStatus.Pending, (int?)null),
            (proposal.Type, proposal.Status, proposal.StudentGroupId));
        Assert.Equal(2, await db.TopicRequests.CountAsync());
        Assert.Empty(db.StudentGroups);
        Assert.Empty(db.TopicAssignments);
        Assert.All(await db.TopicRequests.ToListAsync(), r => Assert.Equal(studentId, r.SubmittedById));
        Assert.Equal("Mục tiêu", (await db.TopicRequests.SingleAsync(r => r.Type == RequestType.Proposal)).ProposedObjective);
    }

    [Fact]
    public async Task Duplicate_pending_register_and_same_title_proposal_are_rejected()
    {
        var openTopic = NewTopic(visibleClass.Id, activeGroup.Id, "DUP-5E2", TopicStatus.Published, TopicRegistrationStatus.Open);
        db.Topics.Add(openTopic); db.SaveChanges();
        await Service(studentId).SubmitRegistrationAsync(visibleClass.Id, activeGroup.Id, openTopic.Id, new());
        await Service(studentId).SubmitProposalAsync(visibleClass.Id, activeGroup.Id,
            new SubmitTopicProposalRequest { Title = "Trùng", Description = "Mô tả", Objective = "Mục tiêu" });

        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => Service(studentId)
            .SubmitRegistrationAsync(visibleClass.Id, activeGroup.Id, openTopic.Id, new()))).StatusCode);
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => Service(studentId)
            .SubmitProposalAsync(visibleClass.Id, activeGroup.Id,
                new SubmitTopicProposalRequest { Title = " Trùng ", Description = "Khác", Objective = "Khác" }))).StatusCode);
        Assert.Equal(2, await db.TopicRequests.CountAsync());
    }

    [Fact]
    public async Task Submission_enforces_scope_window_and_active_assignment()
    {
        var openTopic = NewTopic(visibleClass.Id, activeGroup.Id, "HELD-5E2", TopicStatus.Published, TopicRegistrationStatus.Open);
        db.Topics.Add(openTopic); db.SaveChanges();

        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => Service(sameFacultyId)
            .SubmitRegistrationAsync(visibleClass.Id, activeGroup.Id, openTopic.Id, new()))).StatusCode);

        var oldRequest = new TopicRequest
        {
            ClassId = visibleClass.Id, LecturerGroupId = activeGroup.Id, Type = RequestType.Register,
            TopicId = openTopic.Id, SubmittedById = removedId, Status = RequestStatus.Approved
        };
        db.TopicRequests.Add(oldRequest); db.SaveChanges();
        var holder = new StudentGroup
        {
            ClassId = visibleClass.Id, Name = "Holder 5E2", LeaderStudentId = removedId,
            Status = StudentGroupStatus.Active
        };
        db.StudentGroups.Add(holder); db.SaveChanges();
        oldRequest.StudentGroupId = holder.Id; db.SaveChanges();
        db.TopicAssignments.Add(new TopicAssignment
        {
            ClassId = visibleClass.Id, TopicId = openTopic.Id, StudentGroupId = holder.Id,
            RequestId = oldRequest.Id, AssignedById = lecturerId, AssignedAt = DateTime.UtcNow,
            ProgressStatus = ProgressStatus.NotStarted
        });
        db.SaveChanges();
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => Service(studentId)
            .SubmitRegistrationAsync(visibleClass.Id, activeGroup.Id, openTopic.Id, new()))).StatusCode);

        db.TopicAssignments.RemoveRange(db.TopicAssignments); db.SaveChanges();
        visibleClass.RegistrationEnd = DateTime.UtcNow.AddMinutes(-1); db.SaveChanges();
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => Service(studentId)
            .SubmitProposalAsync(visibleClass.Id, activeGroup.Id,
                new SubmitTopicProposalRequest { Title = "Hết hạn", Description = "Mô tả", Objective = "Mục tiêu" }))).StatusCode);
    }

    [Fact]
    public async Task Student_with_active_group_cannot_submit_a_new_request()
    {
        var group = new StudentGroup
        {
            ClassId = visibleClass.Id, Name = "Existing 5E2", LeaderStudentId = studentId,
            Status = StudentGroupStatus.Active
        };
        db.StudentGroups.Add(group); db.SaveChanges();
        db.StudentGroupMembers.Add(new StudentGroupMember
        {
            GroupId = group.Id, ClassId = visibleClass.Id, StudentId = studentId, JoinedAt = DateTime.UtcNow
        });
        db.SaveChanges();

        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => Service(studentId)
            .SubmitProposalAsync(visibleClass.Id, activeGroup.Id,
                new SubmitTopicProposalRequest { Title = "Không hợp lệ", Description = "Mô tả", Objective = "Mục tiêu" }))).StatusCode);
        Assert.Empty(db.TopicRequests);
    }

    [Fact]
    public async Task Request_history_returns_empty_for_authorized_student_without_requests()
    {
        visibleClass.Status = ClassStatus.Closed;
        db.SaveChanges();

        var result = await Service(studentId).ListRequestsAsync(visibleClass.Id,
            new StudentRequestListQuery { Page = 1, PageSize = 10 });

        Assert.Empty(result.Items);
        Assert.Equal(0, result.Total);
    }

    [Fact]
    public async Task Request_history_supports_null_group_legacy_proposal_and_stable_paging()
    {
        var first = new TopicRequest
        {
            ClassId = visibleClass.Id, LecturerGroupId = activeGroup.Id, Type = RequestType.Register,
            TopicId = publishedLocked.Id, SubmittedById = studentId, Status = RequestStatus.Pending,
            CreatedAt = DateTime.UtcNow.AddMinutes(-2)
        };
        var second = new TopicRequest
        {
            ClassId = visibleClass.Id, LecturerGroupId = activeGroup.Id, Type = RequestType.Proposal,
            ProposedTitle = "Legacy proposal", ProposedDescription = "Legacy description", ProposedObjective = null,
            SubmittedById = studentId, Status = RequestStatus.Rejected, ClosedReason = RequestClosedReason.Reviewed,
            ReviewNote = "Chưa phù hợp.", ClosedAt = DateTime.UtcNow, CreatedAt = DateTime.UtcNow.AddMinutes(-1)
        };
        db.TopicRequests.AddRange(first, second);
        db.SaveChanges();

        var page = await Service(studentId).ListRequestsAsync(visibleClass.Id,
            new StudentRequestListQuery { Page = 1, PageSize = 1 });
        var detail = await Service(studentId).GetRequestAsync(visibleClass.Id, second.Id);

        Assert.Equal(2, page.Total);
        Assert.Equal(second.Id, Assert.Single(page.Items).Id);
        Assert.Null(detail.StudentGroupId);
        Assert.Null(detail.ProposedObjective);
        Assert.Equal(RequestStatus.Rejected, detail.Status);
        Assert.Equal(RequestClosedReason.Reviewed, detail.ClosedReason);
        Assert.Equal("Chưa phù hợp.", detail.ReviewNote);
        Assert.Equal(activeGroup.Name, detail.LecturerGroupName);
    }

    [Fact]
    public async Task Approved_request_returns_actual_group_assignment_progress_and_member_shortage()
    {
        visibleClass.MinGroupSize = 2;
        var group = new StudentGroup
        {
            ClassId = visibleClass.Id, Name = "Reserved group", LeaderStudentId = studentId,
            Status = StudentGroupStatus.Active
        };
        db.StudentGroups.Add(group); db.SaveChanges();
        db.StudentGroupMembers.Add(new StudentGroupMember
        {
            GroupId = group.Id, ClassId = visibleClass.Id, StudentId = studentId, JoinedAt = DateTime.UtcNow
        });
        var request = new TopicRequest
        {
            ClassId = visibleClass.Id, LecturerGroupId = activeGroup.Id, StudentGroupId = group.Id,
            Type = RequestType.Register, TopicId = publishedLocked.Id, SubmittedById = studentId,
            Status = RequestStatus.Approved, ClosedReason = RequestClosedReason.Reviewed, ClosedAt = DateTime.UtcNow
        };
        db.TopicRequests.Add(request); db.SaveChanges();
        var assignment = new TopicAssignment
        {
            ClassId = visibleClass.Id, TopicId = publishedLocked.Id, StudentGroupId = group.Id,
            RequestId = request.Id, AssignedById = lecturerId, AssignedAt = DateTime.UtcNow,
            ProgressStatus = ProgressStatus.NotStarted
        };
        db.TopicAssignments.Add(assignment); db.SaveChanges();

        var result = await Service(studentId).GetRequestAsync(visibleClass.Id, request.Id);

        Assert.Equal(group.Id, result.StudentGroupId);
        Assert.Equal("Reserved group", result.StudentGroupName);
        Assert.Equal(1, result.ActiveMemberCount);
        Assert.Equal(assignment.Id, result.AssignmentId);
        Assert.Equal(ProgressStatus.NotStarted, result.ProgressStatus);
        Assert.True(result.IsAssignmentActive);
        Assert.True(result.IsAwaitingMembers);
        Assert.Null(result.AssignmentReleasedAt);
        Assert.Null(result.AssignmentReleaseReason);

        assignment.UnassignedAt = DateTime.UtcNow;
        assignment.UnassignReason = "Dữ liệu gỡ legacy";
        db.SaveChanges();
        var legacy = await Service(studentId).GetRequestAsync(visibleClass.Id, request.Id);
        Assert.Null(legacy.AssignmentReleasedAt); // UnassignedAt đơn thuần không được coi là thao tác 5H2.
        Assert.Null(legacy.AssignmentReleaseReason);

        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = lecturerId, Action = "TOPIC_RESERVATION_RELEASED", EntityType = "TopicAssignment",
            EntityId = assignment.Id.ToString(), CreatedAt = assignment.UnassignedAt.Value
        });
        db.SaveChanges();
        var released = await Service(studentId).GetRequestAsync(visibleClass.Id, request.Id);
        Assert.Equal(assignment.UnassignedAt, released.AssignmentReleasedAt);
        Assert.Equal("Dữ liệu gỡ legacy", released.AssignmentReleaseReason);
        Assert.Equal(RequestStatus.Approved, released.Status);
        Assert.False(released.IsAssignmentActive);
        Assert.False(released.IsAwaitingMembers);
    }

    [Fact]
    public async Task Request_history_hides_removed_student_and_other_students_requests()
    {
        var otherRequest = new TopicRequest
        {
            ClassId = visibleClass.Id, LecturerGroupId = activeGroup.Id, Type = RequestType.Proposal,
            ProposedTitle = "Private", ProposedDescription = "Private", SubmittedById = removedId,
            Status = RequestStatus.Pending
        };
        db.TopicRequests.Add(otherRequest); db.SaveChanges();

        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() =>
            Service(studentId).GetRequestAsync(visibleClass.Id, otherRequest.Id))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() =>
            Service(removedId).ListRequestsAsync(visibleClass.Id, new StudentRequestListQuery()))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() =>
            Service(removedId).GetRequestAsync(visibleClass.Id, otherRequest.Id))).StatusCode);
    }

    private StudentClassService Service(int id)
    {
        var user = new StudentScopeUser(id);
        return new StudentClassService(db, user, new ClassViewAccess(db, user));
    }

    private int AddUser(string username, UserRole role, int facultyId)
    {
        var user = TestHelpers.AddUser(db, username, "abc12345", role);
        user.FacultyId = facultyId; db.SaveChanges(); return user.Id;
    }

    private int AddLecturer(string username, int facultyId)
    {
        var id = AddUser(username, UserRole.Lecturer, facultyId);
        db.Lecturers.Add(new Lecturer { UserId = id, LecturerCode = username.ToUpperInvariant() }); db.SaveChanges(); return id;
    }

    private int AddStudent(string username, int facultyId)
    {
        var id = AddUser(username, UserRole.Student, facultyId);
        db.Students.Add(new Student { UserId = id, StudentCode = username.ToUpperInvariant() }); db.SaveChanges(); return id;
    }

    private TopicClass NewClass(string code, int facultyId) => new()
    {
        Code = code, Name = code, Semester = "HK1", AcademicYear = "2026", FacultyId = facultyId,
        MainLecturerId = lecturerId, Status = ClassStatus.Open, CreatedById = adminId,
        RegistrationStart = DateTime.UtcNow.AddDays(-1), RegistrationEnd = DateTime.UtcNow.AddDays(10),
        MinGroupSize = 1, MaxGroupSize = 4
    };

    private LecturerGroup NewGroup(int classId, string name, bool active) => new()
        { ClassId = classId, Name = name, IsActive = active, CreatedById = lecturerId };

    private Topic NewTopic(int classId, int groupId, string code, TopicStatus status, TopicRegistrationStatus registration) => new()
    {
        ClassId = classId, LecturerGroupId = groupId, Code = code, Title = code, Description = "Description",
        Objective = "Objective", SupervisorLecturerId = lecturerId, MaxMember = 3,
        RegistrationStatus = registration, Difficulty = TopicDifficulty.Medium, Source = TopicSource.Lecturer,
        Status = status, CreatedById = lecturerId
    };
}
