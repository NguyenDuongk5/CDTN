using CDTN.BLL.Common;
using CDTN.BLL.Students;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.Tests;

file sealed class ScopeUser(int id, UserRole role) : ICurrentUser
{
    public bool IsAuthenticated => true;
    public int UserId => id;
    public UserRole Role => role;
}

public sealed class ClassViewAccessTests
{
    private readonly AppDbContext _db = TestHelpers.NewDb();
    private readonly int _admin;
    private readonly int _main;
    private readonly int _assigned;
    private readonly int _outsider;
    private readonly int _student;
    private readonly int _removedStudent;
    private readonly int _sameFacultyStudent;
    private readonly int _faculty;
    private readonly TopicClass _legacy;
    private readonly TopicClass _visible;

    public ClassViewAccessTests()
    {
        var faculty = new Faculty { Code = "CNTT", Name = "Công nghệ thông tin" };
        _db.Faculties.Add(faculty);
        _db.SaveChanges();
        _faculty = faculty.Id;

        _admin = AddUser("admin", UserRole.Admin).Id;
        _main = AddLecturer("main");
        _assigned = AddLecturer("assigned");
        _outsider = AddLecturer("outsider");
        _student = AddStudent("student");
        _removedStudent = AddStudent("removed");
        _sameFacultyStudent = AddStudent("same-faculty");

        _legacy = NewClass("LEGACY", null, _main);
        _visible = NewClass("VISIBLE", _faculty, _main);
        var hidden = NewClass("HIDDEN", _faculty, null);
        _db.TopicClasses.AddRange(_legacy, _visible, hidden);
        _db.SaveChanges();

        var group = new LecturerGroup
            { ClassId = _visible.Id, Name = "Nhóm GV", IsActive = true, CreatedById = _main };
        _db.LecturerGroups.Add(group);
        _db.SaveChanges();
        _db.LecturerGroupMembers.Add(new LecturerGroupMember
            { GroupId = group.Id, LecturerId = _assigned, Role = LecturerGroupRole.Support, AssignedById = _main, AssignedAt = DateTime.UtcNow });
        _db.ClassStudents.AddRange(
            new ClassStudent { ClassId = _visible.Id, StudentId = _student, AddedById = _admin, AddedAt = DateTime.UtcNow },
            new ClassStudent { ClassId = _visible.Id, StudentId = _removedStudent, AddedById = _admin, AddedAt = DateTime.UtcNow.AddDays(-1), RemovedAt = DateTime.UtcNow, RemovedById = _admin });
        _db.SaveChanges();
    }

    [Fact]
    public async Task Admin_sees_all_and_lecturers_see_only_main_or_active_assignment()
    {
        Assert.Equal(3, await (await Access(_admin, UserRole.Admin).VisibleClassesAsync()).CountAsync());
        Assert.Equal(2, await (await Access(_main, UserRole.Lecturer).VisibleClassesAsync()).CountAsync());
        Assert.Equal(_visible.Id, await (await Access(_assigned, UserRole.Lecturer).VisibleClassesAsync()).Select(c => c.Id).SingleAsync());
        Assert.Empty(await (await Access(_outsider, UserRole.Lecturer).VisibleClassesAsync()).ToListAsync());

        var group = await _db.LecturerGroups.SingleAsync();
        group.IsActive = false;
        await _db.SaveChangesAsync();
        Assert.Empty(await (await Access(_assigned, UserRole.Lecturer).VisibleClassesAsync()).ToListAsync());
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => Access(_assigned, UserRole.Lecturer)
            .RequireVisibleAsync(_visible.Id))).StatusCode);
    }

    [Fact]
    public async Task Student_list_filters_before_count_and_does_not_grant_access_by_faculty()
    {
        var service = StudentService(_student);
        var page = await service.ListAsync(new StudentClassListQuery { Page = 1, PageSize = 1 });
        Assert.Equal(1, page.Total);
        Assert.Equal(_visible.Id, Assert.Single(page.Items).Id);
        Assert.Equal(_faculty, page.Items[0].FacultyId);

        Assert.Empty((await StudentService(_removedStudent).ListAsync(new StudentClassListQuery())).Items);
        Assert.Empty((await StudentService(_sameFacultyStudent).ListAsync(new StudentClassListQuery())).Items);
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => StudentService(_sameFacultyStudent)
            .GetAsync(_visible.Id))).StatusCode);
    }

    [Fact]
    public async Task Legacy_class_without_faculty_is_readable_when_relationship_grants_access()
    {
        _db.ClassStudents.Add(new ClassStudent
            { ClassId = _legacy.Id, StudentId = _student, AddedById = _admin, AddedAt = DateTime.UtcNow });
        await _db.SaveChangesAsync();
        var dto = await StudentService(_student).GetAsync(_legacy.Id);
        Assert.Null(dto.FacultyId);
        Assert.Null(dto.FacultyName);
    }

    [Fact]
    public async Task Inactive_account_is_denied_even_when_relationship_exists()
    {
        var user = await _db.Users.FindAsync(_student);
        user!.IsActive = false;
        await _db.SaveChangesAsync();
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => StudentService(_student)
            .ListAsync(new StudentClassListQuery()))).StatusCode);
    }

    private ClassViewAccess Access(int id, UserRole role) => new(_db, new ScopeUser(id, role));

    private StudentClassService StudentService(int id)
    {
        var user = new ScopeUser(id, UserRole.Student);
        return new StudentClassService(_db, user, new ClassViewAccess(_db, user));
    }

    private User AddUser(string username, UserRole role)
    {
        var user = TestHelpers.AddUser(_db, username, "abc12345", role);
        user.FacultyId = _faculty;
        _db.SaveChanges();
        return user;
    }

    private int AddLecturer(string username)
    {
        var user = AddUser(username, UserRole.Lecturer);
        _db.Lecturers.Add(new Lecturer { UserId = user.Id, LecturerCode = username.ToUpperInvariant() });
        _db.SaveChanges();
        return user.Id;
    }

    private int AddStudent(string username)
    {
        var user = AddUser(username, UserRole.Student);
        _db.Students.Add(new Student { UserId = user.Id, StudentCode = username.ToUpperInvariant() });
        _db.SaveChanges();
        return user.Id;
    }

    private TopicClass NewClass(string code, int? facultyId, int? main) => new()
    {
        Code = code, Name = code, Semester = "HK1", AcademicYear = "2026", FacultyId = facultyId,
        MainLecturerId = main, Status = ClassStatus.Open, CreatedById = _admin
    };
}
