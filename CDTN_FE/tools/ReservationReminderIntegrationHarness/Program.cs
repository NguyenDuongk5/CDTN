using System.Reflection;
using System.Text.Json;
using CDTN.BLL.Common;
using CDTN.BLL.Reservations;
using CDTN.BLL.Teaching;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MySqlConnector;

const string expected = "cdtn_faculty_test_20261101155931";
var config = new ConfigurationBuilder().AddUserSecrets(Assembly.GetExecutingAssembly(), false).Build();
var raw = config.GetConnectionString("FacultyIntegrationTest") ?? throw new Exception("Missing FacultyIntegrationTest");
var cs = new MySqlConnectionStringBuilder(raw);
await using (var connection = new MySqlConnection(cs.ConnectionString))
{
    await connection.OpenAsync(); await using var command = connection.CreateCommand(); command.CommandText = "SELECT DATABASE()";
    var selected = Convert.ToString(await command.ExecuteScalarAsync());
    if (!string.Equals(selected, expected, StringComparison.OrdinalIgnoreCase) || string.Equals(selected, "cdtn", StringComparison.OrdinalIgnoreCase))
        throw new Exception("SELECT DATABASE() safety check failed");
    Console.WriteLine("DATABASE_VERIFIED=" + selected);
}
var options = new DbContextOptionsBuilder<AppDbContext>().UseMySql(cs.ConnectionString, DbSetup.ServerVersion).UseSnakeCaseNamingConvention().Options;
await using (var db = new AppDbContext(options))
{
    Console.WriteLine("PROPOSAL_5_BEFORE=" + JsonSerializer.Serialize(await Proposal5(db)));
    var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
    if (pending.Any(x => x != "20261116083055_AddReservationReminderMarker")) throw new Exception("Unexpected pending migrations: " + string.Join(',', pending));
    if (pending.Length == 1) await db.Database.MigrateAsync();
    Console.WriteLine("MIGRATIONS_APPLIED=" + string.Join(',', pending));
}

var clock = new MutableClock(new DateTime(2026, 11, 16, 8, 0, 0, DateTimeKind.Utc));
var fixture = await Seed(options, clock.UtcNow);
Console.WriteLine("FIXTURE=" + JsonSerializer.Serialize(fixture));

// Hai processor nhĂ¬n cĂ¹ng assignment trong cĂ¹ng cá»­a sá»•: row lock + marker chá»‰ cho phĂ©p má»™t láº§n ghi.
var duplicateResults = await Task.WhenAll(ProcessReminder(options, clock), ProcessReminder(options, clock));
await Verify(options, fixture.Duplicate, expectedNotifications: 2, expectedMarker: fixture.Duplicate.OldDeadline);
Console.WriteLine($"CONCURRENT_PROCESSORS={string.Join('+', duplicateResults)};notifications=2(one/member);marker=deadline;PASS");

// Gia háº¡n commit trÆ°á»›c: processor Ä‘á»c deadline má»›i vĂ  bá» qua cá»­a sá»• cÅ©.
var extendFirstDeadline = fixture.ExtendFirst.AssignedAt.AddHours(48);
await Extend(options, clock, fixture.MainId, fixture.ExtendFirst.GroupId, extendFirstDeadline, "extend first");
var extendFirstProcessed = await ProcessReminder(options, clock);
await Verify(options, fixture.ExtendFirst, 0, null, extendFirstDeadline);
Console.WriteLine($"EXTEND_FIRST=extended:{extendFirstDeadline:O};processor:{extendFirstProcessed};no-old-reminder;PASS");

// Cháº¡y tháº­t sá»± Ä‘á»“ng thá»i; káº¿t quáº£ cĂ³ thá»ƒ theo má»™t trong hai thá»© tá»± khĂ³a nhÆ°ng khĂ´ng Ä‘Æ°á»£c trĂ¹ng.
var raceDeadline = fixture.Race.AssignedAt.AddHours(48);
await SetClassStatus(options, fixture.Race.ClassId, ClassStatus.Open);
var race = await Task.WhenAll(
    Task.Run(async () => { await Extend(options, clock, fixture.MainId, fixture.Race.GroupId, raceDeadline, "race extension"); return "extend-ok"; }),
    Task.Run(async () => "reminder-" + await ProcessReminder(options, clock)));
var oldCount = await NotificationCount(options, fixture.Race.StudentIds);
if (oldCount is not (0 or 2)) throw new Exception("Race produced partial/duplicate member notifications");
await Verify(options, fixture.Race, oldCount, oldCount == 2 ? fixture.Race.OldDeadline : null, raceDeadline);
Console.WriteLine($"RACE_EXTENSION_PROCESSOR={string.Join('+', race)};old-window-notifications={oldCount};observed-lock-order={(oldCount == 2 ? "reminder-first" : "extension-first")};PASS");

// Äáº¿n cá»­a sá»• cá»§a deadline má»›i pháº£i nháº¯c láº¡i, báº¥t ká»ƒ deadline cÅ© Ä‘Ă£ nháº¯c hay chÆ°a.
clock.UtcNow = raceDeadline.AddHours(-24);
var newWindow = await ProcessReminder(options, clock);
await Verify(options, fixture.Race, oldCount + 2, raceDeadline, raceDeadline);
Console.WriteLine($"REMIND_AFTER_EXTENSION=processor:{newWindow};total-notifications={oldCount + 2};marker=new-deadline;PASS");

await using (var db = new AppDbContext(options))
{
    Console.WriteLine("PROPOSAL_5_AFTER=" + JsonSerializer.Serialize(await Proposal5(db)));
}

static async Task<object?> Proposal5(AppDbContext db) => await db.TopicRequests.AsNoTracking().Where(x => x.Id == 5)
    .Select(x => new { x.Id, x.Status, x.TopicId, x.StudentGroupId, x.UpdatedAt }).SingleOrDefaultAsync();

static async Task<Fixture> Seed(DbContextOptions<AppDbContext> options, DateTime now)
{
    await using var db = new AppDbContext(options); var prefix = "ri" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");
    var faculty = await db.Faculties.OrderBy(x => x.Id).Select(x => x.Id).FirstAsync();
    var adminId = await db.Users.Where(x => x.Role == UserRole.Admin).OrderBy(x => x.Id).Select(x => x.Id).FirstAsync();
    var main = new User { Username = prefix + "main", PasswordHash = "fixture", FullName = prefix + "main", Role = UserRole.Lecturer, FacultyId = faculty, IsActive = true, MustChangePassword = false, PasswordChangedAt = now };
    db.Users.Add(main); await db.SaveChangesAsync(); db.Lecturers.Add(new Lecturer { UserId = main.Id, LecturerCode = prefix + "M" }); await db.SaveChangesAsync();
    var cases = new List<ReminderCase>();
    foreach (var code in new[] { "DUP", "EXTEND", "RACE" })
    {
        var students = new List<User>();
        for (var i = 1; i <= 2; i++) { var s = new User { Username = prefix + code + i, PasswordHash = "fixture", FullName = prefix + code + i, Role = UserRole.Student, FacultyId = faculty, IsActive = true, MustChangePassword = false, PasswordChangedAt = now }; students.Add(s); db.Users.Add(s); }
        await db.SaveChangesAsync(); foreach (var s in students) db.Students.Add(new Student { UserId = s.Id, StudentCode = prefix + s.Id });
        var cls = new TopicClass { Code = (prefix + code).ToUpperInvariant(), Name = prefix + code, Semester = "1", AcademicYear = "2026", FacultyId = faculty, MainLecturerId = main.Id, CreatedById = adminId, Status = code == "RACE" ? ClassStatus.Closed : ClassStatus.Open, RegistrationStart = now.AddDays(-1), RegistrationEnd = now.AddDays(3), MinGroupSize = 1, MaxGroupSize = 3, ApprovalPolicy = ApprovalPolicy.MainLecturerOnly };
        db.TopicClasses.Add(cls); await db.SaveChangesAsync(); foreach (var s in students) db.ClassStudents.Add(new ClassStudent { ClassId = cls.Id, StudentId = s.Id, AddedById = adminId, AddedAt = now });
        var lg = new LecturerGroup { ClassId = cls.Id, Name = prefix + "LG" + code, CreatedById = main.Id }; db.LecturerGroups.Add(lg); await db.SaveChangesAsync(); db.LecturerGroupMembers.Add(new LecturerGroupMember { GroupId = lg.Id, LecturerId = main.Id, Role = LecturerGroupRole.Leader, AssignedById = main.Id, AssignedAt = now });
        var topic = new Topic { ClassId = cls.Id, LecturerGroupId = lg.Id, Code = (prefix + "T" + code).ToUpperInvariant(), Title = prefix + " topic " + code, Description = "5I8", Objective = "5I8", SupervisorLecturerId = main.Id, MaxMember = 3, RegistrationStatus = TopicRegistrationStatus.Open, Status = TopicStatus.Published, CreatedById = main.Id }; db.Topics.Add(topic); await db.SaveChangesAsync();
        var group = new StudentGroup { ClassId = cls.Id, Name = prefix + "SG" + code, LeaderStudentId = students[0].Id }; db.StudentGroups.Add(group); await db.SaveChangesAsync(); foreach (var s in students) db.StudentGroupMembers.Add(new StudentGroupMember { GroupId = group.Id, ClassId = cls.Id, StudentId = s.Id, JoinedAt = now });
        var request = new TopicRequest { ClassId = cls.Id, StudentGroupId = group.Id, LecturerGroupId = lg.Id, TopicId = topic.Id, Type = RequestType.Register, SubmittedById = students[0].Id, Status = RequestStatus.Approved, ReviewedById = main.Id, ClosedAt = now }; db.TopicRequests.Add(request); await db.SaveChangesAsync();
        var assignedAt = code == "EXTEND" ? now : now.AddHours(-12); var deadline = code == "EXTEND" ? now.AddHours(2) : now.AddHours(12);
        var assignment = new TopicAssignment { ClassId = cls.Id, TopicId = topic.Id, StudentGroupId = group.Id, RequestId = request.Id, AssignedById = main.Id, AssignedAt = assignedAt, ReservationExpiresAt = deadline, ProgressStatus = ProgressStatus.NotStarted }; db.TopicAssignments.Add(assignment); await db.SaveChangesAsync();
        cases.Add(new ReminderCase(code, cls.Id, group.Id, assignment.Id, assignedAt, deadline, students.Select(x => x.Id).ToArray()));
    }
    return new Fixture(prefix, main.Id, cases[0], cases[1], cases[2]);
}

static async Task<int> ProcessReminder(DbContextOptions<AppDbContext> options, TimeProvider clock)
{ await using var db = new AppDbContext(options); return await new ReservationExpirationProcessor(db, clock).ProcessReminderBatchAsync(100); }
static async Task Extend(DbContextOptions<AppDbContext> options, TimeProvider clock, int mainId, int groupId, DateTime deadline, string reason)
{ await using var db = new AppDbContext(options); var user = new HarnessUser(mainId); var service = new StudentGroupService(db, user, new LecturerAccess(db, user), clock); await service.ExtendReservationAsync(groupId, new ExtendReservationRequest { NewExpiresAt = deadline.ToString("O"), Reason = reason }); }
static async Task<int> NotificationCount(DbContextOptions<AppDbContext> options, int[] users)
{ await using var db = new AppDbContext(options); return await db.Notifications.CountAsync(x => users.Contains(x.UserId) && x.Type == "TOPIC_RESERVATION_EXPIRING"); }
static async Task SetClassStatus(DbContextOptions<AppDbContext> options, int classId, ClassStatus status)
{ await using var db = new AppDbContext(options); (await db.TopicClasses.FindAsync(classId) ?? throw new Exception()).Status = status; await db.SaveChangesAsync(); }
static async Task Verify(DbContextOptions<AppDbContext> options, ReminderCase item, int expectedNotifications, DateTime? expectedMarker, DateTime? expectedDeadline = null)
{
    await using var db = new AppDbContext(options); var a = await db.TopicAssignments.AsNoTracking().SingleAsync(x => x.Id == item.AssignmentId);
    if (a.ReservationExpiresAt != (expectedDeadline ?? item.OldDeadline) || a.ReservationRemindedForExpiresAt != expectedMarker) throw new Exception($"Assignment verification failed for {item.Code}");
    var count = await db.Notifications.CountAsync(x => item.StudentIds.Contains(x.UserId) && x.Type == "TOPIC_RESERVATION_EXPIRING");
    if (count != expectedNotifications) throw new Exception($"Expected {expectedNotifications} notifications for {item.Code}, got {count}");
}

sealed class MutableClock(DateTime value) : TimeProvider { public DateTime UtcNow { get; set; } = value; public override DateTimeOffset GetUtcNow() => new(UtcNow, TimeSpan.Zero); }
sealed class HarnessUser(int id) : ICurrentUser { public bool IsAuthenticated => true; public int UserId => id; public UserRole Role => UserRole.Lecturer; }
sealed record ReminderCase(string Code, int ClassId, int GroupId, int AssignmentId, DateTime AssignedAt, DateTime OldDeadline, int[] StudentIds);
sealed record Fixture(string Prefix, int MainId, ReminderCase Duplicate, ReminderCase ExtendFirst, ReminderCase Race);
