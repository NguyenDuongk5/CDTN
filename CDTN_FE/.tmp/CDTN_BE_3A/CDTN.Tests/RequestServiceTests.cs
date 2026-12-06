using CDTN.BLL.Common;
using CDTN.BLL.Teaching;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.Tests;

file sealed class Caller(int id) : ICurrentUser
{
    public bool IsAuthenticated => true;
    public int UserId => id;
    public UserRole Role => UserRole.Lecturer;
}

/// <summary>Xét duyệt yêu cầu, gỡ chủ đề, tiến độ: quyền theo approval_policy, nguyên tử, giữ lịch sử.</summary>
public class RequestServiceTests
{
    private readonly AppDbContext _db = TestHelpers.NewDb();
    private readonly FakeClock _clock = new(new DateTime(2026, 10, 23, 8, 0, 0, DateTimeKind.Utc));
    private readonly int _main, _leader, _support, _otherLeader, _classId, _groupA, _groupB;
    private int _seq;

    public RequestServiceTests()
    {
        var admin = TestHelpers.AddUser(_db, "admin", "abc12345", UserRole.Admin).Id;
        _main = Lec("main");
        _leader = Lec("leader");
        _support = Lec("support");
        _otherLeader = Lec("otherleader");
        var c = new TopicClass
        {
            Code = "C", Name = "Lớp", Semester = "1", AcademicYear = "2026", Status = ClassStatus.Open,
            MainLecturerId = _main, CreatedById = admin, MinGroupSize = 1, MaxGroupSize = 3
        };
        _db.TopicClasses.Add(c);
        _db.SaveChanges();
        _classId = c.Id;
        _groupA = LGroup("A", (_leader, LecturerGroupRole.Leader), (_support, LecturerGroupRole.Support));
        _groupB = LGroup("B", (_otherLeader, LecturerGroupRole.Leader));
    }

    private int Lec(string name)
    {
        var u = TestHelpers.AddUser(_db, name, "abc12345", UserRole.Lecturer);
        _db.Lecturers.Add(new Lecturer { UserId = u.Id, LecturerCode = name.ToUpperInvariant() });
        _db.SaveChanges();
        return u.Id;
    }

    private int LGroup(string name, params (int id, LecturerGroupRole role)[] members)
    {
        var g = new LecturerGroup { ClassId = _classId, Name = name, CreatedById = _main };
        _db.LecturerGroups.Add(g);
        _db.SaveChanges();
        foreach (var (id, role) in members)
            _db.LecturerGroupMembers.Add(new LecturerGroupMember { GroupId = g.Id, LecturerId = id, Role = role, AssignedById = _main, AssignedAt = DateTime.UtcNow });
        _db.SaveChanges();
        return g.Id;
    }

    private Topic NewTopic(int groupId, string title = "Chủ đề", TopicStatus status = TopicStatus.Published)
    {
        var t = new Topic { ClassId = _classId, LecturerGroupId = groupId, Title = title + _seq++, Description = "d", Status = status, CreatedById = _main };
        _db.Topics.Add(t);
        _db.SaveChanges();
        return t;
    }

    /// <summary>Nhóm sinh viên có `size` thành viên.</summary>
    private (int groupId, List<int> students) SGroup(int size = 1)
    {
        var students = new List<int>();
        for (var i = 0; i < size; i++)
        {
            var u = TestHelpers.AddUser(_db, "sv" + _seq++, "abc12345", UserRole.Student);
            _db.Students.Add(new Student { UserId = u.Id, StudentCode = "S" + u.Id });
            _db.ClassStudents.Add(new ClassStudent { ClassId = _classId, StudentId = u.Id, AddedById = _main, AddedAt = DateTime.UtcNow });
            students.Add(u.Id);
        }
        var g = new StudentGroup { ClassId = _classId, Name = "N" + _seq++, LeaderStudentId = students[0] };
        _db.StudentGroups.Add(g);
        _db.SaveChanges();
        foreach (var s in students)
            _db.StudentGroupMembers.Add(new StudentGroupMember { GroupId = g.Id, ClassId = _classId, StudentId = s, JoinedAt = DateTime.UtcNow });
        _db.SaveChanges();
        return (g.Id, students);
    }

    private TopicRequest Register(int sgroup, Topic topic, int by)
    {
        var r = new TopicRequest { ClassId = _classId, StudentGroupId = sgroup, LecturerGroupId = topic.LecturerGroupId, Type = RequestType.Register, TopicId = topic.Id, SubmittedById = by, Status = RequestStatus.Pending };
        _db.TopicRequests.Add(r);
        _db.SaveChanges();
        return r;
    }

    private TopicRequest Propose(int sgroup, int lgroup, int by, string title = "Ý tưởng mới")
    {
        var r = new TopicRequest
        {
            ClassId = _classId, StudentGroupId = sgroup, LecturerGroupId = lgroup, Type = RequestType.Proposal, ProposedTitle = title,
            ProposedDescription = "Mô tả đề xuất", ProposedTechnologies = "Vue", ProposedDifficulty = TopicDifficulty.Hard,
            SubmittedById = by, Status = RequestStatus.Pending
        };
        _db.TopicRequests.Add(r);
        _db.SaveChanges();
        return r;
    }

    private RequestService Req(int who) => new(_db, new Caller(who), new LecturerAccess(_db, new Caller(who)), _clock);
    private StudentGroupService Grp(int who) => new(_db, new Caller(who), new LecturerAccess(_db, new Caller(who)), _clock);

    private void SetPolicy(ApprovalPolicy p)
    {
        _db.TopicClasses.Single().ApprovalPolicy = p;
        _db.SaveChanges();
    }

    // ---------- Quyền ----------
    [Theory]
    [InlineData(ApprovalPolicy.GroupLeader, "leader", true)]
    [InlineData(ApprovalPolicy.GroupLeader, "support", false)]
    [InlineData(ApprovalPolicy.GroupLeader, "main", true)]
    [InlineData(ApprovalPolicy.AnyGroupMember, "support", true)]
    [InlineData(ApprovalPolicy.MainLecturerOnly, "leader", false)]
    [InlineData(ApprovalPolicy.MainLecturerOnly, "main", true)]
    [InlineData(ApprovalPolicy.AnyGroupMember, "otherleader", false)] // trưởng nhóm của nhóm KHÁC
    public async Task Approve_follows_policy(ApprovalPolicy policy, string who, bool allowed)
    {
        SetPolicy(policy);
        var id = who switch { "leader" => _leader, "support" => _support, "main" => _main, _ => _otherLeader };
        var (sg, st) = SGroup();
        var req = Register(sg, NewTopic(_groupA), st[0]);

        if (allowed)
            Assert.Equal(RequestStatus.Approved, (await Req(id).ApproveAsync(req.Id, new ApproveRequestBody())).Request.Status);
        else
        {
            var e = await Assert.ThrowsAsync<AppException>(() => Req(id).ApproveAsync(req.Id, new ApproveRequestBody()));
            Assert.Contains(e.StatusCode, new[] { 403, 404 });
            Assert.Equal(RequestStatus.Pending, (await _db.TopicRequests.SingleAsync()).Status);
            Assert.Empty(_db.TopicAssignments);
        }
    }

    [Fact]
    public async Task Lecturers_only_see_requests_sent_to_their_own_groups()
    {
        var (s1, a) = SGroup();
        var (s2, b) = SGroup();
        Register(s1, NewTopic(_groupA), a[0]);
        Register(s2, NewTopic(_groupB), b[0]);

        Assert.Equal(2, (await Req(_main).ListAsync(_classId, new RequestListQuery())).Total);
        Assert.Equal(1, (await Req(_leader).ListAsync(_classId, new RequestListQuery())).Total);
        Assert.Equal(1, (await Req(_otherLeader).ListAsync(_classId, new RequestListQuery())).Total);

        var other = await _db.TopicRequests.FirstAsync(r => r.LecturerGroupId == _groupB);
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => Req(_leader).GetAsync(other.Id))).StatusCode);
        var dto = await Req(_main).GetAsync(other.Id);
        Assert.True(dto.CanReview);
        Assert.False((await Req(_support).GetAsync((await _db.TopicRequests.FirstAsync(r => r.LecturerGroupId == _groupA)).Id)).CanReview);
    }

    // ---------- Duyệt đăng ký ----------
    [Fact]
    public async Task Approving_register_assigns_topic_notifies_members_and_rejects_competitors()
    {
        var topic = NewTopic(_groupA);
        var (s1, m1) = SGroup(2);
        var (s2, m2) = SGroup(1);
        var winner = Register(s1, topic, m1[0]);
        var loser = Register(s2, topic, m2[0]);

        var r = await Req(_leader).ApproveAsync(winner.Id, new ApproveRequestBody { ReviewNote = "Ok" });

        Assert.Equal((topic.Id, 1), (r.TopicId, r.AutoRejectedRequests));
        var asg = Assert.Single(await _db.TopicAssignments.ToListAsync());
        Assert.Equal((topic.Id, s1, winner.Id, null), (asg.TopicId, asg.StudentGroupId, asg.RequestId, asg.UnassignedAt));
        Assert.Equal(_leader, (await _db.TopicRequests.FindAsync(winner.Id))!.ReviewedById);

        var lost = (await _db.TopicRequests.FindAsync(loser.Id))!;
        Assert.Equal((RequestStatus.Rejected, RequestClosedReason.TopicTaken, (int?)null), (lost.Status, lost.ClosedReason, lost.ReviewedById));

        var notified = (await _db.Notifications.ToListAsync()).Select(n => (n.UserId, n.Type)).ToHashSet();
        Assert.Contains((m1[0], "REQUEST_APPROVED"), notified);
        Assert.Contains((m1[1], "REQUEST_APPROVED"), notified);
        Assert.Contains((m2[0], "REQUEST_REJECTED_TOPIC_TAKEN"), notified);
    }

    [Fact]
    public async Task Processed_requests_cannot_be_processed_again()
    {
        var (sg, st) = SGroup();
        var req = Register(sg, NewTopic(_groupA), st[0]);
        await Req(_leader).ApproveAsync(req.Id, new ApproveRequestBody());

        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => Req(_leader).ApproveAsync(req.Id, new ApproveRequestBody()))).StatusCode);
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => Req(_leader).RejectAsync(req.Id, new RejectRequestBody { ReviewNote = "x" }))).StatusCode);
        Assert.Single(_db.TopicAssignments);
    }

    [Fact]
    public async Task Approve_is_blocked_for_taken_unpublished_oversized_or_already_assigned_cases()
    {
        // Chủ đề đã có nhóm khác
        var taken = NewTopic(_groupA);
        var (g1, m1) = SGroup();
        var (g2, m2) = SGroup();
        await Req(_leader).ApproveAsync(Register(g1, taken, m1[0]).Id, new ApproveRequestBody());
        var late = Register(g2, taken, m2[0]); // yêu cầu tạo sau khi chủ đề đã có nhóm
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => Req(_leader).ApproveAsync(late.Id, new ApproveRequestBody()))).StatusCode);

        // Chủ đề không còn công bố
        var (g3, m3) = SGroup();
        var hidden = NewTopic(_groupA, status: TopicStatus.Hidden);
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => Req(_leader).ApproveAsync(Register(g3, hidden, m3[0]).Id, new ApproveRequestBody()))).StatusCode);

        // Nhóm vượt giới hạn tối đa
        var (g4, m4) = SGroup(4);
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => Req(_leader).ApproveAsync(Register(g4, NewTopic(_groupA), m4[0]).Id, new ApproveRequestBody()))).StatusCode);

        // Nhóm đã có chủ đề đang thực hiện
        var (g5, m5) = SGroup();
        await Req(_leader).ApproveAsync(Register(g5, NewTopic(_groupA), m5[0]).Id, new ApproveRequestBody());
        var second = Register(g5, NewTopic(_groupA), m5[0]);
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => Req(_leader).ApproveAsync(second.Id, new ApproveRequestBody()))).StatusCode);

        Assert.Equal(2, await _db.TopicAssignments.CountAsync());
    }

    // ---------- Duyệt đề xuất ----------
    [Fact]
    public async Task Approving_proposal_creates_published_topic_and_assigns_group_atomically()
    {
        var (sg, st) = SGroup(2);
        var req = Propose(sg, _groupA, st[0]);

        var r = await Req(_leader).ApproveAsync(req.Id, new ApproveRequestBody());

        var topic = await _db.Topics.SingleAsync();
        Assert.Equal((topic.Id, "Ý tưởng mới", TopicStatus.Published, TopicSource.Proposal), (r.TopicId, topic.Title, topic.Status, topic.Source));
        Assert.Equal((_classId, _groupA, TopicDifficulty.Hard, "Vue"), (topic.ClassId, topic.LecturerGroupId, topic.Difficulty, topic.Technologies));
        Assert.Equal(topic.Id, (await _db.TopicRequests.SingleAsync()).TopicId);
        var asg = await _db.TopicAssignments.SingleAsync();
        Assert.Equal((topic.Id, sg), (asg.TopicId, asg.StudentGroupId));
    }

    [Fact]
    public async Task Lecturer_can_edit_proposal_content_but_original_proposal_is_kept()
    {
        var (sg, st) = SGroup();
        var req = Propose(sg, _groupA, st[0], "Tên gốc");

        await Req(_leader).ApproveAsync(req.Id, new ApproveRequestBody
        {
            Topic = new TopicUpsertRequest { Title = "Tên đã chỉnh", Description = "Mô tả đã chỉnh", Difficulty = TopicDifficulty.Easy }
        });

        Assert.Equal("Tên đã chỉnh", (await _db.Topics.SingleAsync()).Title);
        Assert.Equal("Tên gốc", (await _db.TopicRequests.SingleAsync()).ProposedTitle);
    }

    [Fact]
    public async Task Proposal_with_duplicate_title_fails_without_creating_anything()
    {
        NewTopic(_groupA, "Trùng");
        var existing = (await _db.Topics.SingleAsync()).Title;
        var (sg, st) = SGroup();
        var req = Propose(sg, _groupA, st[0], existing);

        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => Req(_leader).ApproveAsync(req.Id, new ApproveRequestBody()))).StatusCode);
        Assert.Single(_db.Topics);
        Assert.Empty(_db.TopicAssignments);
        Assert.Equal(RequestStatus.Pending, (await _db.TopicRequests.SingleAsync()).Status);
    }

    // ---------- Từ chối ----------
    [Fact]
    public async Task Reject_requires_reason_and_notifies_group()
    {
        var (sg, st) = SGroup();
        var req = Propose(sg, _groupA, st[0]);

        Assert.Equal(400, (await Assert.ThrowsAsync<AppException>(() => Req(_leader).RejectAsync(req.Id, new RejectRequestBody { ReviewNote = "  " }))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => Req(_support).RejectAsync(req.Id, new RejectRequestBody { ReviewNote = "x" }))).StatusCode);

        var dto = await Req(_leader).RejectAsync(req.Id, new RejectRequestBody { ReviewNote = "Chưa phù hợp" });
        Assert.Equal((RequestStatus.Rejected, "Chưa phù hợp"), (dto.Status, dto.ReviewNote));
        Assert.Empty(_db.Topics);
        Assert.Equal(st[0], Assert.Single(await _db.Notifications.ToListAsync()).UserId);
    }

    [Fact]
    public async Task Closed_class_blocks_review()
    {
        var (sg, st) = SGroup();
        var req = Register(sg, NewTopic(_groupA), st[0]);
        _db.TopicClasses.Single().Status = ClassStatus.Closed;
        await _db.SaveChangesAsync();

        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => Req(_leader).ApproveAsync(req.Id, new ApproveRequestBody()))).StatusCode);
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => Req(_leader).RejectAsync(req.Id, new RejectRequestBody { ReviewNote = "x" }))).StatusCode);
    }

    // ---------- Nhóm sinh viên, tiến độ, gỡ chủ đề ----------
    private async Task<(int sg, List<int> st, TopicAssignment asg)> ApprovedAsync(int lgroup = 0)
    {
        var (sg, st) = SGroup(2);
        var req = Register(sg, NewTopic(lgroup == 0 ? _groupA : lgroup), st[0]);
        await Req(_main).ApproveAsync(req.Id, new ApproveRequestBody());
        return (sg, st, await _db.TopicAssignments.SingleAsync(a => a.StudentGroupId == sg));
    }

    [Fact]
    public async Task Progress_can_be_updated_by_topic_group_members_even_after_class_closed()
    {
        var (sg, st, asg) = await ApprovedAsync();
        (await _db.TopicClasses.SingleAsync()).Status = ClassStatus.Closed;
        await _db.SaveChangesAsync();
        _db.Notifications.RemoveRange(_db.Notifications);
        await _db.SaveChangesAsync();

        var u = await Grp(_support).AddProgressAsync(sg, new AddProgressRequest { Status = ProgressStatus.InProgress, Content = "  Đã xong chương 1  " });

        Assert.Equal("Đã xong chương 1", u.Content);
        Assert.Equal(ProgressStatus.InProgress, (await _db.TopicAssignments.FindAsync(asg.Id))!.ProgressStatus);
        Assert.Equal(2, await _db.Notifications.CountAsync(n => n.Type == "PROGRESS_UPDATED"));
        var detail = await Grp(_support).GetAsync(sg);
        Assert.Equal(u.Id, Assert.Single(detail.Progress).Id);
        Assert.True(detail.Group.CanUpdateProgress);
        Assert.False(detail.Group.CanUnassign); // lớp đã đóng
    }

    [Fact]
    public async Task Progress_is_forbidden_for_other_lecturer_groups_and_hidden_from_them()
    {
        var (sg, _, _) = await ApprovedAsync(_groupA);

        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => Grp(_otherLeader).GetAsync(sg))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => Grp(_otherLeader).AddProgressAsync(sg, new AddProgressRequest { Content = "x" }))).StatusCode);
        Assert.Empty((await Grp(_otherLeader).ListAsync(_classId, new StudentGroupListQuery())).Items);
        Assert.Single((await Grp(_leader).ListAsync(_classId, new StudentGroupListQuery())).Items);
        Assert.Empty(_db.ProgressUpdates);
    }

    [Fact]
    public async Task Unassign_keeps_history_frees_topic_and_requires_authority_and_reason()
    {
        var (sg, st, asg) = await ApprovedAsync();
        var tid = asg.TopicId;

        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => Grp(_support).UnassignAsync(sg, new UnassignTopicRequest { Reason = "x" }))).StatusCode);
        // Giảng viên cùng lớp nhưng thuộc nhóm giảng viên khác: bị từ chối quyền (403), giống thao tác trên chủ đề.
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => Grp(_otherLeader).UnassignAsync(sg, new UnassignTopicRequest { Reason = "x" }))).StatusCode);

        var dto = await Grp(_leader).UnassignAsync(sg, new UnassignTopicRequest { Reason = "Nhóm không thực hiện" });
        Assert.Null(dto.Topic);

        var old = await _db.TopicAssignments.SingleAsync(); // dòng cũ vẫn còn
        Assert.Equal((_leader, "Nhóm không thực hiện"), (old.UnassignedById, old.UnassignReason));
        Assert.NotNull(old.UnassignedAt);
        Assert.Contains(st, id => _db.Notifications.Any(n => n.UserId == id && n.Type == "TOPIC_UNASSIGNED"));

        // Chủ đề được tự do để nhóm khác đăng ký lại; nhóm cũ cũng được đăng ký chủ đề khác.
        var (g2, m2) = SGroup();
        var again = Register(g2, (await _db.Topics.FindAsync(tid))!, m2[0]);
        Assert.Equal(RequestStatus.Approved, (await Req(_leader).ApproveAsync(again.Id, new ApproveRequestBody())).Request.Status);
        Assert.Equal(2, await _db.TopicAssignments.CountAsync());
        Assert.Single(await _db.TopicAssignments.Where(a => a.UnassignedAt == null).ToListAsync());

        // Gỡ lần nữa khi không còn chủ đề đang thực hiện => 404.
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => Grp(_leader).UnassignAsync(sg, new UnassignTopicRequest { Reason = "x" }))).StatusCode);
    }

    [Fact]
    public async Task List_filters_by_topic_and_progress()
    {
        var (sg, _, _) = await ApprovedAsync();
        var (free, _) = SGroup();
        await Grp(_main).AddProgressAsync(sg, new AddProgressRequest { Status = ProgressStatus.Completed, Content = "Xong" });

        Assert.Equal(sg, Assert.Single((await Grp(_main).ListAsync(_classId, new StudentGroupListQuery { HasTopic = true })).Items).Id);
        Assert.Equal(free, Assert.Single((await Grp(_main).ListAsync(_classId, new StudentGroupListQuery { HasTopic = false })).Items).Id);
        Assert.Equal(sg, Assert.Single((await Grp(_main).ListAsync(_classId, new StudentGroupListQuery { Progress = ProgressStatus.Completed })).Items).Id);
        Assert.Empty((await Grp(_main).ListAsync(_classId, new StudentGroupListQuery { Progress = ProgressStatus.Suspended })).Items);
    }
}
