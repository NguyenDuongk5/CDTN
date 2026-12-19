using CDTN.BLL.Common;
using CDTN.BLL.Teaching;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.Tests;

file sealed class Me(int id) : ICurrentUser
{
    public bool IsAuthenticated => true;
    public int UserId => id;
    public UserRole Role => UserRole.Lecturer;
}

/// <summary>Chủ đề (cấp 3): phân quyền theo nhóm giảng viên, trùng tên, ẩn/xóa an toàn.</summary>
public class TopicServiceTests
{
    private readonly AppDbContext _db = TestHelpers.NewDb();
    private readonly FakeClock _clock = new(new DateTime(2026, 10, 23, 8, 0, 0, DateTimeKind.Utc));
    private readonly int _main, _a1, _b1, _outsider, _classId, _groupA, _groupB;
    private int _topicSeq;

    public TopicServiceTests()
    {
        var admin = TestHelpers.AddUser(_db, "admin", "abc12345", UserRole.Admin).Id;
        _main = Lec("main");
        _a1 = Lec("a1");
        _b1 = Lec("b1");
        _outsider = Lec("out");
        var c = new TopicClass
        {
            Code = "C", Name = "Lớp", Semester = "1", AcademicYear = "2026", Status = ClassStatus.Open,
            MainLecturerId = _main, CreatedById = admin, MinGroupSize = 1, MaxGroupSize = 3,
            RegistrationStart = new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc),
            RegistrationEnd = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc)
        };
        _db.TopicClasses.Add(c);
        _db.SaveChanges();
        _classId = c.Id;
        _groupA = Group("A", _a1);
        _groupB = Group("B", _b1);
    }

    private int Lec(string username)
    {
        var u = TestHelpers.AddUser(_db, username, "abc12345", UserRole.Lecturer);
        _db.Lecturers.Add(new Lecturer { UserId = u.Id, LecturerCode = username.ToUpperInvariant() });
        _db.SaveChanges();
        return u.Id;
    }

    private int Group(string name, int member)
    {
        var g = new LecturerGroup { ClassId = _classId, Name = name, CreatedById = _main };
        _db.LecturerGroups.Add(g);
        _db.SaveChanges();
        _db.LecturerGroupMembers.Add(new LecturerGroupMember { GroupId = g.Id, LecturerId = member, Role = LecturerGroupRole.Support, AssignedById = _main, AssignedAt = DateTime.UtcNow });
        _db.SaveChanges();
        return g.Id;
    }

    private TopicService As(int id)
    {
        var u = new Me(id);
        return new TopicService(_db, u, new LecturerAccess(_db, u), _clock);
    }

    private TopicUpsertRequest Req(string title = "Hệ thống quản lý", int? supervisorId = null) => new()
    {
        Code = $" TOPIC-{++_topicSeq:000} ", Title = title, Description = "Mô tả", Objective = "Mục tiêu",
        SupervisorLecturerId = supervisorId ?? _a1, MaxMember = 3, RegistrationStatus = TopicRegistrationStatus.Open
    };

    [Fact]
    public async Task Member_creates_draft_topic_in_own_group_only()
    {
        var t = await As(_a1).CreateAsync(_groupA, Req());
        Assert.Equal((TopicStatus.Draft, TopicSource.Lecturer, _classId), (t.Status, t.Source, t.ClassId));
        Assert.True(t.CanEdit);

        // Thành viên nhóm khác: 403 (cùng lớp nhưng không thuộc nhóm). Người ngoài lớp: 404.
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => As(_a1).CreateAsync(_groupB, Req("X")))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => As(_outsider).CreateAsync(_groupA, Req("Y")))).StatusCode);
        Assert.Single(_db.Topics);
    }

    [Fact]
    public async Task Main_lecturer_can_manage_topics_in_every_group_and_sees_all()
    {
        await As(_a1).CreateAsync(_groupA, Req("TA"));
        await As(_b1).CreateAsync(_groupB, Req("TB", _b1));
        await As(_main).CreateAsync(_groupB, Req("TB2", _b1));

        Assert.Equal(3, (await As(_main).ListAsync(_classId, new TopicListQuery())).Total);
        var mine = await As(_a1).ListAsync(_classId, new TopicListQuery());
        Assert.Equal("TA", Assert.Single(mine.Items).Title);
        Assert.Empty((await As(_a1).ListAsync(_classId, new TopicListQuery { GroupId = _groupB })).Items);
    }

    [Fact]
    public async Task Lecturer_cannot_read_or_change_topics_of_other_groups()
    {
        var tb = await As(_b1).CreateAsync(_groupB, Req("TB", _b1));
        var s = As(_a1);

        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => s.GetAsync(tb.Id))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => s.UpdateAsync(tb.Id, Req("Sửa")))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => s.SetStatusAsync(tb.Id, TopicStatus.Published))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => s.DeleteAsync(tb.Id))).StatusCode);
        Assert.Empty((await s.ListAsync(_classId, new TopicListQuery { GroupId = _groupB })).Items);
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => As(_outsider).GetAsync(tb.Id))).StatusCode);
    }

    [Fact]
    public async Task Title_is_unique_per_group_ignoring_case_but_allowed_in_other_groups()
    {
        await As(_a1).CreateAsync(_groupA, Req("Chủ đề 1"));
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => As(_a1).CreateAsync(_groupA, Req(" Chủ đề 1 ")))).StatusCode); // chỉ kiểm tra việc cắt khoảng trắng; "không phân biệt hoa thường" do collation MySQL đảm nhiệm nên test in-memory không kiểm chứng được
        await As(_b1).CreateAsync(_groupB, Req("Chủ đề 1", _b1));

        var other = await As(_a1).CreateAsync(_groupA, Req("Chủ đề 2"));
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => As(_a1).UpdateAsync(other.Id, Req("Chủ đề 1")))).StatusCode);
        var sameTitle = Req("Chủ đề 2");
        sameTitle.Description = "Mới";
        Assert.Equal("Chủ đề 2", (await As(_a1).UpdateAsync(other.Id, sameTitle)).Title);
    }

    [Fact]
    public async Task Hiding_topic_rejects_pending_requests_and_notifies_members()
    {
        var t = await As(_a1).CreateAsync(_groupA, Req());
        await As(_a1).SetStatusAsync(t.Id, TopicStatus.Published);
        var (sg, student) = StudentGroupWithMember();
        _db.TopicRequests.Add(new TopicRequest
        {
            ClassId = _classId, StudentGroupId = sg, LecturerGroupId = _groupA, Type = RequestType.Register, TopicId = t.Id,
            SubmittedById = student, Status = RequestStatus.Pending
        });
        await _db.SaveChangesAsync();

        var r = await As(_a1).SetStatusAsync(t.Id, TopicStatus.Hidden);

        Assert.Equal(1, r.RejectedRequests);
        var req = await _db.TopicRequests.SingleAsync();
        Assert.Equal((RequestStatus.Rejected, RequestClosedReason.TopicHidden), (req.Status, req.ClosedReason));
        Assert.Equal(student, Assert.Single(await _db.Notifications.ToListAsync()).UserId);
        Assert.Equal(TopicStatus.Hidden, (await _db.Topics.SingleAsync()).Status);
    }

    [Fact]
    public async Task Topic_with_active_student_group_cannot_be_hidden_or_deleted_and_edit_notifies_group()
    {
        var t = await As(_a1).CreateAsync(_groupA, Req());
        await As(_a1).SetStatusAsync(t.Id, TopicStatus.Published);
        var (sg, student) = StudentGroupWithMember();
        var req = new TopicRequest { ClassId = _classId, StudentGroupId = sg, LecturerGroupId = _groupA, Type = RequestType.Register, TopicId = t.Id, SubmittedById = student, Status = RequestStatus.Approved };
        _db.TopicRequests.Add(req);
        await _db.SaveChangesAsync();
        _db.TopicAssignments.Add(new TopicAssignment { ClassId = _classId, TopicId = t.Id, StudentGroupId = sg, RequestId = req.Id, AssignedById = _a1, AssignedAt = DateTime.UtcNow });
        await _db.SaveChangesAsync();

        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => As(_a1).SetStatusAsync(t.Id, TopicStatus.Hidden))).StatusCode);
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => As(_a1).DeleteAsync(t.Id))).StatusCode);

        var edit = Req("Hệ thống quản lý");
        edit.Description = "Mô tả mới";
        var edited = await As(_a1).UpdateAsync(t.Id, edit);
        Assert.Equal("Mô tả mới", edited.Description);
        Assert.Equal(student, Assert.Single(await _db.Notifications.ToListAsync()).UserId);
        Assert.Equal(sg, edited.ActiveStudentGroupId);
    }

    [Fact]
    public async Task Only_never_requested_topics_can_be_deleted()
    {
        var free = await As(_a1).CreateAsync(_groupA, Req("Tự do"));
        await As(_a1).DeleteAsync(free.Id);
        Assert.Empty(_db.Topics);

        var used = await As(_a1).CreateAsync(_groupA, Req("Đã có yêu cầu"));
        var (sg, student) = StudentGroupWithMember();
        _db.TopicRequests.Add(new TopicRequest { ClassId = _classId, StudentGroupId = sg, LecturerGroupId = _groupA, Type = RequestType.Register, TopicId = used.Id, SubmittedById = student, Status = RequestStatus.Rejected });
        await _db.SaveChangesAsync();
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => As(_a1).DeleteAsync(used.Id))).StatusCode);
    }

    [Fact]
    public async Task Disabled_group_blocks_new_and_published_topics_and_draft_status_is_not_settable()
    {
        var t = await As(_a1).CreateAsync(_groupA, Req());
        (await _db.LecturerGroups.SingleAsync(g => g.Id == _groupA)).IsActive = false;
        await _db.SaveChangesAsync();

        // Nhóm bị tắt không còn là phân công hiệu lực; thành viên không phải GV chính không còn thấy lớp/chủ đề.
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => As(_a1).CreateAsync(_groupA, Req("Mới")))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => As(_a1).SetStatusAsync(t.Id, TopicStatus.Published))).StatusCode);
        Assert.Equal(400, (await Assert.ThrowsAsync<AppException>(() => As(_a1).SetStatusAsync(t.Id, TopicStatus.Draft))).StatusCode);
    }

    [Fact]
    public async Task Closed_class_is_read_only_for_topics()
    {
        var t = await As(_a1).CreateAsync(_groupA, Req());
        (await _db.TopicClasses.SingleAsync()).Status = ClassStatus.Closed;
        await _db.SaveChangesAsync();

        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => As(_a1).CreateAsync(_groupA, Req("Mới")))).StatusCode);
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => As(_a1).UpdateAsync(t.Id, Req("Sửa")))).StatusCode);
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => As(_a1).SetStatusAsync(t.Id, TopicStatus.Published))).StatusCode);
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => As(_a1).DeleteAsync(t.Id))).StatusCode);
        Assert.False((await As(_a1).GetAsync(t.Id)).CanEdit);
    }

    [Fact]
    public async Task List_filters_by_status_difficulty_and_keyword()
    {
        var hardInput = Req("Web bán hàng"); hardInput.Description = "d"; hardInput.Technologies = "Vue, .NET"; hardInput.Difficulty = TopicDifficulty.Hard;
        await As(_a1).CreateAsync(_groupA, hardInput);
        var easyInput = Req("Ứng dụng ghi chú"); easyInput.Description = "d"; easyInput.Difficulty = TopicDifficulty.Easy;
        var easy = await As(_a1).CreateAsync(_groupA, easyInput);
        await As(_a1).SetStatusAsync(easy.Id, TopicStatus.Published);

        Assert.Equal("Ứng dụng ghi chú", Assert.Single((await As(_a1).ListAsync(_classId, new TopicListQuery { Status = TopicStatus.Published })).Items).Title);
        Assert.Equal("Web bán hàng", Assert.Single((await As(_a1).ListAsync(_classId, new TopicListQuery { Difficulty = TopicDifficulty.Hard })).Items).Title);
        Assert.Equal("Web bán hàng", Assert.Single((await As(_a1).ListAsync(_classId, new TopicListQuery { Keyword = "Vue" })).Items).Title);
    }

    [Fact]
    public async Task Code_is_normalized_and_unique_globally()
    {
        var first = Req("A"); first.Code = "  cd-001  ";
        var created = await As(_a1).CreateAsync(_groupA, first);
        Assert.Equal("CD-001", created.Code);

        var duplicate = Req("B", _b1); duplicate.Code = "cd-001";
        var ex = await Assert.ThrowsAsync<AppException>(() => As(_b1).CreateAsync(_groupB, duplicate));
        Assert.Equal(400, ex.StatusCode);
        Assert.Single(_db.Topics);
    }

    [Fact]
    public async Task Supervisor_must_be_active_and_belong_to_topic_group()
    {
        var wrongGroup = Req(); wrongGroup.SupervisorLecturerId = _b1;
        Assert.Equal(400, (await Assert.ThrowsAsync<AppException>(() => As(_a1).CreateAsync(_groupA, wrongGroup))).StatusCode);

        (await _db.Users.FindAsync(_a1))!.IsActive = false;
        await _db.SaveChangesAsync();
        var locked = Req("Khác");
        Assert.Equal(400, (await Assert.ThrowsAsync<AppException>(() => As(_main).CreateAsync(_groupA, locked))).StatusCode);
        Assert.Empty(_db.Topics);
    }

    [Fact]
    public async Task Max_member_and_registration_intersection_are_validated()
    {
        var tooLarge = Req(); tooLarge.MaxMember = 4;
        Assert.Equal(400, (await Assert.ThrowsAsync<AppException>(() => As(_a1).CreateAsync(_groupA, tooLarge))).StatusCode);

        var outsideClassWindow = Req("Ngoài kỳ");
        outsideClassWindow.RegistrationStart = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        outsideClassWindow.RegistrationEnd = new DateTime(2027, 2, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(400, (await Assert.ThrowsAsync<AppException>(() => As(_a1).CreateAsync(_groupA, outsideClassWindow))).StatusCode);
    }

    [Fact]
    public async Task Max_member_cannot_be_reduced_below_active_assignment_members()
    {
        var topic = await As(_a1).CreateAsync(_groupA, Req());
        var (sg, first) = StudentGroupWithMember();
        var secondUser = TestHelpers.AddUser(_db, "second", "abc12345", UserRole.Student);
        _db.Students.Add(new Student { UserId = secondUser.Id, StudentCode = "S" + secondUser.Id });
        _db.ClassStudents.Add(new ClassStudent { ClassId = _classId, StudentId = secondUser.Id, AddedById = _main, AddedAt = DateTime.UtcNow });
        _db.StudentGroupMembers.Add(new StudentGroupMember { GroupId = sg, ClassId = _classId, StudentId = secondUser.Id, JoinedAt = DateTime.UtcNow });
        var request = new TopicRequest { ClassId = _classId, StudentGroupId = sg, LecturerGroupId = _groupA, Type = RequestType.Register, TopicId = topic.Id, SubmittedById = first, Status = RequestStatus.Approved };
        _db.TopicRequests.Add(request); await _db.SaveChangesAsync();
        _db.TopicAssignments.Add(new TopicAssignment { ClassId = _classId, TopicId = topic.Id, StudentGroupId = sg, RequestId = request.Id, AssignedById = _a1, AssignedAt = DateTime.UtcNow });
        await _db.SaveChangesAsync();

        var reduce = Req(); reduce.MaxMember = 1;
        Assert.Equal(400, (await Assert.ThrowsAsync<AppException>(() => As(_a1).UpdateAsync(topic.Id, reduce))).StatusCode);
    }

    [Fact]
    public async Task Legacy_topic_is_readable_but_cannot_be_published_until_completed()
    {
        var legacy = new Topic
        {
            ClassId = _classId, LecturerGroupId = _groupA, Title = "Legacy", Description = "Dữ liệu cũ",
            Status = TopicStatus.Draft, CreatedById = _a1
        };
        _db.Topics.Add(legacy); await _db.SaveChangesAsync();

        var dto = await As(_a1).GetAsync(legacy.Id);
        Assert.True(dto.RequiresCompletion);
        Assert.Null(dto.Code);
        Assert.Equal(400, (await Assert.ThrowsAsync<AppException>(() => As(_a1).SetStatusAsync(legacy.Id, TopicStatus.Published))).StatusCode);
        Assert.Equal(TopicStatus.Draft, (await _db.Topics.FindAsync(legacy.Id))!.Status);
    }

    private (int groupId, int studentId) StudentGroupWithMember()
    {
        var u = TestHelpers.AddUser(_db, "sv" + Guid.NewGuid().ToString("N")[..6], "abc12345", UserRole.Student);
        _db.Students.Add(new Student { UserId = u.Id, StudentCode = "S" + u.Id });
        _db.ClassStudents.Add(new ClassStudent { ClassId = _classId, StudentId = u.Id, AddedById = _main, AddedAt = DateTime.UtcNow });
        var g = new StudentGroup { ClassId = _classId, Name = "N" + u.Id, LeaderStudentId = u.Id };
        _db.StudentGroups.Add(g);
        _db.SaveChanges();
        _db.StudentGroupMembers.Add(new StudentGroupMember { GroupId = g.Id, ClassId = _classId, StudentId = u.Id, JoinedAt = DateTime.UtcNow });
        _db.SaveChanges();
        return (g.Id, u.Id);
    }
}
