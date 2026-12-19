using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Reflection;
using System.Text.Json;
using CDTN.BLL.Auth;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MySqlConnector;

const string connectionName = "FacultyIntegrationTest";
const string expectedDatabase = "cdtn_faculty_test_20261101155931";
const string password = "Dashboard5M5!2026";
var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
var raw = new ConfigurationBuilder().AddUserSecrets(Assembly.GetExecutingAssembly(), false).Build().GetConnectionString(connectionName) ?? throw new InvalidOperationException("Missing test connection.");
var cs = new MySqlConnectionStringBuilder(raw);
await using (var sql = new MySqlConnection(cs.ConnectionString)) { await sql.OpenAsync(); await using var cmd = sql.CreateCommand(); cmd.CommandText = "SELECT DATABASE()"; var actual = Convert.ToString(await cmd.ExecuteScalarAsync()); if (actual != expectedDatabase) throw new InvalidOperationException($"Wrong database: {actual}"); Console.WriteLine($"DATABASE_VERIFIED={actual}"); }
var options = new DbContextOptionsBuilder<AppDbContext>().UseMySql(cs.ConnectionString, DbSetup.ServerVersion).UseSnakeCaseNamingConvention().Options;
var before = await Proposal5(options); Console.WriteLine($"PROPOSAL_5_BEFORE={before}");
var fixture = await Seed(options); Console.WriteLine($"FIXTURE={JsonSerializer.Serialize(fixture)}");
var port = FreePort(); using var api = StartApi(Path.Combine(root, "CDTN.API", "CDTN.API.csproj"), port);
try
{
    using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") }; await WaitForApi(http, api);
    var adminToken = await Login(http, fixture.AdminUsername, password);
    var mainToken = await Login(http, fixture.MainUsername, password);
    var assignedToken = await Login(http, fixture.AssignedUsername, password);
    var outsiderToken = await Login(http, fixture.OutsiderUsername, password);
    var studentToken = await Login(http, fixture.StudentUsername, password);

    var admin = await Get(http, $"/api/dashboard/statistics?classId={fixture.MainClassId}", adminToken, 200);
    AssertStats(admin, 1, 1, 1, 1, 1, ProgressStatus.InProgress);
    var main = await Get(http, "/api/dashboard/statistics", mainToken, 200);
    AssertStats(main, 1, 1, 1, 1, 1, ProgressStatus.InProgress);
    var assigned = await Get(http, "/api/dashboard/statistics", assignedToken, 200);
    AssertStats(assigned, 1, 2, 2, 2, 2, ProgressStatus.NotStarted, ProgressStatus.Suspended);
    await Get(http, $"/api/dashboard/statistics?classId={fixture.MainClassId}", assignedToken, 404);
    var outsider = await Get(http, "/api/dashboard/statistics", outsiderToken, 200);
    Assert(outsider.RootElement.GetProperty("data").GetProperty("classCounts").GetProperty("total").GetInt32() == 0, "Outsider leaked classes.");
    await Get(http, "/api/dashboard/statistics", studentToken, 403);
    Console.WriteLine("API_ADMIN_MAIN_ASSIGNED_OUTSIDER_STUDENT=PASS");

    await using var db = new AppDbContext(options);
    var directTopicCount = await db.Topics.CountAsync(x => x.ClassId == fixture.AssignedClassId);
    var directPending = await db.TopicRequests.CountAsync(x => x.ClassId == fixture.AssignedClassId && x.Status == RequestStatus.Pending);
    var directGroups = await db.StudentGroups.CountAsync(x => x.ClassId == fixture.AssignedClassId && x.Status == StudentGroupStatus.Active);
    Assert(directTopicCount == 2 && directPending == 2 && directGroups == 2, "Independent MySQL reconciliation failed.");
    Console.WriteLine($"MYSQL_RECONCILED=topics:{directTopicCount},pending:{directPending},groups:{directGroups}");
}
finally { if (!api.HasExited) { api.Kill(true); api.WaitForExit(5000); } }
var after = await Proposal5(options); Console.WriteLine($"PROPOSAL_5_AFTER={after}"); Assert(before == after, "Proposal 5 changed.");

static async Task<Fixture> Seed(DbContextOptions<AppDbContext> options)
{
    await using var db = new AppDbContext(options); var stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmssfff"); var prefix = "demo_dash5m5_" + stamp;
    User User(string suffix, UserRole role) => new() { Username = prefix + "_" + suffix, PasswordHash = new BCryptPasswordHasher(4).Hash(password), FullName = "Dashboard " + suffix, Role = role, IsActive = true, MustChangePassword = false };
    var admin = User("admin", UserRole.Admin); var main = User("main", UserRole.Lecturer); var assigned = User("assigned", UserRole.Lecturer); var outsider = User("outsider", UserRole.Lecturer); var hiddenMain = User("hidden", UserRole.Lecturer); var student = User("student", UserRole.Student);
    db.Users.AddRange(admin, main, assigned, outsider, hiddenMain, student); await db.SaveChangesAsync();
    var shortCode = stamp[^12..]; db.Lecturers.AddRange(new Lecturer { UserId = main.Id, LecturerCode = "D5M" + shortCode }, new Lecturer { UserId = assigned.Id, LecturerCode = "D5A" + shortCode }, new Lecturer { UserId = outsider.Id, LecturerCode = "D5O" + shortCode }, new Lecturer { UserId = hiddenMain.Id, LecturerCode = "D5H" + shortCode });
    db.Students.Add(new Student { UserId = student.Id, StudentCode = "D5S" + shortCode }); await db.SaveChangesAsync();
    TopicClass Cls(string suffix, ClassStatus status, int? mainId) => new() { Code = ("D5" + shortCode + suffix[0]).ToUpperInvariant(), Name = "Dashboard " + suffix, Semester = "HK1", AcademicYear = "2026-2027", Status = status, MainLecturerId = mainId, CreatedById = admin.Id, MinGroupSize = 1, MaxGroupSize = 4, AllowProposal = true };
    var mainClass = Cls("MAIN", ClassStatus.Open, main.Id); var assignedClass = Cls("ASSIGNED", ClassStatus.Locked, null); var hiddenClass = Cls("HIDDEN", ClassStatus.Closed, hiddenMain.Id); db.TopicClasses.AddRange(mainClass, assignedClass, hiddenClass); await db.SaveChangesAsync();
    LecturerGroup Group(TopicClass cls, string suffix) => new() { ClassId = cls.Id, Name = suffix, IsActive = true, CreatedById = admin.Id };
    var mg = Group(mainClass, "Main"); var ag1 = Group(assignedClass, "Assigned 1"); var ag2 = Group(assignedClass, "Assigned 2"); var hg = Group(hiddenClass, "Hidden"); db.LecturerGroups.AddRange(mg, ag1, ag2, hg); await db.SaveChangesAsync();
    db.LecturerGroupMembers.AddRange(Member(mg.Id, main.Id, admin.Id), Member(ag1.Id, assigned.Id, admin.Id), Member(ag2.Id, assigned.Id, admin.Id), Member(hg.Id, hiddenMain.Id, admin.Id)); await db.SaveChangesAsync();
    await AddData(db, mainClass, mg, student.Id, admin.Id, "D5T1" + shortCode, ProgressStatus.InProgress);
    await AddData(db, assignedClass, ag1, student.Id, admin.Id, "D5T2" + shortCode, ProgressStatus.NotStarted);
    await AddData(db, assignedClass, ag2, student.Id, admin.Id, "D5T3" + shortCode, ProgressStatus.Suspended);
    await AddData(db, hiddenClass, hg, student.Id, admin.Id, "D5T4" + shortCode, ProgressStatus.Completed);
    return new(prefix, admin.Username, main.Username, assigned.Username, outsider.Username, student.Username, mainClass.Id, assignedClass.Id);
}
static LecturerGroupMember Member(int groupId, int lecturerId, int by) => new() { GroupId = groupId, LecturerId = lecturerId, Role = LecturerGroupRole.Support, AssignedById = by, AssignedAt = DateTime.UtcNow };
static async Task AddData(AppDbContext db, TopicClass cls, LecturerGroup lg, int studentId, int adminId, string code, ProgressStatus progress)
{
    if (!await db.ClassStudents.AnyAsync(x => x.ClassId == cls.Id && x.StudentId == studentId)) { db.ClassStudents.Add(new ClassStudent { ClassId = cls.Id, StudentId = studentId, AddedById = adminId, AddedAt = DateTime.UtcNow }); await db.SaveChangesAsync(); }
    var topic = new Topic { ClassId = cls.Id, LecturerGroupId = lg.Id, Code = code.ToUpperInvariant(), Title = code, Description = code, Status = TopicStatus.Published, CreatedById = adminId };
    var sg = new StudentGroup { ClassId = cls.Id, Name = code + " group", LeaderStudentId = studentId, Status = StudentGroupStatus.Active }; db.AddRange(topic, sg); await db.SaveChangesAsync();
    var approved = new TopicRequest { ClassId = cls.Id, StudentGroupId = sg.Id, LecturerGroupId = lg.Id, Type = RequestType.Register, TopicId = topic.Id, SubmittedById = studentId, Status = RequestStatus.Approved };
    var pending = new TopicRequest { ClassId = cls.Id, StudentGroupId = null, LecturerGroupId = lg.Id, Type = RequestType.Proposal, ProposedTitle = code + " proposal", SubmittedById = studentId, Status = RequestStatus.Pending }; db.AddRange(approved, pending); await db.SaveChangesAsync();
    db.TopicAssignments.Add(new TopicAssignment { ClassId = cls.Id, TopicId = topic.Id, StudentGroupId = sg.Id, RequestId = approved.Id, AssignedById = adminId, AssignedAt = DateTime.UtcNow, ProgressStatus = progress }); await db.SaveChangesAsync();
}
static void AssertStats(JsonDocument doc, int classes, int topics, int pending, int groups, int assignments, params ProgressStatus[] statuses) { var d = doc.RootElement.GetProperty("data"); Assert(d.GetProperty("classCounts").GetProperty("total").GetInt32() == classes, "Class count mismatch."); Assert(d.GetProperty("topicCount").GetInt32() == topics, "Topic count mismatch."); Assert(d.GetProperty("pendingRequestCount").GetInt32() == pending, "Pending mismatch."); Assert(d.GetProperty("activeStudentGroupCount").GetInt32() == groups, "Group mismatch."); var a = d.GetProperty("assignmentCounts"); Assert(a.GetProperty("total").GetInt32() == assignments, "Assignment mismatch."); foreach (var status in statuses) { var name = status switch { ProgressStatus.NotStarted => "notStarted", ProgressStatus.InProgress => "inProgress", ProgressStatus.Suspended => "suspended", ProgressStatus.Completed => "completed", _ => throw new InvalidOperationException() }; Assert(a.GetProperty(name).GetInt32() > 0, $"Missing {name}."); } }
static async Task<JsonDocument> Get(HttpClient http, string path, string token, int expected) { using var req = new HttpRequestMessage(HttpMethod.Get, path); req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token); using var res = await http.SendAsync(req); var text = await res.Content.ReadAsStringAsync(); if ((int)res.StatusCode != expected) throw new InvalidOperationException($"GET {path}: {(int)res.StatusCode} {text}"); return JsonDocument.Parse(text); }
static async Task<string> Login(HttpClient http, string username, string pwd) { using var res = await http.PostAsJsonAsync("/api/auth/login", new { username, password = pwd }); var text = await res.Content.ReadAsStringAsync(); if (!res.IsSuccessStatusCode) throw new InvalidOperationException(text); return JsonDocument.Parse(text).RootElement.GetProperty("data").GetProperty("accessToken").GetString()!; }
static Process StartApi(string project, int port) { var s = new ProcessStartInfo("dotnet") { WorkingDirectory = Path.GetDirectoryName(project)!, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true }; foreach (var a in new[] { "run", "--no-build", "-c", "Release", "--project", project, "--no-launch-profile" }) s.ArgumentList.Add(a); s.Environment["ASPNETCORE_ENVIRONMENT"] = "Development"; s.Environment["ASPNETCORE_URLS"] = $"http://127.0.0.1:{port}"; s.Environment["CDTN_CONNECTION_STRING_NAME"] = connectionName; var p = Process.Start(s)!; p.BeginOutputReadLine(); p.BeginErrorReadLine(); return p; }
static async Task WaitForApi(HttpClient http, Process p) { for (var i = 0; i < 120; i++) { if (p.HasExited) throw new InvalidOperationException("API exited."); try { using var r = await http.GetAsync("/api/topic-periods"); if ((int)r.StatusCode == 410) return; } catch { } await Task.Delay(250); } throw new TimeoutException(); }
static int FreePort() { var l = new TcpListener(IPAddress.Loopback, 0); l.Start(); var p = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop(); return p; }
static async Task<string> Proposal5(DbContextOptions<AppDbContext> options) { await using var db = new AppDbContext(options); return JsonSerializer.Serialize(await db.TopicRequests.AsNoTracking().Where(x => x.Id == 5).Select(x => new { x.Id, x.Status, x.TopicId, x.StudentGroupId, x.UpdatedAt }).SingleOrDefaultAsync()); }
static void Assert(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
file sealed record Fixture(string Prefix, string AdminUsername, string MainUsername, string AssignedUsername, string OutsiderUsername, string StudentUsername, int MainClassId, int AssignedClassId);



