using System.Reflection;
using System.Text.Json;
using CDTN.BLL.Auth;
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
var mode = args.FirstOrDefault() ?? "seed";
var config = new ConfigurationBuilder().AddUserSecrets(Assembly.GetExecutingAssembly(), false).Build();
var raw = config.GetConnectionString("FacultyIntegrationTest") ?? throw new Exception("Missing FacultyIntegrationTest");
var cs = new MySqlConnectionStringBuilder(raw);
await using (var c = new MySqlConnection(cs.ConnectionString))
{
    await c.OpenAsync(); await using var q = c.CreateCommand(); q.CommandText = "SELECT DATABASE()";
    var selected = Convert.ToString(await q.ExecuteScalarAsync());
    if (selected != expected || selected == "cdtn") throw new Exception("SELECT DATABASE() safety check failed");
    Console.WriteLine("DATABASE_VERIFIED=" + selected);
}
var options = new DbContextOptionsBuilder<AppDbContext>().UseMySql(cs.ConnectionString, DbSetup.ServerVersion).UseSnakeCaseNamingConvention().Options;
await using (var db = new AppDbContext(options))
{
    if ((await db.Database.GetPendingMigrationsAsync()).Any()) throw new Exception("Pending migrations");
    Console.WriteLine("PROPOSAL_5=" + JsonSerializer.Serialize(await P5(db)));
}

if (mode == "seed") await Seed(options);
else
{
    var prefix = args.ElementAtOrDefault(1) ?? throw new Exception("Missing fixture prefix");
    var f = await Load(options, prefix);
    if (mode == "before") await ProcessReminder(options, f.ReminderAt.AddSeconds(-1));
    else if (mode == "at") await ProcessReminder(options, f.ReminderAt);
    else if (mode == "extend") await Extend(options, f, f.AssignedAt.AddHours(72));
    else if (mode == "new-window") await ProcessReminder(options, f.AssignedAt.AddHours(48));
    else if (mode == "expire") await ProcessExpire(options, f.AssignedAt.AddHours(72));
    else if (mode == "inspect") { }
    else throw new Exception("Unknown mode");
    await Inspect(options, f);
}

static async Task<object?> P5(AppDbContext db) => await db.TopicRequests.AsNoTracking().Where(x => x.Id == 5).Select(x => new { x.Id, x.Status, x.TopicId, x.StudentGroupId, x.UpdatedAt }).SingleOrDefaultAsync();
static async Task Seed(DbContextOptions<AppDbContext> o)
{
    await using var db = new AppDbContext(o); var now = DateTime.UtcNow; var p = "ui5i9" + now.ToString("yyyyMMddHHmmssfff");
    var faculty = await db.Faculties.OrderBy(x => x.Id).Select(x => x.Id).FirstAsync(); var admin = await db.Users.Where(x => x.Role == UserRole.Admin).OrderBy(x => x.Id).FirstAsync(); var hasher = new BCryptPasswordHasher(4); const string password = "Flow5I9!2026";
    User U(string s) => new() { Username = p + s, PasswordHash = hasher.Hash(password), FullName = p + s, Role = UserRole.Student, FacultyId = faculty, IsActive = true, MustChangePassword = false, PasswordChangedAt = now };
    var mainUser = new User { Username = p + "main", PasswordHash = hasher.Hash(password), FullName = p + "main", Role = UserRole.Lecturer, FacultyId = faculty, IsActive = true, MustChangePassword = false, PasswordChangedAt = now };
    var leader = U("leader"); var member = U("member"); var invitee = U("invitee"); db.Users.AddRange(mainUser, leader, member, invitee); await db.SaveChangesAsync();
    db.Lecturers.Add(new Lecturer { UserId = mainUser.Id, LecturerCode = p + "M" }); foreach (var u in new[] { leader, member, invitee }) db.Students.Add(new Student { UserId = u.Id, StudentCode = p + u.Id }); await db.SaveChangesAsync();
    var cls = new TopicClass { Code = p.ToUpperInvariant(), Name = p + " reminder", Semester = "1", AcademicYear = "2026", FacultyId = faculty, MainLecturerId = mainUser.Id, CreatedById = admin.Id, Status = ClassStatus.Open, RegistrationStart = now.AddDays(-1), RegistrationEnd = now.AddDays(5), MinGroupSize = 2, MaxGroupSize = 3, ApprovalPolicy = ApprovalPolicy.MainLecturerOnly }; db.TopicClasses.Add(cls); await db.SaveChangesAsync();
    foreach (var u in new[] { leader, member, invitee }) db.ClassStudents.Add(new ClassStudent { ClassId = cls.Id, StudentId = u.Id, AddedById = admin.Id, AddedAt = now });
    var lg = new LecturerGroup { ClassId = cls.Id, Name = p + " LG", CreatedById = mainUser.Id }; db.LecturerGroups.Add(lg); await db.SaveChangesAsync(); db.LecturerGroupMembers.Add(new LecturerGroupMember { GroupId = lg.Id, LecturerId = mainUser.Id, Role = LecturerGroupRole.Leader, AssignedById = mainUser.Id, AssignedAt = now });
    var topic = new Topic { ClassId = cls.Id, LecturerGroupId = lg.Id, Code = (p + "T").ToUpperInvariant(), Title = p + " Chủ đề nhắc hạn", Description = "5I9", Objective = "5I9", SupervisorLecturerId = mainUser.Id, MaxMember = 3, RegistrationStatus = TopicRegistrationStatus.Open, Status = TopicStatus.Published, CreatedById = mainUser.Id }; db.Topics.Add(topic); await db.SaveChangesAsync();
    var group = new StudentGroup { ClassId = cls.Id, Name = p + " SG", LeaderStudentId = leader.Id }; db.StudentGroups.Add(group); await db.SaveChangesAsync(); db.StudentGroupMembers.AddRange(new StudentGroupMember { GroupId = group.Id, ClassId = cls.Id, StudentId = leader.Id, JoinedAt = now }, new StudentGroupMember { GroupId = group.Id, ClassId = cls.Id, StudentId = member.Id, JoinedAt = now });
    db.StudentGroupInvitations.Add(new StudentGroupInvitation { GroupId = group.Id, ClassId = cls.Id, InvitedStudentId = invitee.Id, InvitedById = leader.Id, Status = InvitationStatus.Pending });
    var request = new TopicRequest { ClassId = cls.Id, StudentGroupId = group.Id, LecturerGroupId = lg.Id, TopicId = topic.Id, Type = RequestType.Register, SubmittedById = leader.Id, Status = RequestStatus.Approved, ReviewedById = mainUser.Id, ClosedAt = now }; db.TopicRequests.Add(request); await db.SaveChangesAsync();
    var assigned = now; var deadline = assigned.AddHours(48); var assignment = new TopicAssignment { ClassId = cls.Id, TopicId = topic.Id, StudentGroupId = group.Id, RequestId = request.Id, AssignedById = mainUser.Id, AssignedAt = assigned, ReservationExpiresAt = deadline, ProgressStatus = ProgressStatus.NotStarted }; db.TopicAssignments.Add(assignment); await db.SaveChangesAsync();
    Console.WriteLine("FIXTURE=" + JsonSerializer.Serialize(new { prefix = p, password, classId = cls.Id, groupId = group.Id, requestId = request.Id, assignmentId = assignment.Id, topic = topic.Title, leader = leader.Username, member = member.Username, invitee = invitee.Username, main = mainUser.Username, assignedAt = assigned, deadline, reminderAt = deadline.AddHours(-24) }));
}
static async Task<State> Load(DbContextOptions<AppDbContext> o, string p)
{
    await using var db = new AppDbContext(o); var cls = await db.TopicClasses.SingleAsync(x => x.Code == p.ToUpper()); var a = await db.TopicAssignments.Include(x => x.Topic).SingleAsync(x => x.ClassId == cls.Id); var users = await db.Users.Where(x => x.Username.StartsWith(p)).ToDictionaryAsync(x => x.Username, x => x.Id);
    return new(p, cls.Id, a.StudentGroupId, a.Id, a.AssignedAt, a.ReservationExpiresAt!.Value, a.AssignedAt.AddHours(24), users[p + "main"], users[p + "leader"], users[p + "member"], users[p + "invitee"], a.Topic.Title);
}
static async Task ProcessReminder(DbContextOptions<AppDbContext> o, DateTime now) { await using var db = new AppDbContext(o); var n = await new ReservationExpirationProcessor(db, new FixedClock(now)).ProcessReminderBatchAsync(100); Console.WriteLine($"REMINDER_PROCESSOR={n};NOW={now:O}"); }
static async Task ProcessExpire(DbContextOptions<AppDbContext> o, DateTime now) { await using var db = new AppDbContext(o); var n = await new ReservationExpirationProcessor(db, new FixedClock(now)).ProcessDueBatchAsync(100); Console.WriteLine($"EXPIRATION_PROCESSOR={n};NOW={now:O}"); }
static async Task Extend(DbContextOptions<AppDbContext> o, State f, DateTime deadline) { await using var db = new AppDbContext(o); var user = new HarnessUser(f.MainId); var service = new StudentGroupService(db, user, new LecturerAccess(db, user), new FixedClock(f.AssignedAt.AddHours(30))); await service.ExtendReservationAsync(f.GroupId, new ExtendReservationRequest { NewExpiresAt = deadline.ToString("O"), Reason = "Gia hạn fixture 5I9" }); Console.WriteLine("EXTENDED_TO=" + deadline.ToString("O")); }
static async Task Inspect(DbContextOptions<AppDbContext> o, State f)
{
    await using var db = new AppDbContext(o); var a = await db.TopicAssignments.AsNoTracking().SingleAsync(x => x.Id == f.AssignmentId); var ids = new[] { f.LeaderId, f.MemberId, f.InviteeId };
    var notifications = await db.Notifications.AsNoTracking().Where(x => ids.Contains(x.UserId) && (x.Type == "TOPIC_RESERVATION_EXPIRING" || x.Type == "TOPIC_RESERVATION_EXPIRED")).OrderBy(x => x.Id).Select(x => new { x.Id, x.UserId, x.Type, x.Title, x.Content, x.IsRead, x.CreatedAt }).ToListAsync();
    Console.WriteLine("INSPECT=" + JsonSerializer.Serialize(new { assignment = new { a.Id, a.AssignedAt, a.ReservationExpiresAt, a.ReservationRemindedForExpiresAt, a.UnassignedAt }, f.Topic, f.LeaderId, f.MemberId, f.InviteeId, notifications }));
    Console.WriteLine("PROPOSAL_5_AFTER=" + JsonSerializer.Serialize(await P5(db)));
}
sealed class FixedClock(DateTime now) : TimeProvider { public override DateTimeOffset GetUtcNow() => new(now, TimeSpan.Zero); }
sealed class HarnessUser(int id) : ICurrentUser { public bool IsAuthenticated => true; public int UserId => id; public UserRole Role => UserRole.Lecturer; }
sealed record State(string Prefix, int ClassId, int GroupId, int AssignmentId, DateTime AssignedAt, DateTime Deadline, DateTime ReminderAt, int MainId, int LeaderId, int MemberId, int InviteeId, string Topic);
