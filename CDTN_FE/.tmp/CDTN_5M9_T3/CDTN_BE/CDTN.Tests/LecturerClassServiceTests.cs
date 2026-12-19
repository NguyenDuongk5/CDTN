using CDTN.BLL.Common;
using CDTN.BLL.Teaching;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.Tests;

file sealed class FakeUser(int id) : ICurrentUser
{
    public bool IsAuthenticated => true;
    public int UserId => id;
    public UserRole Role => UserRole.Lecturer;
}

/// <summary>Kiểm thử phân quyền theo lớp/nhóm và quản lý nhóm giảng viên (cấp 2).</summary>
public class LecturerClassServiceTests
{
    private readonly AppDbContext _db = TestHelpers.NewDb();
    private readonly FakeClock _clock = new(new DateTime(2026, 10, 23, 8, 0, 0, DateTimeKind.Utc));
    private readonly int _main, _leader, _support, _outsider;
    private readonly int _classId;

    public LecturerClassServiceTests()
    {
        var admin = TestHelpers.AddUser(_db, "admin", "abc12345", UserRole.Admin).Id;
        _main = AddLecturer("main");
        _leader = AddLecturer("leader");
        _support = AddLecturer("support");
        _outsider = AddLecturer("outsider");
        var c = new TopicClass
        {
            Code = "C1", Name = "Lớp 1", Semester = "HK1", AcademicYear = "2026", Status = ClassStatus.Open,
            MainLecturerId = _main, CreatedById = admin
        };
        _db.TopicClasses.Add(c);
        _db.SaveChanges();
        _classId = c.Id;
    }

    private int AddLecturer(string username, bool active = true)
    {
        var u = TestHelpers.AddUser(_db, username, "abc12345", UserRole.Lecturer, active);
        _db.Lecturers.Add(new Lecturer { UserId = u.Id, LecturerCode = username.ToUpperInvariant() });
        _db.SaveChanges();
        return u.Id;
    }

    private LecturerClassService As(int userId)
    {
        var user = new FakeUser(userId);
        return new LecturerClassService(_db, user, new LecturerAccess(_db, user), _clock);
    }

    private static LecturerGroupRequest Req(string name = "Nhóm A") => new() { Name = name };
    private CreateLecturerGroupRequest CreateReq(string name = "Nhóm A", int? leaderId = null) =>
        new() { Name = name, LeaderLecturerId = leaderId ?? _leader };

    private async Task<LecturerGroupDto> MakeGroupWithMembersAsync()
    {
        var g = await As(_main).CreateGroupAsync(_classId, CreateReq());
        return await As(_main).AddMemberAsync(g.Id, new AddGroupMemberRequest { LecturerId = _support, Role = LecturerGroupRole.Support });
    }

    [Fact]
    public async Task Only_main_lecturer_can_create_update_disable_and_delete_groups()
    {
        var g = await MakeGroupWithMembersAsync();

        foreach (var who in new[] { _leader, _support })
        {
            var s = As(who);
            Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => s.CreateGroupAsync(_classId, CreateReq("X")))).StatusCode);
            Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => s.UpdateGroupAsync(g.Id, Req("Y")))).StatusCode);
            Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => s.SetGroupActiveAsync(g.Id, false))).StatusCode);
            Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => s.DeleteGroupAsync(g.Id))).StatusCode);
            Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() =>
                s.AddMemberAsync(g.Id, new AddGroupMemberRequest { LecturerId = _outsider }))).StatusCode);
            Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => s.RemoveMemberAsync(g.Id, _support))).StatusCode);
            Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => s.LookupLecturersAsync(_classId, null, null))).StatusCode);
        }
    }

    [Fact]
    public async Task Lecturer_outside_class_gets_404_not_403_and_sees_no_classes()
    {
        var g = await MakeGroupWithMembersAsync();
        var s = As(_outsider);

        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => s.GetClassAsync(_classId))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => s.ListGroupsAsync(_classId))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => s.UpdateGroupAsync(g.Id, Req("Z")))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => s.GetClassAsync(99999))).StatusCode);
        Assert.Empty((await s.ListClassesAsync(new LecturerClassListQuery())).Items);
    }

    [Fact]
    public async Task Class_list_shows_my_role_and_groups_only_to_members()
    {
        var g = await MakeGroupWithMembersAsync();
        await As(_main).CreateGroupAsync(_classId, CreateReq("Nhóm B", _main));

        var main = Assert.Single((await As(_main).ListClassesAsync(new LecturerClassListQuery())).Items);
        Assert.True(main.IsMainLecturer);
        Assert.True(main.CanManageGroups);
        Assert.Equal(2, main.GroupCount);

        var support = Assert.Single((await As(_support).ListClassesAsync(new LecturerClassListQuery())).Items);
        Assert.False(support.IsMainLecturer);
        Assert.False(support.CanManageGroups);
        Assert.Equal(1, support.GroupCount); // chỉ nhóm mình thuộc về
        var mine = Assert.Single(support.MyGroups);
        Assert.Equal((g.Id, LecturerGroupRole.Support), (mine.GroupId, mine.Role));

        var groups = await As(_support).ListGroupsAsync(_classId);
        Assert.Equal(g.Id, Assert.Single(groups).Id);
        Assert.Equal(2, (await As(_main).ListGroupsAsync(_classId)).Count);
    }

    [Fact]
    public async Task Only_one_leader_per_group_and_promoting_demotes_previous_leader()
    {
        var g = await MakeGroupWithMembersAsync();
        Assert.Equal(_leader, g.Members.Single(m => m.Role == LecturerGroupRole.Leader).LecturerId);

        var after = await As(_main).SetMemberRoleAsync(g.Id, _support, LecturerGroupRole.Leader);
        Assert.Equal(_support, after.Members.Single(m => m.Role == LecturerGroupRole.Leader).LecturerId);
        Assert.Equal(LecturerGroupRole.Support, after.Members.Single(m => m.LecturerId == _leader).Role);

        var error = await Assert.ThrowsAsync<AppException>(() =>
            As(_main).SetMemberRoleAsync(g.Id, _support, LecturerGroupRole.Support));
        Assert.Equal(409, error.StatusCode);
        Assert.Single((await As(_main).ListGroupsAsync(_classId)).Single(x => x.Id == g.Id).Members,
            m => m.Role == LecturerGroupRole.Leader);
    }

    [Fact]
    public async Task Member_must_be_active_lecturer_and_not_already_in_group()
    {
        var g = await As(_main).CreateGroupAsync(_classId, CreateReq());
        var locked = AddLecturer("locked", active: false);
        var student = TestHelpers.AddUser(_db, "sv", "abc12345", UserRole.Student).Id;

        foreach (var id in new[] { locked, student, 99999 })
            Assert.Equal(400, (await Assert.ThrowsAsync<AppException>(() =>
                As(_main).AddMemberAsync(g.Id, new AddGroupMemberRequest { LecturerId = id }))).StatusCode);

        await As(_main).AddMemberAsync(g.Id, new AddGroupMemberRequest { LecturerId = _support });
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() =>
            As(_main).AddMemberAsync(g.Id, new AddGroupMemberRequest { LecturerId = _support }))).StatusCode);
        Assert.Equal(2, await _db.LecturerGroupMembers.CountAsync());
    }

    [Fact]
    public async Task Active_group_keeps_exactly_one_leader_and_inactive_group_without_leader_cannot_reactivate()
    {
        var g = await MakeGroupWithMembersAsync();
        var service = As(_main);

        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() =>
            service.RemoveMemberAsync(g.Id, _leader))).StatusCode);

        await service.SetGroupActiveAsync(g.Id, false);
        await service.RemoveMemberAsync(g.Id, _leader);
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() =>
            service.SetGroupActiveAsync(g.Id, true))).StatusCode);

        var restored = await service.SetMemberRoleAsync(g.Id, _support, LecturerGroupRole.Leader);
        Assert.Single(restored.Members, m => m.Role == LecturerGroupRole.Leader);
        Assert.True((await service.SetGroupActiveAsync(g.Id, true)).IsActive);
    }

    [Fact]
    public async Task Locked_member_cannot_be_promoted_to_leader()
    {
        var g = await MakeGroupWithMembersAsync();
        (await _db.Users.FindAsync(_support))!.IsActive = false;
        await _db.SaveChangesAsync();

        Assert.Equal(400, (await Assert.ThrowsAsync<AppException>(() =>
            As(_main).SetMemberRoleAsync(g.Id, _support, LecturerGroupRole.Leader))).StatusCode);
        Assert.Equal(_leader, (await As(_main).ListGroupsAsync(_classId)).Single().Members
            .Single(x => x.Role == LecturerGroupRole.Leader).LecturerId);
    }

    [Fact]
    public async Task Removing_or_disabling_assignment_revokes_only_that_access_path()
    {
        var first = await MakeGroupWithMembersAsync();
        var second = await As(_main).CreateGroupAsync(_classId, CreateReq("Nhóm B", _support));

        await As(_main).SetGroupActiveAsync(first.Id, false);
        Assert.Single((await As(_support).ListGroupsAsync(_classId)), x => x.Id == second.Id);

        await As(_main).SetGroupActiveAsync(first.Id, true);
        await As(_main).RemoveMemberAsync(first.Id, _support);
        Assert.NotNull(await As(_support).GetClassAsync(_classId));

        await As(_main).SetGroupActiveAsync(second.Id, false);
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() =>
            As(_support).GetClassAsync(_classId))).StatusCode);
    }

    [Fact]
    public async Task Lookup_rejects_group_from_another_class_and_inactive_actor_is_denied()
    {
        var admin = _db.Users.Single(u => u.Username == "admin").Id;
        var otherClass = new TopicClass
        {
            Code = "C2", Name = "Lớp 2", Semester = "HK1", AcademicYear = "2026",
            Status = ClassStatus.Open, MainLecturerId = _main, CreatedById = admin
        };
        _db.TopicClasses.Add(otherClass);
        await _db.SaveChangesAsync();
        var otherGroup = await As(_main).CreateGroupAsync(otherClass.Id, CreateReq("Nhóm lớp 2", _support));

        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() =>
            As(_main).LookupLecturersAsync(_classId, otherGroup.Id, null))).StatusCode);

        var inactive = AddLecturer("inactive-main", active: false);
        (await _db.TopicClasses.SingleAsync(c => c.Id == _classId)).MainLecturerId = inactive;
        await _db.SaveChangesAsync();
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() =>
            As(inactive).CreateGroupAsync(_classId, CreateReq("Không được")))).StatusCode);
    }

    [Fact]
    public async Task Mutations_are_audited_once_and_idempotent_status_does_not_duplicate_audit()
    {
        var group = await As(_main).CreateGroupAsync(_classId, CreateReq());
        await As(_main).SetGroupActiveAsync(group.Id, false);
        await As(_main).SetGroupActiveAsync(group.Id, false);

        Assert.Single(await _db.AuditLogs.Where(x => x.Action == "LECTURER_GROUP_CREATED").ToListAsync());
        Assert.Single(await _db.AuditLogs.Where(x => x.Action == "LECTURER_GROUP_DEACTIVATED").ToListAsync());
    }

    [Fact]
    public async Task Group_names_are_unique_per_class_and_added_member_is_notified()
    {
        var g = await As(_main).CreateGroupAsync(_classId, CreateReq("Nhóm A"));
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => As(_main).CreateGroupAsync(_classId, CreateReq("Nhóm A", _main)))).StatusCode);

        await As(_main).AddMemberAsync(g.Id, new AddGroupMemberRequest { LecturerId = _support });
        var n = Assert.Single(await _db.Notifications.Where(x => x.UserId == _support).ToListAsync());
        Assert.Equal(_support, n.UserId);

        var other = await As(_main).CreateGroupAsync(_classId, CreateReq("Nhóm B", _main));
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => As(_main).UpdateGroupAsync(other.Id, Req("Nhóm A")))).StatusCode);
        Assert.Equal("Nhóm B", (await As(_main).UpdateGroupAsync(other.Id, Req("Nhóm B"))).Name); // đổi mô tả/giữ tên không bị coi là trùng
    }

    [Fact]
    public async Task Group_with_topics_cannot_be_deleted_but_empty_group_can()
    {
        var g = await MakeGroupWithMembersAsync();
        _db.Topics.Add(new Topic { ClassId = _classId, LecturerGroupId = g.Id, Title = "T", Description = "D", CreatedById = _main });
        await _db.SaveChangesAsync();

        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => As(_main).DeleteGroupAsync(g.Id))).StatusCode);
        Assert.True((await As(_main).SetGroupActiveAsync(g.Id, false)).IsActive == false);

        var empty = new LecturerGroup { ClassId = _classId, Name = "Rỗng legacy", IsActive = false, CreatedById = _main };
        _db.LecturerGroups.Add(empty);
        await _db.SaveChangesAsync();
        await As(_main).DeleteGroupAsync(empty.Id);
        Assert.DoesNotContain(_db.LecturerGroups, x => x.Id == empty.Id);
    }

    [Fact]
    public async Task Closed_class_blocks_group_changes_but_still_readable()
    {
        var g = await MakeGroupWithMembersAsync();
        (await _db.TopicClasses.SingleAsync()).Status = ClassStatus.Closed;
        await _db.SaveChangesAsync();
        var s = As(_main);

        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => s.CreateGroupAsync(_classId, CreateReq("Mới")))).StatusCode);
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => s.UpdateGroupAsync(g.Id, Req("Sửa")))).StatusCode);
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => s.RemoveMemberAsync(g.Id, _support))).StatusCode);
        Assert.Equal(409, (await Assert.ThrowsAsync<AppException>(() => s.SetMemberRoleAsync(g.Id, _support, LecturerGroupRole.Leader))).StatusCode);
        Assert.NotEmpty(await s.ListGroupsAsync(_classId));
        var closed = await s.GetClassAsync(_classId);
        Assert.Equal(ClassStatus.Closed, closed.Status);
        Assert.False(closed.CanManageGroups);
    }

    [Fact]
    public async Task Lookup_excludes_current_members_and_locked_accounts()
    {
        var g = await MakeGroupWithMembersAsync();
        AddLecturer("khoa", active: false);

        var ids = (await As(_main).LookupLecturersAsync(_classId, g.Id, null)).Select(x => x.Id).ToList();
        Assert.Contains(_outsider, ids);
        Assert.Contains(_main, ids);
        Assert.DoesNotContain(_leader, ids);
        Assert.DoesNotContain(_support, ids);
        Assert.Single(await As(_main).LookupLecturersAsync(_classId, g.Id, "OUTSIDER"));
        Assert.DoesNotContain("KHOA", (await As(_main).LookupLecturersAsync(_classId, null, null)).Select(x => x.LecturerCode));
    }

    [Theory]
    [InlineData(ApprovalPolicy.GroupLeader, true, false, false)]
    [InlineData(ApprovalPolicy.AnyGroupMember, true, true, false)]
    [InlineData(ApprovalPolicy.MainLecturerOnly, false, false, false)]
    public async Task Review_permission_follows_class_approval_policy(ApprovalPolicy policy, bool leaderCan, bool supportCan, bool outsiderCan)
    {
        var g = await MakeGroupWithMembersAsync();
        (await _db.TopicClasses.SingleAsync()).ApprovalPolicy = policy;
        await _db.SaveChangesAsync();

        Assert.True((await new LecturerAccess(_db, new FakeUser(_main)).ForClassAsync(_classId)).CanReview(g.Id)); // phụ trách chính luôn có quyền
        Assert.Equal(leaderCan, (await new LecturerAccess(_db, new FakeUser(_leader)).ForClassAsync(_classId)).CanReview(g.Id));
        Assert.Equal(supportCan, (await new LecturerAccess(_db, new FakeUser(_support)).ForClassAsync(_classId)).CanReview(g.Id));
        Assert.False(outsiderCan);
        // Giảng viên hỗ trợ luôn được sửa chủ đề và cập nhật tiến độ trong nhóm của mình, nhưng không quản lý nhóm.
        var sup = await new LecturerAccess(_db, new FakeUser(_support)).ForClassAsync(_classId);
        Assert.True(sup.CanEditTopics(g.Id) && sup.CanUpdateProgress(g.Id));
        Assert.False(sup.CanManageGroups);
        Assert.False(sup.CanEditTopics(g.Id + 100));
    }
}
