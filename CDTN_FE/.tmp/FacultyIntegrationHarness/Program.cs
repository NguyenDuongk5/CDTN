using System.Reflection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using CDTN.API.Controllers;
using CDTN.BLL.Auth;
using CDTN.DAL;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.UserSecrets;
using MySqlConnector;

const string TestConnectionKey = "ConnectionStrings:FacultyIntegrationTest";
const string PreferredDatabase = "cdtn_faculty_test";
const string AdminUsername = "faculty_admin";
const string AdminPassword = "FacultyTest2026x";
const string StudentUsername = "faculty_student";
const string StudentPassword = "FacultyStudent2026x";

var command = args.FirstOrDefault() ?? "prepare";
var apiAssembly = typeof(AdminController).Assembly;
var configuration = new ConfigurationBuilder().AddUserSecrets(apiAssembly, optional: false).Build();

try
{
    if (command == "prepare") await PrepareAsync();
    else if (command == "migrate-fixture") await MigrateAndVerifyAsync();
    else if (command == "api-tests") await RunApiTestsAsync();
    else if (command == "align-admin-seed") await AlignAdminWithSeedAsync();
    else throw new InvalidOperationException("Unsupported harness command.");
}
catch (Exception exception)
{
    Console.Error.WriteLine($"HARNESS_FAILED={exception.GetType().Name}");
    Environment.ExitCode = 1;
}

async Task PrepareAsync()
{
    var raw = configuration.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(raw)) throw new InvalidOperationException("Default connection is not configured.");

    MySqlConnectionStringBuilder source;
    try { source = new MySqlConnectionStringBuilder(raw); }
    catch { throw new InvalidOperationException("Default connection is not a valid MySQL connection string."); }

    Console.WriteLine($"SOURCE_SERVER={source.Server}");
    Console.WriteLine($"SOURCE_PORT={source.Port}");
    Console.WriteLine($"SOURCE_DATABASE={source.Database}");

    var serverBuilder = new MySqlConnectionStringBuilder(source.ConnectionString) { Database = "" };
    await using var server = new MySqlConnection(serverBuilder.ConnectionString);
    await server.OpenAsync();

    var database = PreferredDatabase;
    if (await DatabaseExistsAsync(server, database))
        database = $"{PreferredDatabase}_{DateTime.UtcNow:yyyyMMddHHmmss}";
    if (!System.Text.RegularExpressions.Regex.IsMatch(database, "^[a-z0-9_]+$"))
        throw new InvalidOperationException("Unsafe generated database name.");

    await using (var create = new MySqlCommand(
        $"CREATE DATABASE `{database}` CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci", server))
        await create.ExecuteNonQueryAsync();

    var testBuilder = new MySqlConnectionStringBuilder(source.ConnectionString) { Database = database };
    SaveUserSecret(apiAssembly, TestConnectionKey, testBuilder.ConnectionString);

    await using var test = new MySqlConnection(testBuilder.ConnectionString);
    await test.OpenAsync();
    await using var selected = new MySqlCommand("SELECT DATABASE()", test);
    var selectedDatabase = Convert.ToString(await selected.ExecuteScalarAsync());
    if (!string.Equals(database, selectedDatabase, StringComparison.Ordinal))
        throw new InvalidOperationException("SELECT DATABASE() did not return the test database.");

    Console.WriteLine($"TEST_DATABASE={database}");
    Console.WriteLine($"SELECT_DATABASE={selectedDatabase}");
    Console.WriteLine("TEST_SECRET_CONFIGURED=True");
}

async Task MigrateAndVerifyAsync()
{
    var raw = configuration[TestConnectionKey];
    if (string.IsNullOrWhiteSpace(raw)) throw new InvalidOperationException("Faculty integration connection is not configured.");
    var builder = new MySqlConnectionStringBuilder(raw);
    if (!builder.Database.StartsWith(PreferredDatabase, StringComparison.Ordinal))
        throw new InvalidOperationException("Refusing to use a database outside the faculty test naming convention.");

    var options = new DbContextOptionsBuilder<AppDbContext>()
        .UseMySql(builder.ConnectionString, ServerVersion.AutoDetect(builder.ConnectionString))
        .UseSnakeCaseNamingConvention()
        .Options;
    await using var db = new AppDbContext(options);
    var migrator = db.GetService<IMigrator>();
    await migrator.MigrateAsync("20261021143402_InitialCreate");

    await using var connection = new MySqlConnection(builder.ConnectionString);
    await connection.OpenAsync();
    var selectedDatabase = Convert.ToString(await new MySqlCommand("SELECT DATABASE()", connection).ExecuteScalarAsync());
    if (!string.Equals(builder.Database, selectedDatabase, StringComparison.Ordinal))
        throw new InvalidOperationException("Migration connection is not using the expected test database.");

    var adminId = await InsertLegacyUserAsync(connection, AdminUsername, AdminPassword, "Quản trị test", "ADMIN");
    var lecturerId = await InsertLegacyUserAsync(connection, "legacy_lecturer", "LegacyLecturer2026x", "Giảng viên cũ", "LECTURER");
    var studentId = await InsertLegacyUserAsync(connection, StudentUsername, StudentPassword, "Sinh viên cũ", "STUDENT");
    await ExecuteAsync(connection, "INSERT INTO `lecturers` (`user_id`,`lecturer_code`) VALUES (@id,'GV-LEGACY')", ("@id", lecturerId));
    await ExecuteAsync(connection, "INSERT INTO `students` (`user_id`,`student_code`) VALUES (@id,'SV-LEGACY')", ("@id", studentId));
    await ExecuteAsync(connection,
        "INSERT INTO `refresh_tokens` (`user_id`,`token_hash`,`expires_at`,`created_at`) VALUES (@id,@hash,UTC_TIMESTAMP(6) + INTERVAL 1 DAY,UTC_TIMESTAMP(6))",
        ("@id", studentId), ("@hash", new string('a', 64)));
    await ExecuteAsync(connection,
        "INSERT INTO `audit_logs` (`actor_user_id`,`action`,`entity_type`,`entity_id`,`created_at`) VALUES (@id,'LEGACY_FIXTURE','User',@entity,UTC_TIMESTAMP(6))",
        ("@id", adminId), ("@entity", studentId.ToString()));

    var beforeUsers = await ScalarLongAsync(connection, "SELECT COUNT(*) FROM `users`");
    var beforeProfiles = await ScalarLongAsync(connection, "SELECT (SELECT COUNT(*) FROM `lecturers`) + (SELECT COUNT(*) FROM `students`)");
    var beforeRelated = await ScalarLongAsync(connection, "SELECT (SELECT COUNT(*) FROM `refresh_tokens`) + (SELECT COUNT(*) FROM `audit_logs`)");

    await migrator.MigrateAsync("20261101154649_AddFaculties");

    var afterUsers = await ScalarLongAsync(connection, "SELECT COUNT(*) FROM `users`");
    var afterProfiles = await ScalarLongAsync(connection, "SELECT (SELECT COUNT(*) FROM `lecturers`) + (SELECT COUNT(*) FROM `students`)");
    var afterRelated = await ScalarLongAsync(connection, "SELECT (SELECT COUNT(*) FROM `refresh_tokens`) + (SELECT COUNT(*) FROM `audit_logs`)");
    var nullFaculties = await ScalarLongAsync(connection, "SELECT COUNT(*) FROM `users` WHERE `faculty_id` IS NULL");
    if (beforeUsers != afterUsers || beforeProfiles != afterProfiles || beforeRelated != afterRelated || nullFaculties != afterUsers)
        throw new InvalidOperationException("Legacy data was not preserved by AddFaculties.");

    var fkRejected = await ExpectMySqlErrorAsync(1452, async () =>
        await ExecuteAsync(connection, "UPDATE `users` SET `faculty_id`=999999999 WHERE `id`=@id", ("@id", studentId)));

    await ExecuteAsync(connection,
        "INSERT INTO `faculties` (`code`,`name`,`created_at`,`updated_at`) VALUES ('TMP_UNIQUE','Khoa kiểm tra unique',UTC_TIMESTAMP(6),UTC_TIMESTAMP(6))");
    var codeUnique = await ExpectMySqlErrorAsync(1062, async () =>
        await ExecuteAsync(connection,
            "INSERT INTO `faculties` (`code`,`name`,`created_at`,`updated_at`) VALUES ('TMP_UNIQUE','Tên khác',UTC_TIMESTAMP(6),UTC_TIMESTAMP(6))"));
    var nameUnique = await ExpectMySqlErrorAsync(1062, async () =>
        await ExecuteAsync(connection,
            "INSERT INTO `faculties` (`code`,`name`,`created_at`,`updated_at`) VALUES ('TMP_OTHER','Khoa kiểm tra unique',UTC_TIMESTAMP(6),UTC_TIMESTAMP(6))"));
    await ExecuteAsync(connection, "DELETE FROM `faculties` WHERE `code`='TMP_UNIQUE'");

    Console.WriteLine($"TEST_DATABASE={builder.Database}");
    Console.WriteLine($"SELECT_DATABASE={selectedDatabase}");
    Console.WriteLine($"LEGACY_USERS_PRESERVED={beforeUsers == afterUsers}");
    Console.WriteLine($"LEGACY_PROFILES_PRESERVED={beforeProfiles == afterProfiles}");
    Console.WriteLine($"LEGACY_RELATED_PRESERVED={beforeRelated == afterRelated}");
    Console.WriteLine($"LEGACY_FACULTY_NULL={nullFaculties == afterUsers}");
    Console.WriteLine($"FOREIGN_KEY_ENFORCED={fkRejected}");
    Console.WriteLine($"UNIQUE_CODE_ENFORCED={codeUnique}");
    Console.WriteLine($"UNIQUE_NAME_ENFORCED={nameUnique}");
}

async Task RunApiTestsAsync()
{
    using var admin = new HttpClient { BaseAddress = new Uri("http://localhost:5150") };
    admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LoginAsync(admin, AdminUsername, AdminPassword));

    var empty = await SendAsync(admin, HttpMethod.Get, "/api/admin/faculties");
    Require(empty.Status == HttpStatusCode.OK && empty.Data?["data"]?.AsArray().Count == 0, "FACULTY_LIST_EMPTY");
    Pass("FACULTY_LIST_EMPTY");

    var created = await SendAsync(admin, HttpMethod.Post, "/api/admin/faculties", new { code = "CNTT", name = "Công nghệ thông tin" });
    Require(created.Status == HttpStatusCode.Created, "FACULTY_CREATE");
    var facultyId = created.Data?["data"]?["id"]?.GetValue<int>() ?? 0;
    Require(facultyId > 0, "FACULTY_CREATE_ID");
    Pass("FACULTY_CREATE");

    var updated = await SendAsync(admin, HttpMethod.Put, $"/api/admin/faculties/{facultyId}",
        new { code = "CNTT", name = "Công nghệ thông tin và Truyền thông" });
    Require(updated.Status == HttpStatusCode.OK && updated.Data?["data"]?["name"]?.GetValue<string>() == "Công nghệ thông tin và Truyền thông", "FACULTY_UPDATE");
    Pass("FACULTY_UPDATE");

    var duplicateCode = await SendAsync(admin, HttpMethod.Post, "/api/admin/faculties", new { code = "cntt", name = "Tên khoa khác" });
    Require(duplicateCode.Status == HttpStatusCode.Conflict && HasFieldError(duplicateCode.Data, "code"), "FACULTY_DUPLICATE_CODE");
    Pass("FACULTY_DUPLICATE_CODE");
    var duplicateName = await SendAsync(admin, HttpMethod.Post, "/api/admin/faculties", new { code = "OTHER", name = "Công nghệ thông tin và Truyền thông" });
    Require(duplicateName.Status == HttpStatusCode.Conflict && HasFieldError(duplicateName.Data, "name"), "FACULTY_DUPLICATE_NAME");
    Pass("FACULTY_DUPLICATE_NAME");

    var lecturerMissingFaculty = await SendAsync(admin, HttpMethod.Post, "/api/admin/lecturers", new
    {
        username = "gv_missing_faculty", fullName = "GV thiếu khoa", lecturerCode = "GV-MISSING"
    });
    Require(lecturerMissingFaculty.Status == HttpStatusCode.BadRequest && HasFieldError(lecturerMissingFaculty.Data, "facultyId"), "LECTURER_REQUIRES_FACULTY");
    Pass("LECTURER_REQUIRES_FACULTY");

    var studentInvalidFaculty = await SendAsync(admin, HttpMethod.Post, "/api/admin/students", new
    {
        username = "sv_invalid_faculty", fullName = "SV sai khoa", studentCode = "SV-INVALID", facultyId = 999999999
    });
    Require(studentInvalidFaculty.Status == HttpStatusCode.BadRequest && HasFieldError(studentInvalidFaculty.Data, "facultyId"), "STUDENT_REJECTS_UNKNOWN_FACULTY");
    Pass("STUDENT_REJECTS_UNKNOWN_FACULTY");

    var validLecturer = await SendAsync(admin, HttpMethod.Post, "/api/admin/lecturers", new
    {
        username = "gv_faculty_valid", fullName = "GV có khoa", lecturerCode = "GV-VALID", facultyId
    });
    Require(validLecturer.Status == HttpStatusCode.Created && validLecturer.Data?["data"]?["account"]?["facultyId"]?.GetValue<int>() == facultyId,
        "LECTURER_CREATE_VALID_FACULTY");
    Pass("LECTURER_CREATE_VALID_FACULTY");

    var validStudent = await SendAsync(admin, HttpMethod.Post, "/api/admin/students", new
    {
        username = "sv_faculty_valid", fullName = "SV có khoa", studentCode = "SV-VALID", facultyId
    });
    Require(validStudent.Status == HttpStatusCode.Created && validStudent.Data?["data"]?["account"]?["facultyId"]?.GetValue<int>() == facultyId,
        "STUDENT_CREATE_VALID_FACULTY");
    Pass("STUDENT_CREATE_VALID_FACULTY");

    var legacyList = await SendAsync(admin, HttpMethod.Get, "/api/admin/lecturers?page=1&pageSize=50&keyword=legacy_lecturer");
    var legacy = legacyList.Data?["data"]?["items"]?.AsArray().SingleOrDefault();
    Require(legacyList.Status == HttpStatusCode.OK && legacy?["facultyId"] is null, "LEGACY_ACCOUNT_VISIBLE_WITH_NULL_FACULTY");
    var legacyId = legacy?["id"]?.GetValue<int>() ?? 0;
    Pass("LEGACY_ACCOUNT_VISIBLE_WITH_NULL_FACULTY");

    var assignLegacy = await SendAsync(admin, HttpMethod.Put, $"/api/admin/lecturers/{legacyId}", new
    {
        fullName = "Giảng viên cũ", lecturerCode = "GV-LEGACY", facultyId
    });
    Require(assignLegacy.Status == HttpStatusCode.OK && assignLegacy.Data?["data"]?["facultyId"]?.GetValue<int>() == facultyId, "LEGACY_ACCOUNT_ASSIGN_FACULTY");
    Pass("LEGACY_ACCOUNT_ASSIGN_FACULTY");

    var secondFaculty = await SendAsync(admin, HttpMethod.Post, "/api/admin/faculties", new { code = "KT", name = "Kinh tế" });
    var secondFacultyId = secondFaculty.Data?["data"]?["id"]?.GetValue<int>() ?? 0;
    var changeLegacy = await SendAsync(admin, HttpMethod.Put, $"/api/admin/lecturers/{legacyId}", new
    {
        fullName = "Giảng viên cũ", lecturerCode = "GV-LEGACY", facultyId = secondFacultyId
    });
    Require(changeLegacy.Status == HttpStatusCode.OK && changeLegacy.Data?["data"]?["facultyId"]?.GetValue<int>() == secondFacultyId, "LEGACY_ACCOUNT_CHANGE_FACULTY");
    Pass("LEGACY_ACCOUNT_CHANGE_FACULTY");

    using var student = new HttpClient { BaseAddress = admin.BaseAddress };
    student.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LoginAsync(student, StudentUsername, StudentPassword));
    var forbidden = await SendAsync(student, HttpMethod.Post, "/api/admin/faculties", new { code = "NO", name = "Không được phép" });
    Require(forbidden.Status == HttpStatusCode.Forbidden, "NON_ADMIN_FORBIDDEN");
    Pass("NON_ADMIN_FORBIDDEN");

    var selfUpdate = await SendAsync(student, HttpMethod.Put, "/api/auth/me", new { facultyId });
    Require(selfUpdate.Status == HttpStatusCode.MethodNotAllowed, "NO_SELF_FACULTY_UPDATE_ENDPOINT");
    var legacyStudentList = await SendAsync(admin, HttpMethod.Get, $"/api/admin/students?page=1&pageSize=50&keyword={StudentUsername}");
    var legacyStudent = legacyStudentList.Data?["data"]?["items"]?.AsArray().SingleOrDefault();
    Require(legacyStudent?["facultyId"] is null, "SELF_UPDATE_DID_NOT_MUTATE_FACULTY");
    Pass("NO_SELF_FACULTY_UPDATE_ENDPOINT");
    Pass("SELF_UPDATE_DID_NOT_MUTATE_FACULTY");
}

async Task AlignAdminWithSeedAsync()
{
    var raw = configuration[TestConnectionKey];
    var seedUsername = configuration["Seed:AdminUsername"]?.Trim();
    var seedPassword = configuration["Seed:AdminPassword"];
    if (string.IsNullOrWhiteSpace(raw) || string.IsNullOrWhiteSpace(seedUsername) || string.IsNullOrWhiteSpace(seedPassword))
        throw new InvalidOperationException("Test connection or seed Admin credentials are not configured.");
    var builder = new MySqlConnectionStringBuilder(raw);
    if (!builder.Database.StartsWith(PreferredDatabase, StringComparison.Ordinal))
        throw new InvalidOperationException("Refusing to update credentials outside the faculty test database.");

    await using var connection = new MySqlConnection(builder.ConnectionString);
    await connection.OpenAsync();
    await using var command = new MySqlCommand(
        "UPDATE `users` SET `username`=@username,`password_hash`=@hash,`must_change_password`=0,`updated_at`=UTC_TIMESTAMP(6) WHERE `username`=@fixture AND `role`='ADMIN'", connection);
    command.Parameters.AddWithValue("@username", seedUsername);
    command.Parameters.AddWithValue("@hash", BCrypt.Net.BCrypt.HashPassword(seedPassword, 4));
    command.Parameters.AddWithValue("@fixture", AdminUsername);
    if (await command.ExecuteNonQueryAsync() != 1)
        throw new InvalidOperationException("Fixture Admin was not found or could not be aligned.");
    Console.WriteLine("TEST_ADMIN_ALIGNED_WITH_SEED_USER_SECRETS=True");
}

static async Task<string> LoginAsync(HttpClient client, string username, string password)
{
    var result = await SendAsync(client, HttpMethod.Post, "/api/auth/login", new { username, password });
    Require(result.Status == HttpStatusCode.OK, "LOGIN");
    return result.Data?["data"]?["accessToken"]?.GetValue<string>()
           ?? throw new InvalidOperationException("Login did not return an access token.");
}

static async Task<(HttpStatusCode Status, JsonNode? Data)> SendAsync(HttpClient client, HttpMethod method, string path, object? body = null)
{
    using var request = new HttpRequestMessage(method, path);
    if (body is not null) request.Content = JsonContent.Create(body);
    using var response = await client.SendAsync(request);
    JsonNode? data = null;
    if (response.Content.Headers.ContentLength is null or > 0)
    {
        var text = await response.Content.ReadAsStringAsync();
        if (!string.IsNullOrWhiteSpace(text)) data = JsonNode.Parse(text);
    }
    return (response.StatusCode, data);
}

static bool HasFieldError(JsonNode? response, string field) => response?["errors"]?[field]?.AsArray().Count > 0;

static void Require(bool condition, string scenario)
{
    if (!condition) throw new InvalidOperationException($"Scenario failed: {scenario}");
}

static void Pass(string scenario) => Console.WriteLine($"API_{scenario}=PASS");

static async Task<bool> DatabaseExistsAsync(MySqlConnection connection, string database)
{
    await using var command = new MySqlCommand("SELECT COUNT(*) FROM information_schema.schemata WHERE schema_name=@name", connection);
    command.Parameters.AddWithValue("@name", database);
    return Convert.ToInt64(await command.ExecuteScalarAsync()) > 0;
}

static void SaveUserSecret(Assembly assembly, string key, string value)
{
    var id = assembly.GetCustomAttribute<UserSecretsIdAttribute>()?.UserSecretsId
             ?? throw new InvalidOperationException("API assembly has no UserSecretsId.");
    var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "UserSecrets", id, "secrets.json");
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    var root = File.Exists(path)
        ? JsonNode.Parse(File.ReadAllText(path))?.AsObject() ?? new JsonObject()
        : new JsonObject();
    root[key] = value;
    File.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
}

static async Task<long> InsertLegacyUserAsync(MySqlConnection connection, string username, string password, string fullName, string role)
{
    var command = new MySqlCommand("""
        INSERT INTO `users` (`username`,`password_hash`,`full_name`,`role`,`is_active`,`must_change_password`,`password_changed_at`,`created_at`,`updated_at`)
        VALUES (@username,@hash,@name,@role,1,0,UTC_TIMESTAMP(6),UTC_TIMESTAMP(6),UTC_TIMESTAMP(6));
        """, connection);
    command.Parameters.AddWithValue("@username", username);
    command.Parameters.AddWithValue("@hash", BCrypt.Net.BCrypt.HashPassword(password, 4));
    command.Parameters.AddWithValue("@name", fullName);
    command.Parameters.AddWithValue("@role", role);
    await command.ExecuteNonQueryAsync();
    return command.LastInsertedId;
}

static async Task ExecuteAsync(MySqlConnection connection, string sql, params (string Name, object Value)[] parameters)
{
    await using var command = new MySqlCommand(sql, connection);
    foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
    await command.ExecuteNonQueryAsync();
}

static async Task<long> ScalarLongAsync(MySqlConnection connection, string sql) =>
    Convert.ToInt64(await new MySqlCommand(sql, connection).ExecuteScalarAsync());

static async Task<bool> ExpectMySqlErrorAsync(int number, Func<Task> action)
{
    try { await action(); return false; }
    catch (MySqlException exception) when (exception.Number == number) { return true; }
}
