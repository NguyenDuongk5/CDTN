using CDTN.BLL.Admin;
using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.Tests;

file sealed class FakeAdmin(int id) : ICurrentUser
{
    public bool IsAuthenticated => true;
    public int UserId => id;
    public UserRole Role => UserRole.Admin;
}

file sealed class FakeStudent(int id) : ICurrentUser
{
    public bool IsAuthenticated => true;
    public int UserId => id;
    public UserRole Role => UserRole.Student;
}

public class AccountServiceTests
{
    private readonly AppDbContext _db = TestHelpers.NewDb();
    private readonly FakeClock _clock = new(new DateTime(2026, 10, 22, 8, 0, 0, DateTimeKind.Utc));
    private readonly AccountService _sut;
    private readonly int _facultyId;

    public AccountServiceTests()
    {
        var faculty = new Faculty { Code = "CNTT", Name = "Công nghệ thông tin" };
        _db.Faculties.Add(faculty);
        _db.SaveChanges();
        _facultyId = faculty.Id;
        _sut = new AccountService(_db, TestHelpers.Hasher, _clock, new FakeAdmin(1));
    }

    private CreateLecturerRequest Lecturer(string username = "gv001", string code = "GV001", string? email = null) =>
        new() { Username = username, FullName = "Nguyễn Văn A", LecturerCode = code, Email = email, FacultyId = _facultyId };

    private CreateStudentRequest Student(string username, string code) =>
        new() { Username = username, FullName = username, StudentCode = code, FacultyId = _facultyId };

    [Fact]
    public async Task Create_lecturer_hashes_temp_password_and_requires_change()
    {
        var result = await _sut.CreateLecturerAsync(Lecturer(), default);

        Assert.Empty(CDTN.BLL.Auth.PasswordPolicy.Validate(result.TemporaryPassword));
        var user = await _db.Users.SingleAsync();
        Assert.Equal(UserRole.Lecturer, user.Role);
        Assert.True(user.MustChangePassword);
        Assert.NotEqual(result.TemporaryPassword, user.PasswordHash);
        Assert.True(TestHelpers.Hasher.Verify(result.TemporaryPassword, user.PasswordHash));
        Assert.Equal(_facultyId, result.Account.FacultyId);
        Assert.Equal("CNTT", result.Account.FacultyCode);
    }

    [Fact]
    public async Task Duplicate_username_code_and_email_are_rejected_with_field_errors()
    {
        await _sut.CreateLecturerAsync(Lecturer(email: "A@x.vn"), default);

        var byName = await Assert.ThrowsAsync<AppException>(() => _sut.CreateLecturerAsync(Lecturer(code: "GV002"), default));
        var byCode = await Assert.ThrowsAsync<AppException>(() => _sut.CreateLecturerAsync(Lecturer("gv002"), default));
        var byEmail = await Assert.ThrowsAsync<AppException>(() => _sut.CreateLecturerAsync(Lecturer("gv003", "GV003", "a@X.vn"), default));

        Assert.All([byName, byCode, byEmail], e => Assert.Equal(409, e.StatusCode));
        Assert.Contains("username", byName.Errors!.Keys);
        Assert.Contains("lecturerCode", byCode.Errors!.Keys);
        Assert.Contains("email", byEmail.Errors!.Keys);
        Assert.Equal(1, await _db.Users.CountAsync());
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("có dấu")]
    [InlineData("a b c")]
    public async Task Invalid_username_is_rejected(string username)
    {
        var e = await Assert.ThrowsAsync<AppException>(() => _sut.CreateLecturerAsync(Lecturer(username), default));
        Assert.Equal(400, e.StatusCode);
    }

    [Fact]
    public async Task List_filters_by_role_keyword_and_pages()
    {
        for (var i = 1; i <= 5; i++)
            await _sut.CreateStudentAsync(Student($"sv{i}", $"S{i}"), default);
        await _sut.CreateLecturerAsync(Lecturer(), default);

        var all = await _sut.ListStudentsAsync(new AccountListQuery { PageSize = 2, Page = 3 }, default);
        Assert.Equal(5, all.Total);
        Assert.Single(all.Items);

        var found = await _sut.ListStudentsAsync(new AccountListQuery { Keyword = "S3" }, default);
        Assert.Equal("sv3", Assert.Single(found.Items).Username);
        Assert.Empty((await _sut.ListStudentsAsync(new AccountListQuery { Keyword = "GV001" }, default)).Items);
    }

    [Fact]
    public async Task Lock_revokes_sessions_and_reset_password_forces_change_and_invalidates_tokens()
    {
        var created = await _sut.CreateStudentAsync(Student("sv1", "S1"), default);
        var id = created.Account.Id;
        _db.RefreshTokens.Add(new RefreshToken { UserId = id, TokenHash = new string('a', 64), ExpiresAt = DateTime.UtcNow.AddDays(1) });
        await _db.SaveChangesAsync();
        var before = (await _db.Users.FindAsync(id))!.PasswordChangedAt;

        await _sut.SetActiveAsync(id, false);
        Assert.False((await _db.Users.FindAsync(id))!.IsActive);
        Assert.NotNull((await _db.RefreshTokens.SingleAsync()).RevokedAt);

        await _sut.SetActiveAsync(id, true);
        _clock.Advance(TimeSpan.FromMinutes(5));
        var reset = await _sut.ResetPasswordAsync(id);
        var user = (await _db.Users.FindAsync(id))!;
        Assert.True(user.MustChangePassword);
        Assert.True(TestHelpers.Hasher.Verify(reset.TemporaryPassword, user.PasswordHash));
        Assert.NotEqual(before, user.PasswordChangedAt);
    }

    [Fact]
    public async Task Admin_accounts_cannot_be_locked_or_reset_through_this_service()
    {
        var admin = TestHelpers.AddUser(_db, "admin", "abc12345", UserRole.Admin);
        await Assert.ThrowsAsync<AppException>(() => _sut.SetActiveAsync(admin.Id, false));
        await Assert.ThrowsAsync<AppException>(() => _sut.ResetPasswordAsync(admin.Id));
    }

    [Fact]
    public async Task Cannot_lock_main_lecturer_of_open_class()
    {
        var gv = (await _sut.CreateLecturerAsync(Lecturer(), default)).Account;
        _db.TopicClasses.Add(new TopicClass
        {
            Code = "C1", Name = "C", Semester = "1", AcademicYear = "2026", MainLecturerId = gv.Id,
            Status = ClassStatus.Open, CreatedById = gv.Id
        });
        await _db.SaveChangesAsync();

        var e = await Assert.ThrowsAsync<AppException>(() => _sut.SetActiveAsync(gv.Id, false));
        Assert.Equal(ErrorCodes.InUse, e.Code);
        Assert.True((await _db.Users.FindAsync(gv.Id))!.IsActive);
    }

    [Fact]
    public async Task Create_requires_an_existing_faculty_for_lecturer_and_student()
    {
        var missing = Lecturer("gv-missing", "GV-MISSING");
        missing.FacultyId = null;
        var missingError = await Assert.ThrowsAsync<AppException>(() => _sut.CreateLecturerAsync(missing));
        Assert.Equal(ErrorCodes.ValidationFailed, missingError.Code);
        Assert.Contains("facultyId", missingError.Errors!.Keys);

        var invalid = Student("sv-invalid", "SV-INVALID");
        invalid.FacultyId = 99999;
        var invalidError = await Assert.ThrowsAsync<AppException>(() => _sut.CreateStudentAsync(invalid));
        Assert.Equal(ErrorCodes.InvalidReference, invalidError.Code);
        Assert.Contains("facultyId", invalidError.Errors!.Keys);
        Assert.Empty(await _db.Users.Where(u => u.Username.Contains("missing") || u.Username.Contains("invalid")).ToListAsync());
    }

    [Fact]
    public async Task Admin_update_changes_faculty_and_legacy_account_without_faculty_remains_readable()
    {
        var legacy = TestHelpers.AddUser(_db, "legacy", "abc12345", UserRole.Lecturer);
        _db.Lecturers.Add(new Lecturer { UserId = legacy.Id, LecturerCode = "LEGACY" });
        var other = new Faculty { Code = "KT", Name = "Kinh tế" };
        _db.Faculties.Add(other);
        await _db.SaveChangesAsync();

        var before = await _sut.GetLecturerAsync(legacy.Id);
        Assert.Null(before.FacultyId);
        Assert.Null(before.FacultyCode);

        var updated = await _sut.UpdateLecturerAsync(legacy.Id, new UpdateLecturerRequest
        {
            FullName = legacy.FullName,
            LecturerCode = "LEGACY",
            FacultyId = other.Id
        });
        Assert.Equal(other.Id, updated.FacultyId);
        Assert.Equal("KT", updated.FacultyCode);
    }
}

public class FacultyServiceTests
{
    private readonly AppDbContext _db = TestHelpers.NewDb();
    private readonly FacultyService _sut;

    public FacultyServiceTests() => _sut = new FacultyService(_db, new FakeAdmin(1));

    [Fact]
    public async Task Admin_service_creates_lists_and_updates_faculties()
    {
        var created = await _sut.CreateAsync(new CreateFacultyRequest { Code = " cntt ", Name = " Công nghệ thông tin " });
        Assert.Equal("CNTT", created.Code);
        Assert.Equal("Công nghệ thông tin", created.Name);
        Assert.Equal(created.Id, Assert.Single(await _sut.ListAsync()).Id);

        var updated = await _sut.UpdateAsync(created.Id, new UpdateFacultyRequest { Code = "it", Name = "Công nghệ số" });
        Assert.Equal(("IT", "Công nghệ số"), (updated.Code, updated.Name));
    }

    [Fact]
    public async Task Duplicate_or_missing_faculty_is_rejected()
    {
        await _sut.CreateAsync(new CreateFacultyRequest { Code = "CNTT", Name = "Công nghệ thông tin" });
        var duplicate = await Assert.ThrowsAsync<AppException>(() =>
            _sut.CreateAsync(new CreateFacultyRequest { Code = "cntt", Name = "Khoa khác" }));
        Assert.Equal(ErrorCodes.Duplicate, duplicate.Code);

        var missing = await Assert.ThrowsAsync<AppException>(() =>
            _sut.UpdateAsync(99999, new UpdateFacultyRequest { Code = "KT", Name = "Kinh tế" }));
        Assert.Equal(404, missing.StatusCode);
    }

    [Fact]
    public async Task Non_admin_cannot_create_or_update_faculty_or_assign_faculty_through_account_service()
    {
        var faculty = new Faculty { Code = "CNTT", Name = "Công nghệ thông tin" };
        _db.Faculties.Add(faculty);
        await _db.SaveChangesAsync();
        var student = new FakeStudent(99);
        var faculties = new FacultyService(_db, student);
        var accounts = new AccountService(_db, TestHelpers.Hasher, TimeProvider.System, student);

        var createFaculty = await Assert.ThrowsAsync<AppException>(() => faculties.CreateAsync(
            new CreateFacultyRequest { Code = "KT", Name = "Kinh tế" }));
        Assert.Equal(403, createFaculty.StatusCode);

        var assignFaculty = await Assert.ThrowsAsync<AppException>(() => accounts.CreateStudentAsync(
            new CreateStudentRequest
            {
                Username = "sv001", FullName = "Sinh viên", StudentCode = "SV001", FacultyId = faculty.Id
            }));
        Assert.Equal(403, assignFaculty.StatusCode);
        Assert.Empty(_db.Users);
    }
}

public class ClassServiceTests
{
    private readonly AppDbContext _db = TestHelpers.NewDb();
    private readonly ClassService _sut;
    private readonly int _adminId;
    private readonly int _lecturerId;
    private readonly int _facultyId;

    public ClassServiceTests()
    {
        _adminId = TestHelpers.AddUser(_db, "admin", "abc12345", UserRole.Admin).Id;
        _lecturerId = AddLecturer("gv1").Id;
        var faculty = new Faculty { Code = "CNTT", Name = "Công nghệ thông tin" };
        _db.Faculties.Add(faculty);
        _db.SaveChanges();
        _facultyId = faculty.Id;
        _sut = new ClassService(_db, new FakeAdmin(_adminId), new FakeClock(new DateTime(2026, 10, 22, 8, 0, 0, DateTimeKind.Utc)));
    }

    private User AddLecturer(string username, bool active = true)
    {
        var u = TestHelpers.AddUser(_db, username, "abc12345", UserRole.Lecturer, active);
        _db.Lecturers.Add(new Lecturer { UserId = u.Id, LecturerCode = username.ToUpperInvariant() });
        _db.SaveChanges();
        return u;
    }

    private int AddStudent(string username, bool active = true)
    {
        var u = TestHelpers.AddUser(_db, username, "abc12345", UserRole.Student, active);
        _db.Students.Add(new Student { UserId = u.Id, StudentCode = username.ToUpperInvariant() });
        _db.SaveChanges();
        return u.Id;
    }

    private CreateClassRequest NewClass(string code = "CD01", int? lecturer = null) => new()
    {
        Code = code, Name = "Chuyên đề 1", Semester = "HK1", AcademicYear = "2026-2027",
        FacultyId = _facultyId,
        RegistrationStart = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc),
        RegistrationEnd = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
        MainLecturerId = lecturer
    };

    [Fact]
    public async Task Create_starts_as_draft_and_rejects_duplicate_code()
    {
        var c = await _sut.CreateAsync(NewClass());
        Assert.Equal(ClassStatus.Draft, c.Status);
        Assert.Equal(_adminId, (await _db.TopicClasses.SingleAsync()).CreatedById);
        await Assert.ThrowsAsync<AppException>(() => _sut.CreateAsync(NewClass()));
    }

    [Fact]
    public async Task Open_requires_main_lecturer_and_registration_period()
    {
        var c = await _sut.CreateAsync(new CreateClassRequest
            { Code = "X", Name = "X", Semester = "1", AcademicYear = "2026", FacultyId = _facultyId });
        var e = await Assert.ThrowsAsync<AppException>(() => _sut.OpenAsync(c.Id));
        Assert.Equal(400, e.StatusCode);
        Assert.Contains("mainLecturerId", e.Errors!.Keys);
        Assert.Contains("registrationEnd", e.Errors.Keys);

        var ok = await _sut.CreateAsync(NewClass("OK", _lecturerId));
        Assert.Equal(ClassStatus.Open, (await _sut.OpenAsync(ok.Id)).Status);
        await Assert.ThrowsAsync<AppException>(() => _sut.OpenAsync(ok.Id));
    }

    [Fact]
    public async Task Lock_and_unlock_are_idempotent_and_locked_class_can_close()
    {
        var created = await _sut.CreateAsync(NewClass("LOCK", _lecturerId));
        await _sut.OpenAsync(created.Id);

        var locked = await _sut.LockAsync(created.Id);
        Assert.True(locked.Changed);
        Assert.Equal(ClassStatus.Locked, locked.Class.Status);
        Assert.False((await _sut.LockAsync(created.Id)).Changed);

        var unlocked = await _sut.UnlockAsync(created.Id);
        Assert.True(unlocked.Changed);
        Assert.Equal(ClassStatus.Open, unlocked.Class.Status);
        Assert.False((await _sut.UnlockAsync(created.Id)).Changed);

        await _sut.LockAsync(created.Id);
        Assert.Equal(ClassStatus.Closed, (await _sut.CloseAsync(created.Id)).Class.Status);
        Assert.Equal(2, await _db.AuditLogs.CountAsync(a => a.Action == "CLASS_LOCKED"));
        Assert.Equal(1, await _db.AuditLogs.CountAsync(a => a.Action == "CLASS_UNLOCKED"));
    }

    [Fact]
    public async Task Main_lecturer_must_be_active_lecturer_and_changes_are_audited()
    {
        var c = await _sut.CreateAsync(NewClass());
        var locked = AddLecturer("gv2", active: false).Id;
        var student = AddStudent("sv1");

        await Assert.ThrowsAsync<AppException>(() => _sut.SetMainLecturerAsync(c.Id, locked));
        await Assert.ThrowsAsync<AppException>(() => _sut.SetMainLecturerAsync(c.Id, student));
        await Assert.ThrowsAsync<AppException>(() => _sut.SetMainLecturerAsync(c.Id, 9999));

        var second = AddLecturer("gv3").Id;
        await _sut.SetMainLecturerAsync(c.Id, _lecturerId);
        await _sut.SetMainLecturerAsync(c.Id, second);
        await _sut.SetMainLecturerAsync(c.Id, second); // không đổi => không ghi nhật ký

        var logs = await _db.AuditLogs.Where(a => a.Action == "CLASS_MAIN_LECTURER_CHANGED").ToListAsync();
        Assert.Equal(2, logs.Count);
        Assert.All(logs, l => Assert.Equal(_adminId, l.ActorUserId));
        Assert.Equal(second, (await _db.TopicClasses.SingleAsync()).MainLecturerId);
    }

    [Fact]
    public async Task Students_can_be_added_removed_and_restored_without_losing_history()
    {
        var c = await _sut.CreateAsync(NewClass());
        var s1 = AddStudent("sv1");
        var s2 = AddStudent("sv2");

        var r1 = await _sut.AddStudentsAsync(c.Id, [s1, s2, s1]);
        Assert.Equal((2, 0, 0), (r1.Added, r1.Restored, r1.AlreadyInClass));
        Assert.Equal((0, 0, 2), Triple(await _sut.AddStudentsAsync(c.Id, [s1, s2])));

        await _sut.RemoveStudentAsync(c.Id, s1);
        var list = await _sut.ListStudentsAsync(c.Id, new ClassStudentListQuery());
        Assert.Equal(s2, Assert.Single(list.Items).StudentId);
        Assert.Equal(2, await _db.ClassStudents.CountAsync()); // vẫn giữ dòng đã gỡ

        Assert.Equal((0, 1, 0), Triple(await _sut.AddStudentsAsync(c.Id, [s1])));
        Assert.Equal(2, await _db.ClassStudents.CountAsync());
        Assert.Equal(2, (await _sut.GetAsync(c.Id)).StudentCount);
        await Assert.ThrowsAsync<AppException>(() => _sut.RemoveStudentAsync(c.Id, 9999));

        static (int, int, int) Triple(AddStudentsResult r) => (r.Added, r.Restored, r.AlreadyInClass);
    }

    [Fact]
    public async Task Add_students_rejects_missing_locked_or_non_student_accounts_atomically()
    {
        var c = await _sut.CreateAsync(NewClass());
        var good = AddStudent("sv1");
        var locked = AddStudent("sv2", active: false);

        await Assert.ThrowsAsync<AppException>(() => _sut.AddStudentsAsync(c.Id, [good, locked]));
        await Assert.ThrowsAsync<AppException>(() => _sut.AddStudentsAsync(c.Id, [good, _lecturerId]));
        Assert.Empty(_db.ClassStudents);
    }

    [Fact]
    public async Task Cannot_remove_student_who_is_in_a_group()
    {
        var c = await _sut.CreateAsync(NewClass());
        var s = AddStudent("sv1");
        await _sut.AddStudentsAsync(c.Id, [s]);
        var g = new StudentGroup { ClassId = c.Id, Name = "N1", LeaderStudentId = s };
        _db.StudentGroups.Add(g);
        await _db.SaveChangesAsync();
        _db.StudentGroupMembers.Add(new StudentGroupMember { GroupId = g.Id, ClassId = c.Id, StudentId = s, JoinedAt = DateTime.UtcNow });
        await _db.SaveChangesAsync();

        var e = await Assert.ThrowsAsync<AppException>(() => _sut.RemoveStudentAsync(c.Id, s));
        Assert.Equal(ErrorCodes.InUse, e.Code);
        Assert.Single(await _db.ClassStudents.Where(x => x.RemovedAt == null).ToListAsync());
    }

    [Fact]
    public async Task Cannot_shrink_max_group_size_below_existing_group()
    {
        var c = await _sut.CreateAsync(NewClass());
        var ids = new[] { AddStudent("sv1"), AddStudent("sv2"), AddStudent("sv3") };
        await _sut.AddStudentsAsync(c.Id, ids);
        var g = new StudentGroup { ClassId = c.Id, Name = "N1", LeaderStudentId = ids[0] };
        _db.StudentGroups.Add(g);
        await _db.SaveChangesAsync();
        foreach (var s in ids)
            _db.StudentGroupMembers.Add(new StudentGroupMember { GroupId = g.Id, ClassId = c.Id, StudentId = s, JoinedAt = DateTime.UtcNow });
        await _db.SaveChangesAsync();

        UpdateClassRequest Req(int max) => new()
        {
            Code = "CD01", Name = "N", Semester = "HK1", AcademicYear = "2026", MinGroupSize = 1, MaxGroupSize = max,
            FacultyId = _facultyId,
            RegistrationStart = NewClass().RegistrationStart, RegistrationEnd = NewClass().RegistrationEnd
        };

        var e = await Assert.ThrowsAsync<AppException>(() => _sut.UpdateAsync(c.Id, Req(2)));
        Assert.Equal(ErrorCodes.InUse, e.Code);
        Assert.Equal(3, (await _sut.UpdateAsync(c.Id, Req(3))).MaxGroupSize);
    }

    [Fact]
    public async Task Close_cancels_pending_requests_and_invitations_notifies_and_keeps_history()
    {
        var c = await _sut.CreateAsync(NewClass("CL", _lecturerId));
        await _sut.OpenAsync(c.Id);
        var s1 = AddStudent("sv1");
        var s2 = AddStudent("sv2");
        await _sut.AddStudentsAsync(c.Id, [s1, s2]);

        var lg = new LecturerGroup { ClassId = c.Id, Name = "GV", CreatedById = _adminId };
        var sg = new StudentGroup { ClassId = c.Id, Name = "N1", LeaderStudentId = s1 };
        _db.AddRange(lg, sg);
        await _db.SaveChangesAsync();
        _db.StudentGroupMembers.Add(new StudentGroupMember { GroupId = sg.Id, ClassId = c.Id, StudentId = s1, JoinedAt = DateTime.UtcNow });
        _db.TopicRequests.Add(new TopicRequest
        {
            ClassId = c.Id, StudentGroupId = sg.Id, LecturerGroupId = lg.Id, Type = RequestType.Proposal,
            ProposedTitle = "Đề tài", SubmittedById = s1, Status = RequestStatus.Pending
        });
        _db.StudentGroupInvitations.Add(new StudentGroupInvitation
        {
            GroupId = sg.Id, ClassId = c.Id, InvitedStudentId = s2, InvitedById = s1, Status = InvitationStatus.Pending
        });
        await _db.SaveChangesAsync();

        var result = await _sut.CloseAsync(c.Id);

        Assert.Equal(ClassStatus.Closed, result.Class.Status);
        Assert.Equal((1, 1), (result.CancelledRequests, result.CancelledInvitations));
        var req = await _db.TopicRequests.SingleAsync();
        Assert.Equal((RequestStatus.Cancelled, RequestClosedReason.ClassClosed), (req.Status, req.ClosedReason));
        Assert.Equal(InvitationStatus.Cancelled, (await _db.StudentGroupInvitations.SingleAsync()).Status);
        Assert.Equal(s1, (await _db.Notifications.SingleAsync()).UserId);

        // Lớp đã đóng: chỉ xem, không sửa, không mở lại, không thêm/gỡ SV hay đổi GV.
        await Assert.ThrowsAsync<AppException>(() => _sut.OpenAsync(c.Id));
        await Assert.ThrowsAsync<AppException>(() => _sut.CloseAsync(c.Id));
        await Assert.ThrowsAsync<AppException>(() => _sut.AddStudentsAsync(c.Id, [AddStudent("sv3")]));
        await Assert.ThrowsAsync<AppException>(() => _sut.RemoveStudentAsync(c.Id, s2));
        await Assert.ThrowsAsync<AppException>(() => _sut.SetMainLecturerAsync(c.Id, AddLecturer("gv9").Id));
        Assert.Single(await _db.TopicRequests.ToListAsync());
    }

    [Fact]
    public async Task List_filters_by_status_and_keyword()
    {
        await _sut.CreateAsync(NewClass("AAA"));
        var open = await _sut.CreateAsync(NewClass("BBB", _lecturerId));
        await _sut.OpenAsync(open.Id);

        Assert.Equal("BBB", Assert.Single((await _sut.ListAsync(new ClassListQuery { Status = ClassStatus.Open })).Items).Code);
        Assert.Equal("AAA", Assert.Single((await _sut.ListAsync(new ClassListQuery { Keyword = "AA" })).Items).Code);
        Assert.Equal(2, (await _sut.ListAsync(new ClassListQuery())).Total);
    }

    [Fact]
    public async Task Create_and_update_require_existing_faculty_but_legacy_class_remains_readable()
    {
        var missing = NewClass("NOFAC");
        missing.FacultyId = null;
        var missingError = await Assert.ThrowsAsync<AppException>(() => _sut.CreateAsync(missing));
        Assert.Equal(ErrorCodes.InvalidReference, missingError.Code);
        Assert.Contains("facultyId", missingError.Errors!.Keys);

        var invalid = NewClass("BADFAC");
        invalid.FacultyId = 99999;
        var invalidError = await Assert.ThrowsAsync<AppException>(() => _sut.CreateAsync(invalid));
        Assert.Equal(ErrorCodes.InvalidReference, invalidError.Code);

        var legacy = new TopicClass
        {
            Code = "LEGACY", Name = "Lớp cũ", Semester = "HK1", AcademicYear = "2025", CreatedById = _adminId
        };
        _db.TopicClasses.Add(legacy);
        await _db.SaveChangesAsync();

        var read = await _sut.GetAsync(legacy.Id);
        Assert.Null(read.FacultyId);
        Assert.Null(read.FacultyCode);

        var update = NewClass("LEGACY");
        update.FacultyId = null;
        var updateError = await Assert.ThrowsAsync<AppException>(() => _sut.UpdateAsync(legacy.Id, update));
        Assert.Contains("facultyId", updateError.Errors!.Keys);

        // Các thao tác độc lập không bắt buộc bổ sung khoa.
        Assert.Equal(_lecturerId, (await _sut.SetMainLecturerAsync(legacy.Id, _lecturerId)).MainLecturerId);
    }
}
