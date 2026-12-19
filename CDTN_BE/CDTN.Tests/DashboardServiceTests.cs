using CDTN.BLL.Common;
using CDTN.BLL.Dashboard;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;

namespace CDTN.Tests;

file sealed class DashboardUser(int id, UserRole role) : ICurrentUser
{
    public bool IsAuthenticated => true;
    public int UserId => id;
    public UserRole Role => role;
}

public sealed class DashboardServiceTests
{
    private readonly AppDbContext _db = TestHelpers.NewDb();
    private readonly int _admin;
    private readonly int _mainLecturer;
    private readonly int _assignedLecturer;
    private readonly int _outsiderLecturer;
    private readonly int _student;
    private readonly TopicClass _mainClass;
    private readonly TopicClass _assignedClass;
    private readonly TopicClass _hiddenClass;

    public DashboardServiceTests()
    {
        _admin = AddUser("dashboard-admin", UserRole.Admin);
        _mainLecturer = AddLecturer("dashboard-main");
        _assignedLecturer = AddLecturer("dashboard-assigned");
        _outsiderLecturer = AddLecturer("dashboard-outsider");
        _student = AddStudent("dashboard-student");

        _mainClass = AddClass("DASH-MAIN", ClassStatus.Open, _mainLecturer);
        _assignedClass = AddClass("DASH-ASSIGNED", ClassStatus.Locked, null);
        _hiddenClass = AddClass("DASH-HIDDEN", ClassStatus.Closed, _outsiderLecturer);

        var mainGroup = AddLecturerGroup(_mainClass, "Main group", _mainLecturer);
        var assignedGroupA = AddLecturerGroup(_assignedClass, "Assigned A", _assignedLecturer);
        var assignedGroupB = AddLecturerGroup(_assignedClass, "Assigned B", _assignedLecturer);
        var hiddenGroup = AddLecturerGroup(_hiddenClass, "Hidden", _outsiderLecturer);

        AddTopicData(_mainClass, mainGroup, "MAIN", ProgressStatus.InProgress);
        AddTopicData(_assignedClass, assignedGroupA, "ASSIGNED-A", ProgressStatus.NotStarted);
        AddTopicData(_assignedClass, assignedGroupB, "ASSIGNED-B", ProgressStatus.Suspended);
        AddTopicData(_hiddenClass, hiddenGroup, "HIDDEN", ProgressStatus.Completed);
        _db.SaveChanges();
    }

    [Fact]
    public async Task Admin_gets_global_counts_and_class_filter()
    {
        var global = await Service(_admin, UserRole.Admin).GetAsync(new());
        Assert.Equal(3, global.ClassCounts.Total);
        Assert.Equal(4, global.TopicCount);
        Assert.Equal(4, global.PendingRequestCount);
        Assert.Equal(4, global.ActiveStudentGroupCount);
        Assert.Equal(4, global.AssignmentCounts.Total);

        var filtered = await Service(_admin, UserRole.Admin).GetAsync(new() { ClassId = _assignedClass.Id });
        Assert.Equal(3, filtered.Classes.Count);
        Assert.Equal(1, filtered.ClassCounts.Total);
        Assert.Equal(1, filtered.ClassCounts.Locked);
        Assert.Equal(2, filtered.TopicCount);
        Assert.Equal(2, filtered.ActiveStudentGroupCount);
    }

    [Fact]
    public async Task Lecturer_scope_is_filtered_before_aggregation_and_multiple_memberships_do_not_duplicate()
    {
        var main = await Service(_mainLecturer, UserRole.Lecturer).GetAsync(new());
        Assert.Single(main.Classes);
        Assert.Equal(1, main.TopicCount);
        Assert.Equal(1, main.AssignmentCounts.InProgress);

        var assigned = await Service(_assignedLecturer, UserRole.Lecturer).GetAsync(new());
        Assert.Single(assigned.Classes);
        Assert.Equal(_assignedClass.Id, assigned.Classes[0].Id);
        Assert.Equal(2, assigned.TopicCount);
        Assert.Equal(2, assigned.PendingRequestCount);
        Assert.Equal(2, assigned.ActiveStudentGroupCount);
        Assert.Equal(1, assigned.AssignmentCounts.NotStarted);
        Assert.Equal(1, assigned.AssignmentCounts.Suspended);

        var outsider = await Service(_outsiderLecturer, UserRole.Lecturer).GetAsync(new());
        Assert.Single(outsider.Classes);
        Assert.Equal(_hiddenClass.Id, outsider.Classes[0].Id);
    }

    [Fact]
    public async Task Lecturer_cannot_filter_to_an_invisible_class()
    {
        var error = await Assert.ThrowsAsync<AppException>(() => Service(_assignedLecturer, UserRole.Lecturer)
            .GetAsync(new() { ClassId = _hiddenClass.Id }));
        Assert.Equal(404, error.StatusCode);
    }

    private DashboardService Service(int userId, UserRole role)
    {
        var user = new DashboardUser(userId, role);
        return new DashboardService(_db, user, new ClassViewAccess(_db, user));
    }

    private int AddUser(string username, UserRole role)
    {
        var user = TestHelpers.AddUser(_db, username, "Demo@2026", role);
        return user.Id;
    }

    private int AddLecturer(string username)
    {
        var id = AddUser(username, UserRole.Lecturer);
        _db.Lecturers.Add(new Lecturer { UserId = id, LecturerCode = username.ToUpperInvariant() });
        _db.SaveChanges();
        return id;
    }

    private int AddStudent(string username)
    {
        var id = AddUser(username, UserRole.Student);
        _db.Students.Add(new Student { UserId = id, StudentCode = username.ToUpperInvariant() });
        _db.SaveChanges();
        return id;
    }

    private TopicClass AddClass(string code, ClassStatus status, int? mainLecturerId)
    {
        var item = new TopicClass
        {
            Code = code, Name = code, Semester = "HK1", AcademicYear = "2026-2027", Status = status,
            MainLecturerId = mainLecturerId, CreatedById = _admin, MinGroupSize = 1, MaxGroupSize = 4
        };
        _db.TopicClasses.Add(item);
        _db.SaveChanges();
        return item;
    }

    private LecturerGroup AddLecturerGroup(TopicClass topicClass, string name, int lecturerId)
    {
        var group = new LecturerGroup { ClassId = topicClass.Id, Name = name, IsActive = true, CreatedById = _admin };
        _db.LecturerGroups.Add(group);
        _db.SaveChanges();
        _db.LecturerGroupMembers.Add(new LecturerGroupMember
        {
            GroupId = group.Id, LecturerId = lecturerId, Role = LecturerGroupRole.Support,
            AssignedById = _admin, AssignedAt = DateTime.UtcNow
        });
        _db.SaveChanges();
        return group;
    }

    private void AddTopicData(TopicClass topicClass, LecturerGroup lecturerGroup, string suffix, ProgressStatus progress)
    {
        var topic = new Topic
        {
            ClassId = topicClass.Id, LecturerGroupId = lecturerGroup.Id, Code = "DASH-" + suffix,
            Title = suffix, Description = suffix, Status = TopicStatus.Published, CreatedById = _admin
        };
        var studentGroup = new StudentGroup
        {
            ClassId = topicClass.Id, Name = "Student " + suffix, LeaderStudentId = _student, Status = StudentGroupStatus.Active
        };
        _db.Topics.Add(topic);
        _db.StudentGroups.Add(studentGroup);
        _db.SaveChanges();
        var request = new TopicRequest
        {
            ClassId = topicClass.Id, StudentGroupId = studentGroup.Id, LecturerGroupId = lecturerGroup.Id,
            Type = RequestType.Register, TopicId = topic.Id, SubmittedById = _student, Status = RequestStatus.Pending
        };
        _db.TopicRequests.Add(request);
        _db.SaveChanges();
        _db.TopicAssignments.Add(new TopicAssignment
        {
            ClassId = topicClass.Id, TopicId = topic.Id, StudentGroupId = studentGroup.Id, RequestId = request.Id,
            AssignedById = _admin, AssignedAt = DateTime.UtcNow, ProgressStatus = progress
        });
    }
}
