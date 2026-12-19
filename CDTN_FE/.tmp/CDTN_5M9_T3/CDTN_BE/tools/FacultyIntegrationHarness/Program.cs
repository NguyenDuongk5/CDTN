using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using CDTN.BLL.Auth;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MySqlConnector;

const string connectionKey = "FacultyIntegrationTest";
const string migrationId = "20261103102831_AddTopicClassFaculty";
const string testPassword = "Faculty2A!Test2026";
var repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
var apiProject = Path.Combine(repo, "CDTN.API", "CDTN.API.csproj");

var config = new ConfigurationBuilder()
    .AddUserSecrets(Assembly.GetExecutingAssembly(), optional: false)
    .Build();
var rawConnection = config.GetConnectionString(connectionKey)
    ?? throw new InvalidOperationException($"Missing ConnectionStrings:{connectionKey}.");
var cs = new MySqlConnectionStringBuilder(rawConnection);
if (string.IsNullOrWhiteSpace(cs.Database) || cs.Database.Equals("cdtn", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("The integration connection does not name a safe test database.");

await using var connection = new MySqlConnection(cs.ConnectionString);
await connection.OpenAsync();
var selectedDatabase = Convert.ToString(await Scalar(connection, "SELECT DATABASE()"));
if (!string.Equals(selectedDatabase, cs.Database, StringComparison.OrdinalIgnoreCase)
    || string.Equals(selectedDatabase, "cdtn", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("SELECT DATABASE() did not confirm the configured test database.");
Console.WriteLine($"DATABASE_VERIFIED={selectedDatabase}");

var before = await Counts(connection);
var beforeMigrations = await MigrationHistory(connection);
var hadFacultyColumn = Convert.ToInt32(await Scalar(connection,
    "SELECT COUNT(*) FROM information_schema.columns WHERE table_schema = DATABASE() AND table_name='topic_classes' AND column_name='faculty_id'")) == 1;
var preexistingClassIds = await Ids(connection, "SELECT id FROM topic_classes ORDER BY id");
Console.WriteLine($"MIGRATION_BEFORE={string.Join(',', beforeMigrations)}");
Console.WriteLine($"COUNTS_BEFORE={Format(before)}");

var options = new DbContextOptionsBuilder<AppDbContext>()
    .UseMySql(cs.ConnectionString, ServerVersion.AutoDetect(cs.ConnectionString))
    .UseSnakeCaseNamingConvention()
    .Options;
await using (var db = new AppDbContext(options))
    await db.Database.MigrateAsync();

var afterMigrations = await MigrationHistory(connection);
if (!afterMigrations.Contains(migrationId)) throw new Exception("AddTopicClassFaculty was not applied.");
var after = await Counts(connection);
if (!before.SequenceEqual(after)) throw new Exception("Business row counts changed while applying the migration.");
if (!hadFacultyColumn && preexistingClassIds.Count > 0)
{
    var nonNull = Convert.ToInt32(await Scalar(connection,
        $"SELECT COUNT(*) FROM topic_classes WHERE id IN ({string.Join(',', preexistingClassIds)}) AND faculty_id IS NOT NULL"));
    if (nonNull != 0) throw new Exception("A legacy class was assigned a faculty during migration.");
}
Console.WriteLine($"MIGRATION_AFTER={string.Join(',', afterMigrations)}");
Console.WriteLine($"COUNTS_AFTER={Format(after)}");
Console.WriteLine("LEGACY_FACULTY_NULL_PRESERVED=PASS");

await VerifyForeignKey(connection);
Console.WriteLine("MYSQL_FK_INVALID_REFERENCE=PASS");
Console.WriteLine("MYSQL_FK_RESTRICT=PASS");

var fixture = await SeedFixture(options);
var port = FreePort();
using var api = StartApi(apiProject, port);
try
{
    using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
    await WaitForApi(http, api);
    await RunApiTests(http, fixture, options);
    Console.WriteLine("API_INTEGRATION=PASS");
}
finally
{
    if (!api.HasExited) api.Kill(entireProcessTree: true);
    await api.WaitForExitAsync();
}

static async Task RunApiTests(HttpClient http, Fixture f, DbContextOptions<AppDbContext> options)
{
    var admin = await Login(http, f.AdminUsername);
    var main = await Login(http, f.MainUsername);
    var assigned = await Login(http, f.AssignedUsername);
    var outsider = await Login(http, f.OutsiderUsername);
    var student = await Login(http, f.StudentUsername);
    var removed = await Login(http, f.RemovedStudentUsername);
    var sameFaculty = await Login(http, f.SameFacultyStudentUsername);
    var inactiveToken = await Login(http, f.InactiveStudentUsername);

    await Expect(http, HttpMethod.Get, "/api/topic-periods", null, null, 410);

    var validCreate = new
    {
        code = f.Prefix + "-API", name = "Integration API class", semester = "HK1", academicYear = "2026-2027",
        description = "fixture", facultyId = f.FacultyId, registrationStart = "2026-12-01T00:00:00Z",
        registrationEnd = "2027-01-01T00:00:00Z", minGroupSize = 1, maxGroupSize = 3,
        allowProposal = true, approvalPolicy = "GROUP_LEADER", mainLecturerId = f.MainId
    };
    var created = await Expect(http, HttpMethod.Post, "/api/admin/classes", admin, validCreate, 201);
    var createdId = created.RootElement.GetProperty("data").GetProperty("id").GetInt32();
    await Expect(http, HttpMethod.Post, "/api/admin/classes", admin, new
    {
        code = f.Prefix + "-NOFAC", name = "No faculty", semester = "HK1", academicYear = "2026",
        registrationStart = "2026-12-01T00:00:00Z", registrationEnd = "2027-01-01T00:00:00Z",
        minGroupSize = 1, maxGroupSize = 3, allowProposal = true, approvalPolicy = "GROUP_LEADER"
    }, 400);
    await Expect(http, HttpMethod.Post, "/api/admin/classes", admin, new
    {
        code = f.Prefix + "-BADFAC", name = "Bad faculty", semester = "HK1", academicYear = "2026", facultyId = 2147483000,
        registrationStart = "2026-12-01T00:00:00Z", registrationEnd = "2027-01-01T00:00:00Z",
        minGroupSize = 1, maxGroupSize = 3, allowProposal = true, approvalPolicy = "GROUP_LEADER"
    }, 400);
    await Expect(http, HttpMethod.Put, $"/api/admin/classes/{createdId}", admin, new
    {
        code = f.Prefix + "-API", name = "Integration API class updated", semester = "HK1", academicYear = "2026-2027",
        description = "updated", facultyId = f.OtherFacultyId, registrationStart = "2026-12-01T00:00:00Z",
        registrationEnd = "2027-01-02T00:00:00Z", minGroupSize = 1, maxGroupSize = 3,
        allowProposal = true, approvalPolicy = "GROUP_LEADER"
    }, 200);

    var legacy = await Expect(http, HttpMethod.Get, $"/api/admin/classes/{f.LegacyClassId}", admin, null, 200);
    if (legacy.RootElement.GetProperty("data").GetProperty("facultyId").ValueKind != JsonValueKind.Null)
        throw new Exception("Legacy class facultyId was not null.");
    await Expect(http, HttpMethod.Put, $"/api/admin/classes/{f.LegacyClassId}/main-lecturer", admin,
        new { lecturerId = f.MainId }, 200);
    await Expect(http, HttpMethod.Post, $"/api/admin/classes/{f.LegacyClassId}/open", admin, null, 200);

    await Expect(http, HttpMethod.Get, $"/api/lecturer/classes/{f.ClassId}", main, null, 200);
    await Expect(http, HttpMethod.Get, $"/api/lecturer/classes/{f.ClassId}", assigned, null, 200);
    await Expect(http, HttpMethod.Get, $"/api/lecturer/classes/{f.ClassId}", outsider, null, 404);
    await Expect(http, HttpMethod.Get, $"/api/lecturer/topics/{f.OtherTopicId}", assigned, null, 404);

    var lecturerPage = await Expect(http, HttpMethod.Get, "/api/lecturer/classes?page=1&pageSize=1", assigned, null, 200);
    var lecturerData = lecturerPage.RootElement.GetProperty("data");
    if (lecturerData.GetProperty("total").GetInt32() != 1 || lecturerData.GetProperty("items").GetArrayLength() != 1)
        throw new Exception("Lecturer pagination leaked classes.");

    var studentPage = await Expect(http, HttpMethod.Get, "/api/student/classes?page=1&pageSize=1", student, null, 200);
    var studentData = studentPage.RootElement.GetProperty("data");
    if (studentData.GetProperty("total").GetInt32() != 1 || studentData.GetProperty("items").GetArrayLength() != 1)
        throw new Exception("Student pagination leaked classes.");
    await Expect(http, HttpMethod.Get, $"/api/student/classes/{f.ClassId}", student, null, 200);
    await Expect(http, HttpMethod.Get, $"/api/student/classes/{f.ClassId}", removed, null, 404);
    await Expect(http, HttpMethod.Get, $"/api/student/classes/{f.ClassId}", sameFaculty, null, 404);

    await Expect(http, HttpMethod.Patch, $"/api/lecturer/lecturer-groups/{f.ActiveGroupId}/status", main,
        new { isActive = false }, 200);
    await Expect(http, HttpMethod.Get, $"/api/lecturer/classes/{f.ClassId}", assigned, null, 404);

    await using (var db = new AppDbContext(options))
    {
        var inactive = await db.Users.FindAsync(f.InactiveStudentId) ?? throw new Exception("Inactive fixture missing.");
        inactive.IsActive = false;
        await db.SaveChangesAsync();
    }
    await Expect(http, HttpMethod.Get, "/api/student/classes", inactiveToken, null, 401);
}

static async Task<string> Login(HttpClient http, string username)
{
    var result = await Expect(http, HttpMethod.Post, "/api/auth/login", null,
        new { username, password = testPassword }, 200);
    return result.RootElement.GetProperty("data").GetProperty("accessToken").GetString()
        ?? throw new Exception("Login response had no access token.");
}

static async Task<JsonDocument> Expect(HttpClient http, HttpMethod method, string path, string? token, object? body, int status)
{
    using var request = new HttpRequestMessage(method, path);
    if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    if (body is not null) request.Content = JsonContent.Create(body);
    using var response = await http.SendAsync(request);
    var text = await response.Content.ReadAsStringAsync();
    if ((int)response.StatusCode != status)
        throw new Exception($"{method} {path}: expected {status}, got {(int)response.StatusCode}; body={SafeBody(text)}");
    return string.IsNullOrWhiteSpace(text) ? JsonDocument.Parse("{}") : JsonDocument.Parse(text);
}

static string SafeBody(string body)
{
    try
    {
        using var json = JsonDocument.Parse(body);
        if (json.RootElement.TryGetProperty("code", out var code)) return $"code={code.GetString()}";
        return "json-response";
    }
    catch { return "non-json-response"; }
}

static async Task<Fixture> SeedFixture(DbContextOptions<AppDbContext> options)
{
    await using var db = new AppDbContext(options);
    var prefix = "it2a" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");
    var hasher = new BCryptPasswordHasher(workFactor: 4);
    User User(string suffix, UserRole role, int? faculty, bool active = true) => new()
    {
        Username = prefix + suffix, PasswordHash = hasher.Hash(testPassword), FullName = "Fixture " + suffix,
        Role = role, IsActive = active, MustChangePassword = false, FacultyId = faculty
    };

    var faculty = new Faculty { Code = ("F" + prefix)[..Math.Min(30, prefix.Length + 1)].ToUpperInvariant(), Name = "Faculty " + prefix };
    var otherFaculty = new Faculty { Code = ("O" + prefix)[..Math.Min(30, prefix.Length + 1)].ToUpperInvariant(), Name = "Other faculty " + prefix };
    db.Faculties.AddRange(faculty, otherFaculty);
    await db.SaveChangesAsync();

    var admin = User("adm", UserRole.Admin, null);
    var main = User("main", UserRole.Lecturer, faculty.Id);
    var assigned = User("asg", UserRole.Lecturer, faculty.Id);
    var outsider = User("out", UserRole.Lecturer, faculty.Id);
    var student = User("stu", UserRole.Student, faculty.Id);
    var removed = User("rem", UserRole.Student, faculty.Id);
    var sameFaculty = User("same", UserRole.Student, faculty.Id);
    var inactive = User("inactive", UserRole.Student, faculty.Id);
    db.Users.AddRange(admin, main, assigned, outsider, student, removed, sameFaculty, inactive);
    await db.SaveChangesAsync();
    db.Lecturers.AddRange(
        new Lecturer { UserId = main.Id, LecturerCode = prefix + "M" },
        new Lecturer { UserId = assigned.Id, LecturerCode = prefix + "A" },
        new Lecturer { UserId = outsider.Id, LecturerCode = prefix + "O" });
    db.Students.AddRange(
        new Student { UserId = student.Id, StudentCode = prefix + "S" },
        new Student { UserId = removed.Id, StudentCode = prefix + "R" },
        new Student { UserId = sameFaculty.Id, StudentCode = prefix + "F" },
        new Student { UserId = inactive.Id, StudentCode = prefix + "I" });
    await db.SaveChangesAsync();

    var legacy = new TopicClass
    {
        Code = prefix + "L", Name = "Legacy fixture", Semester = "HK1", AcademicYear = "2026",
        RegistrationStart = DateTime.UtcNow.AddDays(-1), RegistrationEnd = DateTime.UtcNow.AddDays(30),
        Status = ClassStatus.Draft, CreatedById = admin.Id
    };
    var cls = new TopicClass
    {
        Code = prefix + "C", Name = "Visible fixture", Semester = "HK1", AcademicYear = "2026", FacultyId = faculty.Id,
        MainLecturerId = main.Id, RegistrationStart = DateTime.UtcNow.AddDays(-1), RegistrationEnd = DateTime.UtcNow.AddDays(30),
        Status = ClassStatus.Open, CreatedById = admin.Id
    };
    db.TopicClasses.AddRange(legacy, cls);
    await db.SaveChangesAsync();
    var activeGroup = new LecturerGroup { ClassId = cls.Id, Name = "Active " + prefix, IsActive = true, CreatedById = main.Id };
    var otherGroup = new LecturerGroup { ClassId = cls.Id, Name = "Other " + prefix, IsActive = true, CreatedById = main.Id };
    db.LecturerGroups.AddRange(activeGroup, otherGroup);
    await db.SaveChangesAsync();
    db.LecturerGroupMembers.AddRange(
        new LecturerGroupMember { GroupId = activeGroup.Id, LecturerId = assigned.Id, Role = LecturerGroupRole.Support, AssignedById = main.Id, AssignedAt = DateTime.UtcNow },
        new LecturerGroupMember { GroupId = otherGroup.Id, LecturerId = main.Id, Role = LecturerGroupRole.Leader, AssignedById = main.Id, AssignedAt = DateTime.UtcNow });
    var topic = new Topic { ClassId = cls.Id, LecturerGroupId = otherGroup.Id, Title = "Other topic " + prefix, Description = "fixture", Status = TopicStatus.Published, CreatedById = main.Id };
    db.Topics.Add(topic);
    db.ClassStudents.AddRange(
        new ClassStudent { ClassId = cls.Id, StudentId = student.Id, AddedById = admin.Id, AddedAt = DateTime.UtcNow },
        new ClassStudent { ClassId = cls.Id, StudentId = removed.Id, AddedById = admin.Id, AddedAt = DateTime.UtcNow.AddMinutes(-2), RemovedAt = DateTime.UtcNow.AddMinutes(-1), RemovedById = admin.Id },
        new ClassStudent { ClassId = cls.Id, StudentId = inactive.Id, AddedById = admin.Id, AddedAt = DateTime.UtcNow });
    await db.SaveChangesAsync();
    Console.WriteLine($"FIXTURE_PREFIX={prefix}");
    return new Fixture(prefix, faculty.Id, otherFaculty.Id, admin.Username, main.Username, assigned.Username, outsider.Username,
        student.Username, removed.Username, sameFaculty.Username, inactive.Username, main.Id, inactive.Id,
        legacy.Id, cls.Id, activeGroup.Id, topic.Id);
}

static Process StartApi(string project, int port)
{
    var start = new ProcessStartInfo("dotnet")
    {
        WorkingDirectory = Path.GetDirectoryName(project)!, UseShellExecute = false,
        RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true
    };
    start.ArgumentList.Add("run"); start.ArgumentList.Add("--no-build"); start.ArgumentList.Add("--project"); start.ArgumentList.Add(project);
    start.ArgumentList.Add("--no-launch-profile");
    start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
    start.Environment["ASPNETCORE_URLS"] = $"http://127.0.0.1:{port}";
    start.Environment["CDTN_CONNECTION_STRING_NAME"] = connectionKey;
    var process = Process.Start(start) ?? throw new Exception("Could not start API.");
    process.OutputDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) Console.WriteLine("API_LOG=" + e.Data); };
    process.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) Console.WriteLine("API_ERR=" + e.Data); };
    process.BeginOutputReadLine(); process.BeginErrorReadLine();
    return process;
}

static async Task WaitForApi(HttpClient http, Process api)
{
    for (var i = 0; i < 120; i++)
    {
        if (api.HasExited) throw new Exception($"API exited during startup with code {api.ExitCode}.");
        try { using var response = await http.GetAsync("/api/topic-periods"); if ((int)response.StatusCode == 410) return; }
        catch (HttpRequestException) { }
        await Task.Delay(250);
    }
    throw new TimeoutException("API did not start in time.");
}

static int FreePort()
{
    var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
    var port = ((IPEndPoint)listener.LocalEndpoint).Port; listener.Stop(); return port;
}

static async Task VerifyForeignKey(MySqlConnection connection)
{
    await using var tx = await connection.BeginTransactionAsync();
    try
    {
        await using var userCommand = connection.CreateCommand();
        userCommand.Transaction = tx; userCommand.CommandText = "SELECT id FROM users ORDER BY id LIMIT 1";
        var createdBy = Convert.ToInt32(await userCommand.ExecuteScalarAsync());
        await using var bad = connection.CreateCommand();
        bad.Transaction = tx;
        bad.CommandText = "INSERT INTO topic_classes(code,name,semester,academic_year,faculty_id,status,min_group_size,max_group_size,allow_proposal,approval_policy,created_by_id,created_at,updated_at) VALUES(@c,'FK invalid','HK1','2026',2147483000,'DRAFT',1,3,1,'GROUP_LEADER',@u,UTC_TIMESTAMP(6),UTC_TIMESTAMP(6))";
        bad.Parameters.AddWithValue("@c", "BAD" + Guid.NewGuid().ToString("N")[..20]);
        bad.Parameters.AddWithValue("@u", createdBy);
        try { await bad.ExecuteNonQueryAsync(); throw new Exception("Invalid faculty FK was accepted."); }
        catch (MySqlException e) when (e.Number == 1452) { }

        await using var insertFaculty = connection.CreateCommand();
        insertFaculty.Transaction = tx;
        insertFaculty.CommandText = "INSERT INTO faculties(code,name,created_at,updated_at) VALUES(@c,@n,UTC_TIMESTAMP(6),UTC_TIMESTAMP(6)); SELECT LAST_INSERT_ID();";
        insertFaculty.Parameters.AddWithValue("@c", "FK" + Guid.NewGuid().ToString("N")[..20]);
        insertFaculty.Parameters.AddWithValue("@n", "FK test " + Guid.NewGuid().ToString("N"));
        var facultyId = Convert.ToInt32(await insertFaculty.ExecuteScalarAsync());
        await using var attach = connection.CreateCommand(); attach.Transaction = tx;
        attach.CommandText = "INSERT INTO topic_classes(code,name,semester,academic_year,faculty_id,status,min_group_size,max_group_size,allow_proposal,approval_policy,created_by_id,created_at,updated_at) VALUES(@c,'FK restrict','HK1','2026',@f,'DRAFT',1,3,1,'GROUP_LEADER',@u,UTC_TIMESTAMP(6),UTC_TIMESTAMP(6))";
        attach.Parameters.AddWithValue("@c", "RST" + Guid.NewGuid().ToString("N")[..20]);
        attach.Parameters.AddWithValue("@f", facultyId); attach.Parameters.AddWithValue("@u", createdBy);
        await attach.ExecuteNonQueryAsync();
        await using var delete = connection.CreateCommand(); delete.Transaction = tx;
        delete.CommandText = "DELETE FROM faculties WHERE id=@f"; delete.Parameters.AddWithValue("@f", facultyId);
        try { await delete.ExecuteNonQueryAsync(); throw new Exception("RESTRICT did not block faculty deletion."); }
        catch (MySqlException e) when (e.Number == 1451) { }
    }
    finally { await tx.RollbackAsync(); }
}

static async Task<Dictionary<string, long>> Counts(MySqlConnection c)
{
    var tables = new[] { "topic_classes", "users", "faculties", "class_students", "lecturer_groups", "lecturer_group_members" };
    var result = new Dictionary<string, long>();
    foreach (var table in tables) result[table] = Convert.ToInt64(await Scalar(c, $"SELECT COUNT(*) FROM `{table}`"));
    return result;
}

static string Format(Dictionary<string, long> counts) => string.Join(',', counts.Select(x => $"{x.Key}:{x.Value}"));

static async Task<List<string>> MigrationHistory(MySqlConnection c)
{
    var result = new List<string>();
    await using var command = c.CreateCommand(); command.CommandText = "SELECT migration_id FROM __EFMigrationsHistory ORDER BY migration_id";
    await using var reader = await command.ExecuteReaderAsync(); while (await reader.ReadAsync()) result.Add(reader.GetString(0));
    return result;
}

static async Task<List<int>> Ids(MySqlConnection c, string sql)
{
    var result = new List<int>(); await using var command = c.CreateCommand(); command.CommandText = sql;
    await using var reader = await command.ExecuteReaderAsync(); while (await reader.ReadAsync()) result.Add(reader.GetInt32(0)); return result;
}

static async Task<object?> Scalar(MySqlConnection c, string sql)
{
    await using var command = c.CreateCommand(); command.CommandText = sql; return await command.ExecuteScalarAsync();
}

file sealed record Fixture(string Prefix, int FacultyId, int OtherFacultyId, string AdminUsername,
    string MainUsername, string AssignedUsername, string OutsiderUsername, string StudentUsername,
    string RemovedStudentUsername, string SameFacultyStudentUsername, string InactiveStudentUsername,
    int MainId, int InactiveStudentId, int LegacyClassId, int ClassId, int ActiveGroupId, int OtherTopicId);
