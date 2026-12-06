using System.Reflection;
using System.Text.Json;
using CDTN.BLL.Common;
using CDTN.BLL.Auth;
using CDTN.BLL.Reservations;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MySqlConnector;

const string expected = "cdtn_faculty_test_20261101155931";
const string password = "Flow5I4!2026";
var mode = args.FirstOrDefault() ?? "seed";
var config = new ConfigurationBuilder().AddUserSecrets(Assembly.GetExecutingAssembly(), false).Build();
var raw = config.GetConnectionString("FacultyIntegrationTest") ?? throw new Exception("Missing FacultyIntegrationTest");
var cs = new MySqlConnectionStringBuilder(raw);
await using (var connection = new MySqlConnection(cs.ConnectionString))
{
    await connection.OpenAsync();
    await using var command = connection.CreateCommand();
    command.CommandText = "SELECT DATABASE()";
    var selected = Convert.ToString(await command.ExecuteScalarAsync());
    if (!string.Equals(selected, expected, StringComparison.OrdinalIgnoreCase) || string.Equals(selected, "cdtn", StringComparison.OrdinalIgnoreCase))
        throw new Exception("SELECT DATABASE() safety check failed");
    Console.WriteLine("DATABASE_VERIFIED=" + selected);
}
var options = new DbContextOptionsBuilder<AppDbContext>().UseMySql(cs.ConnectionString, DbSetup.ServerVersion).UseSnakeCaseNamingConvention().Options;

await using (var check = new AppDbContext(options))
{
    if ((await check.Database.GetPendingMigrationsAsync()).Any()) throw new Exception("Pending migrations");
    Console.WriteLine("PROPOSAL_5=" + JsonSerializer.Serialize(await Proposal5(check)));
}

if (mode == "seed") await Seed(options);
else if (mode == "seed-extension") await SeedExtension(options);
else if (mode == "due") await Due(options, int.Parse(args[1]));
else if (mode == "future") await Future(options, int.Parse(args[1]));
else if (mode == "process") await Process(options);
else if (mode == "inspect") await Inspect(options, args[1]);
else if (mode == "inspect-extension") await InspectExtension(options, args[1]);
else throw new Exception("Unknown mode");

static async Task<object?> Proposal5(AppDbContext db) => await db.TopicRequests.AsNoTracking().Where(x => x.Id == 5).Select(x => new { x.Id, x.Status, x.TopicId, x.StudentGroupId, x.UpdatedAt }).SingleOrDefaultAsync();

static async Task Seed(DbContextOptions<AppDbContext> options)
{
    await using var db = new AppDbContext(options);
    var now = DateTime.UtcNow;
    var prefix = "ui5i4" + now.ToString("yyyyMMddHHmmssfff");
    var faculty = await db.Faculties.OrderBy(x => x.Id).Select(x => x.Id).FirstAsync();
    var existingAdmin = await db.Users.Where(x => x.Role == UserRole.Admin).OrderBy(x => x.Id).FirstAsync();
    var hasher = new BCryptPasswordHasher(4);
    User U(string suffix, UserRole role) => new() { Username = prefix + suffix, PasswordHash = hasher.Hash(password), FullName = prefix + suffix, Role = role, FacultyId = role == UserRole.Admin ? null : faculty, IsActive = true, MustChangePassword = false, PasswordChangedAt = now };
    var admin = U("admin", UserRole.Admin); var main = U("main", UserRole.Lecturer);
    var deadline = U("deadline", UserRole.Student); var noDeadline = U("null", UserRole.Student); var manual = U("manual", UserRole.Student);
    db.Users.AddRange(admin, main, deadline, noDeadline, manual); await db.SaveChangesAsync();
    db.Lecturers.Add(new Lecturer { UserId = main.Id, LecturerCode = prefix + "M" });
    foreach (var s in new[] { deadline, noDeadline, manual }) db.Students.Add(new Student { UserId = s.Id, StudentCode = prefix + s.Id });
    await db.SaveChangesAsync();
    TopicClass C(string suffix, int? duration) => new() { Code = (prefix + suffix).ToUpperInvariant(), Name = prefix + " " + suffix, Semester = "1", AcademicYear = "2026", FacultyId = faculty, MainLecturerId = main.Id, CreatedById = existingAdmin.Id, Status = ClassStatus.Open, RegistrationStart = now.AddDays(-1), RegistrationEnd = now.AddDays(7), MinGroupSize = 1, MaxGroupSize = 3, AllowProposal = true, ApprovalPolicy = ApprovalPolicy.MainLecturerOnly, ReservationDurationHours = duration };
    var cls = C("DEADLINE", null); var manualClass = C("MANUAL", null); db.TopicClasses.AddRange(cls, manualClass); await db.SaveChangesAsync();
    async Task<(LecturerGroup group, Topic topic)> Scope(TopicClass c, string suffix)
    {
        var g = new LecturerGroup { ClassId = c.Id, Name = prefix + " GV " + suffix, CreatedById = main.Id }; db.LecturerGroups.Add(g); await db.SaveChangesAsync();
        db.LecturerGroupMembers.Add(new LecturerGroupMember { GroupId = g.Id, LecturerId = main.Id, Role = LecturerGroupRole.Leader, AssignedById = main.Id, AssignedAt = now });
        var t = new Topic { ClassId = c.Id, LecturerGroupId = g.Id, Code = (prefix + suffix + "T").ToUpperInvariant(), Title = prefix + " topic " + suffix, Description = "Fixture 5I4", Objective = "Kiểm thử thời hạn giữ chỗ", SupervisorLecturerId = main.Id, MaxMember = 3, RegistrationStatus = TopicRegistrationStatus.Open, Status = TopicStatus.Published, CreatedById = main.Id };
        db.Topics.Add(t); await db.SaveChangesAsync(); return (g, t);
    }
    var first = await Scope(cls, "FIRST"); var second = await Scope(cls, "SECOND"); var manualScope = await Scope(manualClass, "MANUAL");
    foreach (var s in new[] { deadline, noDeadline }) db.ClassStudents.Add(new ClassStudent { ClassId = cls.Id, StudentId = s.Id, AddedById = existingAdmin.Id, AddedAt = now });
    db.ClassStudents.Add(new ClassStudent { ClassId = manualClass.Id, StudentId = manual.Id, AddedById = existingAdmin.Id, AddedAt = now }); await db.SaveChangesAsync();
    TopicRequest Pending(User s, (LecturerGroup group, Topic topic) scope) => new() { ClassId = cls.Id, LecturerGroupId = scope.group.Id, TopicId = scope.topic.Id, Type = RequestType.Register, SubmittedById = s.Id, Status = RequestStatus.Pending };
    var r1 = Pending(deadline, first); var r2 = Pending(noDeadline, second); db.TopicRequests.AddRange(r1, r2); await db.SaveChangesAsync();
    var sg = new StudentGroup { ClassId = manualClass.Id, Name = prefix + " manual group", LeaderStudentId = manual.Id }; db.StudentGroups.Add(sg); await db.SaveChangesAsync();
    db.StudentGroupMembers.Add(new StudentGroupMember { GroupId = sg.Id, ClassId = manualClass.Id, StudentId = manual.Id, JoinedAt = now });
    var mr = new TopicRequest { ClassId = manualClass.Id, StudentGroupId = sg.Id, LecturerGroupId = manualScope.group.Id, TopicId = manualScope.topic.Id, Type = RequestType.Register, SubmittedById = manual.Id, Status = RequestStatus.Approved, ReviewedById = main.Id, ClosedAt = now }; db.TopicRequests.Add(mr); await db.SaveChangesAsync();
    db.TopicAssignments.Add(new TopicAssignment { ClassId = manualClass.Id, TopicId = manualScope.topic.Id, StudentGroupId = sg.Id, RequestId = mr.Id, AssignedById = main.Id, AssignedAt = now, ProgressStatus = ProgressStatus.NotStarted }); await db.SaveChangesAsync();
    Console.WriteLine("FIXTURE=" + JsonSerializer.Serialize(new { prefix, password, admin = admin.Username, main = main.Username, deadline = deadline.Username, noDeadline = noDeadline.Username, manual = manual.Username, classId = cls.Id, firstRequestId = r1.Id, secondRequestId = r2.Id, manualClassId = manualClass.Id, manualGroupId = sg.Id, manualRequestId = mr.Id }));
}

static async Task Due(DbContextOptions<AppDbContext> options, int requestId)
{
    await using var db = new AppDbContext(options); var a = await db.TopicAssignments.SingleAsync(x => x.RequestId == requestId && x.UnassignedAt == null); a.ReservationExpiresAt = DateTime.UtcNow; await db.SaveChangesAsync(); Console.WriteLine("DUE_ASSIGNMENT=" + a.Id);
}

static async Task Future(DbContextOptions<AppDbContext> options, int requestId)
{
    await using var db = new AppDbContext(options); var a = await db.TopicAssignments.SingleAsync(x => x.RequestId == requestId && x.UnassignedAt == null); a.ReservationExpiresAt = DateTime.UtcNow.AddMinutes(5); await db.SaveChangesAsync(); Console.WriteLine("FUTURE_ASSIGNMENT=" + a.Id);
}

static async Task Process(DbContextOptions<AppDbContext> options)
{
    await using var db = new AppDbContext(options); var count = await new ReservationExpirationProcessor(db, TimeProvider.System).ProcessDueBatchAsync(100); Console.WriteLine("PROCESSED=" + count);
}

static async Task Inspect(DbContextOptions<AppDbContext> options, string prefix)
{
    await using var db = new AppDbContext(options);
    var classes = await db.TopicClasses.AsNoTracking().Where(x => x.Code.StartsWith(prefix.ToUpper())).Select(x => new { x.Id, x.ReservationDurationHours }).ToListAsync();
    var ids = classes.Select(x => x.Id).ToArray();
    var assignments = await db.TopicAssignments.AsNoTracking().Where(x => ids.Contains(x.ClassId)).Select(x => new { x.Id, x.RequestId, x.AssignedAt, x.ReservationExpiresAt, x.UnassignedAt, x.UnassignReason, x.ProgressStatus, x.ActiveTopicKey, x.ActiveGroupKey }).ToListAsync();
    Console.WriteLine("INSPECT=" + JsonSerializer.Serialize(new { classes, assignments }));
}

static async Task SeedExtension(DbContextOptions<AppDbContext> options)
{
    await using var db = new AppDbContext(options);
    var now = DateTime.UtcNow;
    var prefix = "ui5i7" + now.ToString("yyyyMMddHHmmssfff");
    var faculty = await db.Faculties.OrderBy(x => x.Id).Select(x => x.Id).FirstAsync();
    var adminId = await db.Users.Where(x => x.Role == UserRole.Admin).OrderBy(x => x.Id).Select(x => x.Id).FirstAsync();
    var hasher = new BCryptPasswordHasher(4);
    User U(string suffix, UserRole role) => new() { Username = prefix + suffix, PasswordHash = hasher.Hash("Flow5I7!2026"), FullName = prefix + suffix, Role = role, FacultyId = faculty, IsActive = true, MustChangePassword = false, PasswordChangedAt = now };
    var main = U("main", UserRole.Lecturer); var support = U("support", UserRole.Lecturer);
    db.Users.AddRange(main, support); await db.SaveChangesAsync();
    db.Lecturers.AddRange(new Lecturer { UserId = main.Id, LecturerCode = prefix + "M" }, new Lecturer { UserId = support.Id, LecturerCode = prefix + "S" }); await db.SaveChangesAsync();
    var cases = new List<object>();
    foreach (var code in new[] { "SUCCESS", "NULL", "EXPIRED", "WORKER" })
    {
        var student = U(code.ToLowerInvariant(), UserRole.Student); db.Users.Add(student); await db.SaveChangesAsync();
        db.Students.Add(new Student { UserId = student.Id, StudentCode = prefix + student.Id });
        var cls = new TopicClass { Code = (prefix + code).ToUpperInvariant(), Name = prefix + " " + code, Semester = "1", AcademicYear = "2026", FacultyId = faculty, MainLecturerId = main.Id, CreatedById = adminId, Status = ClassStatus.Open, RegistrationStart = now.AddDays(-1), RegistrationEnd = now.AddDays(5), MinGroupSize = 1, MaxGroupSize = 3, ApprovalPolicy = ApprovalPolicy.MainLecturerOnly };
        db.TopicClasses.Add(cls); await db.SaveChangesAsync();
        var lg = new LecturerGroup { ClassId = cls.Id, Name = prefix + " LG " + code, CreatedById = main.Id }; db.LecturerGroups.Add(lg); await db.SaveChangesAsync();
        db.LecturerGroupMembers.AddRange(new LecturerGroupMember { GroupId = lg.Id, LecturerId = main.Id, Role = LecturerGroupRole.Leader, AssignedById = main.Id, AssignedAt = now }, new LecturerGroupMember { GroupId = lg.Id, LecturerId = support.Id, Role = LecturerGroupRole.Support, AssignedById = main.Id, AssignedAt = now });
        var topic = new Topic { ClassId = cls.Id, LecturerGroupId = lg.Id, Code = (prefix + "T" + code).ToUpperInvariant(), Title = prefix + " topic " + code, Description = "Fixture 5I7", Objective = "Kiểm thử giao diện gia hạn", SupervisorLecturerId = main.Id, MaxMember = 3, RegistrationStatus = TopicRegistrationStatus.Open, Status = TopicStatus.Published, CreatedById = main.Id };
        db.Topics.Add(topic); db.ClassStudents.Add(new ClassStudent { ClassId = cls.Id, StudentId = student.Id, AddedById = adminId, AddedAt = now }); await db.SaveChangesAsync();
        var sg = new StudentGroup { ClassId = cls.Id, Name = prefix + " SG " + code, LeaderStudentId = student.Id }; db.StudentGroups.Add(sg); await db.SaveChangesAsync();
        db.StudentGroupMembers.Add(new StudentGroupMember { GroupId = sg.Id, ClassId = cls.Id, StudentId = student.Id, JoinedAt = now });
        var request = new TopicRequest { ClassId = cls.Id, StudentGroupId = sg.Id, LecturerGroupId = lg.Id, TopicId = topic.Id, Type = RequestType.Register, SubmittedById = student.Id, Status = RequestStatus.Approved, ReviewedById = main.Id, ClosedAt = now }; db.TopicRequests.Add(request); await db.SaveChangesAsync();
        var assignment = new TopicAssignment { ClassId = cls.Id, TopicId = topic.Id, StudentGroupId = sg.Id, RequestId = request.Id, AssignedById = main.Id, AssignedAt = now, ReservationExpiresAt = code == "NULL" ? null : now.AddHours(24), ProgressStatus = ProgressStatus.NotStarted }; db.TopicAssignments.Add(assignment); await db.SaveChangesAsync();
        cases.Add(new { code, classId = cls.Id, groupId = sg.Id, requestId = request.Id, assignmentId = assignment.Id, student = student.Username, assignedAt = assignment.AssignedAt, expiresAt = assignment.ReservationExpiresAt });
    }
    Console.WriteLine("EXTENSION_FIXTURE=" + JsonSerializer.Serialize(new { prefix, password = "Flow5I7!2026", main = main.Username, support = support.Username, cases }));
}

static async Task InspectExtension(DbContextOptions<AppDbContext> options, string prefix)
{
    await using var db = new AppDbContext(options);
    var classIds = await db.TopicClasses.AsNoTracking().Where(x => x.Code.StartsWith(prefix.ToUpper())).Select(x => x.Id).ToListAsync();
    var groups = await db.StudentGroups.AsNoTracking().Where(x => classIds.Contains(x.ClassId)).Select(x => new { x.Id, x.ClassId, x.Status }).ToListAsync();
    var groupIds = groups.Select(x => x.Id).ToArray();
    var assignments = await db.TopicAssignments.AsNoTracking().Where(x => classIds.Contains(x.ClassId))
        .Select(x => new { x.Id, x.ClassId, x.StudentGroupId, x.RequestId, x.AssignedAt, x.ReservationExpiresAt, x.UnassignedAt, x.UnassignReason, x.ProgressStatus, x.ActiveTopicKey, x.ActiveGroupKey }).ToListAsync();
    var assignmentIds = assignments.Select(x => x.Id.ToString()).ToArray();
    var audits = await db.AuditLogs.AsNoTracking().Where(x => x.Action == "TOPIC_RESERVATION_EXTENDED" && assignmentIds.Contains(x.EntityId))
        .Select(x => new { x.Id, x.EntityId, x.Action, x.Details, x.CreatedAt }).ToListAsync();
    var userIds = await db.StudentGroupMembers.AsNoTracking().Where(x => groupIds.Contains(x.GroupId)).Select(x => x.StudentId).Distinct().ToListAsync();
    var notifications = await db.Notifications.AsNoTracking().Where(x => userIds.Contains(x.UserId) && x.Type == "TOPIC_RESERVATION_EXTENDED")
        .Select(x => new { x.Id, x.UserId, x.Type, x.CreatedAt }).ToListAsync();
    Console.WriteLine("EXTENSION_INSPECT=" + JsonSerializer.Serialize(new { groups, assignments, audits, notifications }));
}
