using System.Reflection;
using System.Text.Json;
using CDTN.BLL.Auth;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MySqlConnector;

const string Expected = "cdtn_faculty_test_20261101155931";
const string Password = "Progress5L4!2026";
var mode = args.FirstOrDefault() ?? "seed";
var config = new ConfigurationBuilder().AddUserSecrets(Assembly.GetExecutingAssembly(), false).Build();
var raw = config.GetConnectionString("FacultyIntegrationTest") ?? throw new Exception("Missing FacultyIntegrationTest");
var cs = new MySqlConnectionStringBuilder(raw);
await using (var c = new MySqlConnection(cs.ConnectionString))
{
    await c.OpenAsync(); await using var q = c.CreateCommand(); q.CommandText = "SELECT DATABASE()";
    var selected = Convert.ToString(await q.ExecuteScalarAsync());
    if (selected != Expected || selected == "cdtn") throw new Exception("SELECT DATABASE safety check failed");
    Console.WriteLine("DATABASE_VERIFIED=" + selected);
}
var options = new DbContextOptionsBuilder<AppDbContext>().UseMySql(cs.ConnectionString, DbSetup.ServerVersion).UseSnakeCaseNamingConvention().Options;
await using (var db = new AppDbContext(options))
{
    if ((await db.Database.GetPendingMigrationsAsync()).Any()) throw new Exception("Pending migrations");
    Console.WriteLine("PROPOSAL_5=" + JsonSerializer.Serialize(await Proposal5(db)));
}
if (mode == "seed") await Seed(options);
else if (mode == "close") await Close(options, args[1]);
else if (mode == "inspect") await Inspect(options, args[1]);
else throw new Exception("Unknown mode");

static async Task<object?> Proposal5(AppDbContext db) => await db.TopicRequests.AsNoTracking().Where(x => x.Id == 5)
    .Select(x => new { x.Id, x.Status, x.TopicId, x.StudentGroupId, x.UpdatedAt }).SingleOrDefaultAsync();

static async Task Seed(DbContextOptions<AppDbContext> options)
{
    await using var db = new AppDbContext(options); var now = DateTime.UtcNow;
    var prefix = "ui5l4" + now.ToString("yyyyMMddHHmmssfff");
    var faculty = await db.Faculties.OrderBy(x => x.Id).Select(x => x.Id).FirstAsync();
    var admin = await db.Users.Where(x => x.Role == UserRole.Admin).OrderBy(x => x.Id).FirstAsync();
    var hash = new BCryptPasswordHasher(4);
    User U(string s, UserRole role) => new() { Username = prefix + s, PasswordHash = hash.Hash(Password), FullName = prefix + " " + s, Role = role, FacultyId = faculty, IsActive = true, MustChangePassword = false, PasswordChangedAt = now };
    var main = U("main", UserRole.Lecturer); var supervisor = U("supervisor", UserRole.Lecturer); var support = U("support", UserRole.Lecturer); var student = U("student", UserRole.Student);
    db.Users.AddRange(main, supervisor, support, student); await db.SaveChangesAsync();
    db.Lecturers.AddRange(new Lecturer { UserId = main.Id, LecturerCode = prefix + "M" }, new Lecturer { UserId = supervisor.Id, LecturerCode = prefix + "V" }, new Lecturer { UserId = support.Id, LecturerCode = prefix + "S" });
    db.Students.Add(new Student { UserId = student.Id, StudentCode = prefix + "01" }); await db.SaveChangesAsync();
    async Task<(TopicClass cls, LecturerGroup lg, StudentGroup sg, TopicAssignment assignment)> Graph(string suffix)
    {
        var cls = new TopicClass { Code = (prefix + suffix).ToUpperInvariant(), Name = prefix + " class " + suffix, Semester = "1", AcademicYear = "2026", FacultyId = faculty, MainLecturerId = main.Id, CreatedById = admin.Id, Status = ClassStatus.Open, RegistrationStart = now.AddDays(-2), RegistrationEnd = now.AddDays(2), MinGroupSize = 1, MaxGroupSize = 3, AllowProposal = true, ApprovalPolicy = ApprovalPolicy.GroupLeader };
        db.TopicClasses.Add(cls); await db.SaveChangesAsync();
        var lg = new LecturerGroup { ClassId = cls.Id, Name = prefix + " lecturers " + suffix, CreatedById = main.Id, IsActive = true }; db.LecturerGroups.Add(lg); await db.SaveChangesAsync();
        db.LecturerGroupMembers.AddRange(new LecturerGroupMember { GroupId = lg.Id, LecturerId = supervisor.Id, Role = LecturerGroupRole.Leader, AssignedById = main.Id, AssignedAt = now }, new LecturerGroupMember { GroupId = lg.Id, LecturerId = support.Id, Role = LecturerGroupRole.Support, AssignedById = main.Id, AssignedAt = now });
        var topic = new Topic { ClassId = cls.Id, LecturerGroupId = lg.Id, Code = (prefix + "T" + suffix).ToUpperInvariant(), Title = prefix + " topic " + suffix, Description = "5L4", Objective = "Chrome 5L4", SupervisorLecturerId = supervisor.Id, MaxMember = 3, RegistrationStatus = TopicRegistrationStatus.Locked, Status = TopicStatus.Published, CreatedById = supervisor.Id }; db.Topics.Add(topic);
        db.ClassStudents.Add(new ClassStudent { ClassId = cls.Id, StudentId = student.Id, AddedById = admin.Id, AddedAt = now }); await db.SaveChangesAsync();
        var sg = new StudentGroup { ClassId = cls.Id, Name = prefix + " group " + suffix, LeaderStudentId = student.Id }; db.StudentGroups.Add(sg); await db.SaveChangesAsync();
        db.StudentGroupMembers.Add(new StudentGroupMember { GroupId = sg.Id, ClassId = cls.Id, StudentId = student.Id, JoinedAt = now });
        var req = new TopicRequest { ClassId = cls.Id, StudentGroupId = sg.Id, LecturerGroupId = lg.Id, TopicId = topic.Id, Type = RequestType.Register, SubmittedById = student.Id, Status = RequestStatus.Approved, ReviewedById = supervisor.Id, ClosedAt = now }; db.TopicRequests.Add(req); await db.SaveChangesAsync();
        var a = new TopicAssignment { ClassId = cls.Id, TopicId = topic.Id, StudentGroupId = sg.Id, RequestId = req.Id, AssignedById = supervisor.Id, AssignedAt = now, ProgressStatus = ProgressStatus.InProgress }; db.TopicAssignments.Add(a); await db.SaveChangesAsync();
        return (cls, lg, sg, a);
    }
    var flow = await Graph("FLOW"); var race = await Graph("RACE");
    Console.WriteLine("FIXTURE=" + JsonSerializer.Serialize(new { prefix, password = Password, main = main.Username, supervisor = supervisor.Username, support = support.Username, student = student.Username, flowClassId = flow.cls.Id, flowGroupId = flow.sg.Id, flowAssignmentId = flow.assignment.Id, raceClassId = race.cls.Id, raceGroupId = race.sg.Id, raceAssignmentId = race.assignment.Id }));
}

static async Task Close(DbContextOptions<AppDbContext> options, string prefix)
{
    await using var db = new AppDbContext(options); var cls = await db.TopicClasses.SingleAsync(x => x.Code == (prefix + "FLOW").ToUpper()); cls.Status = ClassStatus.Closed; await db.SaveChangesAsync(); Console.WriteLine("FLOW_CLASS_CLOSED=" + cls.Id);
}

static async Task Inspect(DbContextOptions<AppDbContext> options, string prefix)
{
    await using var db = new AppDbContext(options);
    var assignments = await db.TopicAssignments.AsNoTracking().Where(x => x.Topic.Code.StartsWith(prefix.ToUpper())).Select(x => new { x.Id, x.StudentGroupId, x.ProgressStatus, progressCount = x.ProgressUpdates.Count }).ToListAsync();
    var ids = assignments.Select(x => x.Id.ToString()).ToArray();
    var audits = await db.AuditLogs.AsNoTracking().Where(x => x.EntityType == "TopicAssignment" && ids.Contains(x.EntityId)).GroupBy(x => x.Action).Select(x => new { action = x.Key, count = x.Count() }).ToListAsync();
    var users = await db.Users.Where(x => x.Username.StartsWith(prefix)).Select(x => x.Id).ToListAsync();
    var notices = await db.Notifications.AsNoTracking().Where(x => users.Contains(x.UserId)).GroupBy(x => x.Type).Select(x => new { type = x.Key, count = x.Count() }).ToListAsync();
    var progress = await db.ProgressUpdates.AsNoTracking().Where(x => assignments.Select(a => a.Id).Contains(x.AssignmentId)).OrderBy(x => x.CreatedAt).Select(x => new { x.AssignmentId, x.Status, x.Content, x.CreatedById, x.CreatedAt }).ToListAsync();
    Console.WriteLine("INSPECT=" + JsonSerializer.Serialize(new { assignments, progress, audits, notices }));
    Console.WriteLine("PROPOSAL_5=" + JsonSerializer.Serialize(await Proposal5(db)));
}
