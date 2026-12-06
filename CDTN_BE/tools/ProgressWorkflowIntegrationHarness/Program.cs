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

const string ConnectionKey = "FacultyIntegrationTest";
const string ExpectedDatabase = "cdtn_faculty_test_20261101155931";
const string Password = "Progress5L2!2026";

var repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
var apiProject = Path.Combine(repository, "CDTN.API", "CDTN.API.csproj");
var configuration = new ConfigurationBuilder().AddUserSecrets(Assembly.GetExecutingAssembly(), false).Build();
var rawConnection = configuration.GetConnectionString(ConnectionKey)
    ?? throw new InvalidOperationException($"Missing ConnectionStrings:{ConnectionKey}.");
var builder = new MySqlConnectionStringBuilder(rawConnection);

await using (var connection = new MySqlConnection(builder.ConnectionString))
{
    await connection.OpenAsync();
    await using var command = connection.CreateCommand();
    command.CommandText = "SELECT DATABASE()";
    var selected = Convert.ToString(await command.ExecuteScalarAsync());
    if (!string.Equals(selected, ExpectedDatabase, StringComparison.OrdinalIgnoreCase)
        || string.Equals(selected, "cdtn", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException($"Database safety check failed: {selected ?? "<null>"}.");
    Console.WriteLine($"DATABASE_VERIFIED={selected}");
}

var options = new DbContextOptionsBuilder<AppDbContext>()
    .UseMySql(builder.ConnectionString, DbSetup.ServerVersion)
    .UseSnakeCaseNamingConvention()
    .Options;

await using (var db = new AppDbContext(options))
{
    if ((await db.Database.GetPendingMigrationsAsync()).Any())
        throw new InvalidOperationException("The test database has pending migrations.");
}

var proposal5Before = await Proposal5Snapshot(options);
var fixture = await Seed(options);
var port = FreePort();
using var api = StartApi(apiProject, port);

try
{
    using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
    await WaitForApi(http, api);
    var main = await Login(http, fixture.MainUsername);
    var supervisor = await Login(http, fixture.SupervisorUsername);
    var support = await Login(http, fixture.SupportUsername);
    var outsider = await Login(http, fixture.OutsiderUsername);
    var student = await Login(http, fixture.StudentUsername);

    var note = await Post(http, support, $"/api/lecturer/student-groups/{fixture.NormalGroupId}/progress",
        new { newStatus = (string?)null, content = "Support note while class is closed" });
    Require(note, 201, null);

    var forbiddenTransition = await Post(http, support, $"/api/lecturer/student-groups/{fixture.NormalGroupId}/progress",
        new { newStatus = "SUSPENDED", expectedCurrentStatus = "IN_PROGRESS", content = "Not allowed" });
    Require(forbiddenTransition, 403, "FORBIDDEN");

    var outsiderNote = await Post(http, outsider, $"/api/lecturer/student-groups/{fixture.NormalGroupId}/progress",
        new { newStatus = (string?)null, content = "Outside" });
    if (outsiderNote.Status is not (403 or 404))
        throw new InvalidOperationException($"Outsider unexpectedly wrote progress: {outsiderNote.Status}/{outsiderNote.Code}");

    Require(await Post(http, supervisor, $"/api/lecturer/student-groups/{fixture.NormalGroupId}/progress",
        new { newStatus = "SUSPENDED", expectedCurrentStatus = "IN_PROGRESS", content = "Pause" }), 201, null);
    Require(await Post(http, supervisor, $"/api/lecturer/student-groups/{fixture.NormalGroupId}/progress",
        new { newStatus = "IN_PROGRESS", expectedCurrentStatus = "SUSPENDED", content = "Resume" }), 201, null);
    Require(await Post(http, main, $"/api/lecturer/student-groups/{fixture.NormalGroupId}/progress",
        new { newStatus = "COMPLETED", expectedCurrentStatus = "IN_PROGRESS", content = "Complete" }), 201, null);
    Require(await Post(http, main, $"/api/lecturer/student-groups/{fixture.NormalGroupId}/progress",
        new { newStatus = (string?)null, content = "After terminal" }), 409, "INVALID_STATE");
    Console.WriteLine("PERMISSIONS_TRANSITIONS_CLOSED_CLASS=PASS");

    var history = await Get(http, student,
        $"/api/student/classes/{fixture.NormalClassId}/my-group/progress?page=1&pageSize=10", 200);
    var historyData = history.RootElement.GetProperty("data");
    if (historyData.GetProperty("total").GetInt32() != 4
        || historyData.GetProperty("items")[0].GetProperty("status").GetString() != "COMPLETED")
        throw new InvalidOperationException("Student progress history is incomplete or not stably ordered.");
    Console.WriteLine("STUDENT_PROGRESS_HISTORY=PASS");

    var race = await Task.WhenAll(
        Post(http, supervisor, $"/api/lecturer/student-groups/{fixture.RaceGroupId}/progress",
            new { newStatus = "SUSPENDED", expectedCurrentStatus = "IN_PROGRESS", content = "Race pause" }),
        Post(http, main, $"/api/lecturer/student-groups/{fixture.RaceGroupId}/progress",
            new { newStatus = "COMPLETED", expectedCurrentStatus = "IN_PROGRESS", content = "Race complete" }));
    if (race.Count(x => x.Status == 201) != 1
        || race.Count(x => x.Status == 409 && x.Code == "CONCURRENCY_CONFLICT") != 1)
        throw new InvalidOperationException("Expected one successful transition and one CONCURRENCY_CONFLICT: "
            + string.Join(", ", race.Select(x => $"{x.Status}/{x.Code}")));
    Console.WriteLine("CONCURRENT_TRANSITIONS=PASS " + string.Join(" ", race.Select(x => $"{x.Status}/{x.Code ?? "-"}")));
}
finally
{
    if (!api.HasExited) api.Kill(true);
    await api.WaitForExitAsync();
}

await Verify(options, fixture);
var proposal5After = await Proposal5Snapshot(options);
if (proposal5Before != proposal5After)
    throw new InvalidOperationException($"Proposal ID 5 changed: before={proposal5Before}, after={proposal5After}");

Console.WriteLine($"FIXTURE_PREFIX={fixture.Prefix}");
Console.WriteLine($"PROPOSAL_5_BEFORE_AFTER={proposal5Before}");
Console.WriteLine("PROGRESS_WORKFLOW_5L2_API_MYSQL=PASS");

static async Task<Fixture> Seed(DbContextOptions<AppDbContext> options)
{
    await using var db = new AppDbContext(options);
    var now = DateTime.UtcNow;
    var prefix = "it5l2" + now.ToString("yyyyMMddHHmmssfff");
    var facultyId = await db.Faculties.OrderBy(x => x.Id).Select(x => x.Id).FirstAsync();
    var hasher = new BCryptPasswordHasher(4);
    User NewUser(string suffix, UserRole role) => new()
    {
        Username = prefix + suffix,
        PasswordHash = hasher.Hash(Password),
        FullName = prefix + " " + suffix,
        Role = role,
        FacultyId = facultyId,
        IsActive = true,
        MustChangePassword = false,
        PasswordChangedAt = now
    };

    var admin = NewUser("admin", UserRole.Admin);
    var main = NewUser("main", UserRole.Lecturer);
    var supervisor = NewUser("supervisor", UserRole.Lecturer);
    var support = NewUser("support", UserRole.Lecturer);
    var outsider = NewUser("outsider", UserRole.Lecturer);
    var student = NewUser("student", UserRole.Student);
    var removedStudent = NewUser("removed", UserRole.Student);
    db.Users.AddRange(admin, main, supervisor, support, outsider, student, removedStudent);
    await db.SaveChangesAsync();
    db.Lecturers.AddRange(
        new Lecturer { UserId = main.Id, LecturerCode = prefix + "M" },
        new Lecturer { UserId = supervisor.Id, LecturerCode = prefix + "S" },
        new Lecturer { UserId = support.Id, LecturerCode = prefix + "P" },
        new Lecturer { UserId = outsider.Id, LecturerCode = prefix + "O" });
    db.Students.AddRange(
        new Student { UserId = student.Id, StudentCode = prefix + "01" },
        new Student { UserId = removedStudent.Id, StudentCode = prefix + "02" });
    await db.SaveChangesAsync();

    async Task<(TopicClass Class, StudentGroup Group, TopicAssignment Assignment)> CreateGraph(string suffix, ClassStatus classStatus)
    {
        var topicClass = new TopicClass
        {
            Code = (prefix + suffix).ToUpperInvariant(), Name = prefix + " class " + suffix,
            Semester = "1", AcademicYear = "2026", FacultyId = facultyId,
            MainLecturerId = main.Id, CreatedById = admin.Id, Status = classStatus,
            RegistrationStart = now.AddDays(-10), RegistrationEnd = now.AddDays(-1),
            MinGroupSize = 1, MaxGroupSize = 3
        };
        db.TopicClasses.Add(topicClass);
        await db.SaveChangesAsync();
        var lecturerGroup = new LecturerGroup
        {
            ClassId = topicClass.Id, Name = prefix + " lecturers " + suffix,
            CreatedById = main.Id, IsActive = true
        };
        db.LecturerGroups.Add(lecturerGroup);
        await db.SaveChangesAsync();
        db.LecturerGroupMembers.AddRange(
            new LecturerGroupMember { GroupId = lecturerGroup.Id, LecturerId = supervisor.Id, Role = LecturerGroupRole.Leader, AssignedById = main.Id, AssignedAt = now },
            new LecturerGroupMember { GroupId = lecturerGroup.Id, LecturerId = support.Id, Role = LecturerGroupRole.Support, AssignedById = main.Id, AssignedAt = now });
        var topic = new Topic
        {
            ClassId = topicClass.Id, LecturerGroupId = lecturerGroup.Id,
            Code = (prefix + "T" + suffix).ToUpperInvariant(), Title = prefix + " topic " + suffix,
            Description = "5L2", Objective = "5L2", SupervisorLecturerId = supervisor.Id,
            MaxMember = 3, RegistrationStatus = TopicRegistrationStatus.Locked,
            Status = TopicStatus.Published, CreatedById = supervisor.Id
        };
        db.Topics.Add(topic);
        db.ClassStudents.AddRange(
            new ClassStudent { ClassId = topicClass.Id, StudentId = student.Id, AddedById = admin.Id, AddedAt = now },
            new ClassStudent { ClassId = topicClass.Id, StudentId = removedStudent.Id, AddedById = admin.Id, AddedAt = now, RemovedAt = now });
        await db.SaveChangesAsync();
        var group = new StudentGroup { ClassId = topicClass.Id, Name = prefix + " group " + suffix, LeaderStudentId = student.Id };
        db.StudentGroups.Add(group);
        await db.SaveChangesAsync();
        db.StudentGroupMembers.AddRange(
            new StudentGroupMember { GroupId = group.Id, ClassId = topicClass.Id, StudentId = student.Id, JoinedAt = now },
            new StudentGroupMember { GroupId = group.Id, ClassId = topicClass.Id, StudentId = removedStudent.Id, JoinedAt = now });
        var request = new TopicRequest
        {
            ClassId = topicClass.Id, StudentGroupId = group.Id, LecturerGroupId = lecturerGroup.Id,
            TopicId = topic.Id, Type = RequestType.Register, SubmittedById = student.Id,
            Status = RequestStatus.Approved, ReviewedById = supervisor.Id, ClosedAt = now
        };
        db.TopicRequests.Add(request);
        await db.SaveChangesAsync();
        var assignment = new TopicAssignment
        {
            ClassId = topicClass.Id, TopicId = topic.Id, StudentGroupId = group.Id,
            RequestId = request.Id, AssignedById = supervisor.Id, AssignedAt = now,
            ProgressStatus = ProgressStatus.InProgress
        };
        db.TopicAssignments.Add(assignment);
        await db.SaveChangesAsync();
        return (topicClass, group, assignment);
    }

    var normal = await CreateGraph("N", ClassStatus.Closed);
    var race = await CreateGraph("R", ClassStatus.Open);
    return new Fixture(prefix, main.Username, supervisor.Username, support.Username, outsider.Username,
        student.Username, normal.Class.Id, normal.Group.Id, normal.Assignment.Id,
        race.Class.Id, race.Group.Id, race.Assignment.Id, student.Id, removedStudent.Id);
}

static async Task Verify(DbContextOptions<AppDbContext> options, Fixture fixture)
{
    await using var db = new AppDbContext(options);
    var normal = await db.TopicAssignments.SingleAsync(x => x.Id == fixture.NormalAssignmentId);
    if (normal.ProgressStatus != ProgressStatus.Completed) throw new InvalidOperationException("Normal assignment is not completed.");
    if (await db.ProgressUpdates.CountAsync(x => x.AssignmentId == normal.Id) != 4)
        throw new InvalidOperationException("Unexpected number of normal progress rows.");
    var actions = new[] { "ASSIGNMENT_SUSPENDED", "ASSIGNMENT_RESUMED", "ASSIGNMENT_COMPLETED" };
    foreach (var action in actions)
        if (await db.AuditLogs.CountAsync(x => x.Action == action && x.EntityId == normal.Id.ToString()) != 1)
            throw new InvalidOperationException($"Audit {action} was not written exactly once.");
    var race = await db.TopicAssignments.SingleAsync(x => x.Id == fixture.RaceAssignmentId);
    if (race.ProgressStatus is not (ProgressStatus.Suspended or ProgressStatus.Completed))
        throw new InvalidOperationException("Race assignment has an invalid final status.");
    if (await db.ProgressUpdates.CountAsync(x => x.AssignmentId == race.Id) != 1)
        throw new InvalidOperationException("Race wrote more than one progress row.");
    if (await db.Notifications.AnyAsync(x => x.UserId == fixture.RemovedStudentId
        && (x.Type == "ASSIGNMENT_SUSPENDED" || x.Type == "ASSIGNMENT_RESUMED" || x.Type == "ASSIGNMENT_COMPLETED" || x.Type == "PROGRESS_UPDATED")))
        throw new InvalidOperationException("Removed student received a progress notification.");
    if (!await db.Notifications.AnyAsync(x => x.UserId == fixture.StudentId
        && (x.Type == "ASSIGNMENT_COMPLETED" || x.Type == "ASSIGNMENT_SUSPENDED")))
        throw new InvalidOperationException("Eligible student did not receive progress notifications.");
    Console.WriteLine("MYSQL_HISTORY_AUDIT_NOTIFICATION=PASS");
}

static async Task<string> Proposal5Snapshot(DbContextOptions<AppDbContext> options)
{
    await using var db = new AppDbContext(options);
    var request = await db.TopicRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == 5);
    return request is null
        ? "MISSING"
        : $"{request.Id}|{request.Status}|{request.StudentGroupId?.ToString() ?? "NULL"}|{request.TopicId?.ToString() ?? "NULL"}|{request.UpdatedAt:O}";
}

static void Require(ApiResult result, int status, string? code)
{
    if (result.Status != status || (code is not null && result.Code != code))
        throw new InvalidOperationException($"Expected {status}/{code ?? "-"}, got {result.Status}/{result.Code ?? "-"}: {result.Body}");
}

static async Task<string> Login(HttpClient http, string username)
{
    using var json = await Send(http, HttpMethod.Post, "/api/auth/login", null,
        new { username, password = Password }, 200);
    return json.RootElement.GetProperty("data").GetProperty("accessToken").GetString()!;
}

static async Task<ApiResult> Post(HttpClient http, string token, string path, object body)
{
    using var request = new HttpRequestMessage(HttpMethod.Post, path);
    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    request.Content = JsonContent.Create(body);
    using var response = await http.SendAsync(request);
    var text = await response.Content.ReadAsStringAsync();
    string? code = null;
    if (!string.IsNullOrWhiteSpace(text))
    {
        using var json = JsonDocument.Parse(text);
        if (json.RootElement.TryGetProperty("code", out var value)) code = value.GetString();
    }
    return new ApiResult((int)response.StatusCode, code, text);
}

static async Task<JsonDocument> Get(HttpClient http, string token, string path, int expectedStatus) =>
    await Send(http, HttpMethod.Get, path, token, null, expectedStatus);

static async Task<JsonDocument> Send(HttpClient http, HttpMethod method, string path, string? token, object? body, int expectedStatus)
{
    using var request = new HttpRequestMessage(method, path);
    if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    if (body is not null) request.Content = JsonContent.Create(body);
    using var response = await http.SendAsync(request);
    var text = await response.Content.ReadAsStringAsync();
    if ((int)response.StatusCode != expectedStatus)
        throw new InvalidOperationException($"{method} {path}: {(int)response.StatusCode} {text}");
    return JsonDocument.Parse(text);
}

static Process StartApi(string project, int port)
{
    var start = new ProcessStartInfo("dotnet")
    {
        WorkingDirectory = Path.GetDirectoryName(project)!, UseShellExecute = false,
        RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true
    };
    foreach (var value in new[] { "run", "--no-build", "--project", project, "--no-launch-profile" }) start.ArgumentList.Add(value);
    start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
    start.Environment["ASPNETCORE_URLS"] = $"http://127.0.0.1:{port}";
    start.Environment["CDTN_CONNECTION_STRING_NAME"] = ConnectionKey;
    var process = Process.Start(start)!;
    process.BeginOutputReadLine();
    process.BeginErrorReadLine();
    return process;
}

static async Task WaitForApi(HttpClient http, Process process)
{
    for (var i = 0; i < 120; i++)
    {
        if (process.HasExited) throw new InvalidOperationException("API exited while starting.");
        try
        {
            using var response = await http.GetAsync("/api/topic-periods");
            if ((int)response.StatusCode == 410) return;
        }
        catch (HttpRequestException) { }
        await Task.Delay(250);
    }
    throw new TimeoutException("API did not start.");
}

static int FreePort()
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
    listener.Stop();
    return port;
}

file sealed record ApiResult(int Status, string? Code, string Body);
file sealed record Fixture(string Prefix, string MainUsername, string SupervisorUsername,
    string SupportUsername, string OutsiderUsername, string StudentUsername,
    int NormalClassId, int NormalGroupId, int NormalAssignmentId,
    int RaceClassId, int RaceGroupId, int RaceAssignmentId, int StudentId, int RemovedStudentId);
