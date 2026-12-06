using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using CDTN.API.Controllers;
using CDTN.DAL;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using MySqlConnector;

const string ConnectionKey = "ConnectionStrings:FacultyIntegrationTest";
const string DatabasePrefix = "cdtn_faculty_test";
const string LecturerUsername = "period_lecturer";
const string LecturerPassword = "PeriodLecturer2026x";
const string NoFacultyUsername = "period_no_faculty";
const string StudentUsername = "period_student";
const string StudentPassword = "PeriodStudent2026x";

var configuration = new ConfigurationBuilder()
    .AddUserSecrets(typeof(AdminController).Assembly, optional: false).Build();
try
{
    var command = args.FirstOrDefault() ?? "migrate";
    if (command == "migrate") await MigrateAsync();
    else if (command == "fixtures") await FixturesAsync();
    else if (command == "constraints") await ConstraintsAsync();
    else if (command == "api-tests") await ApiTestsAsync();
    else if (command == "api-tests-3b") await ApiTests3BAsync();
    else if (command == "api-tests-3c") await ApiTests3CAsync();
    else if (command == "api-tests-3d") await ApiTests3DAsync();
    else throw new InvalidOperationException("Unsupported harness command.");
}
catch (Exception ex)
{
    Console.Error.WriteLine($"HARNESS_FAILED={ex.GetType().Name}:{ex.Message}");
    Environment.ExitCode = 1;
}

MySqlConnectionStringBuilder TestBuilder()
{
    var raw = configuration[ConnectionKey];
    if (string.IsNullOrWhiteSpace(raw)) throw new InvalidOperationException("Test connection is not configured.");
    var builder = new MySqlConnectionStringBuilder(raw);
    if (!builder.Database.StartsWith(DatabasePrefix, StringComparison.Ordinal))
        throw new InvalidOperationException("Refusing database outside the verified test naming convention.");
    return builder;
}

async Task<MySqlConnection> VerifiedConnectionAsync()
{
    var builder = TestBuilder();
    var connection = new MySqlConnection(builder.ConnectionString);
    await connection.OpenAsync();
    var selected = Convert.ToString(await new MySqlCommand("SELECT DATABASE()", connection).ExecuteScalarAsync());
    if (!string.Equals(builder.Database, selected, StringComparison.Ordinal))
        throw new InvalidOperationException("SELECT DATABASE() mismatch.");
    Console.WriteLine($"SELECT_DATABASE={selected}");
    return connection;
}

async Task MigrateAsync()
{
    var builder = TestBuilder();
    await using var connection = await VerifiedConnectionAsync();
    var usersBefore = await ScalarAsync(connection, "SELECT COUNT(*) FROM users");
    var facultiesBefore = await ScalarAsync(connection, "SELECT COUNT(*) FROM faculties");
    var classesBefore = await ScalarAsync(connection, "SELECT COUNT(*) FROM topic_classes");

    var options = new DbContextOptionsBuilder<AppDbContext>()
        .UseMySql(builder.ConnectionString, DbSetup.ServerVersion)
        .UseSnakeCaseNamingConvention().Options;
    await using var db = new AppDbContext(options);
    await db.GetService<IMigrator>().MigrateAsync("20261101161241_AddTopicPeriods");

    Require(usersBefore == await ScalarAsync(connection, "SELECT COUNT(*) FROM users"), "USERS_PRESERVED");
    Require(facultiesBefore == await ScalarAsync(connection, "SELECT COUNT(*) FROM faculties"), "FACULTIES_PRESERVED");
    Require(classesBefore == await ScalarAsync(connection, "SELECT COUNT(*) FROM topic_classes"), "OLD_CLASSES_PRESERVED");
    Require(await ScalarAsync(connection, "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=DATABASE() AND table_name IN ('topic_periods','period_members')") == 2, "TABLES_CREATED");
    Require(await ScalarAsync(connection, "SELECT COUNT(*) FROM information_schema.referential_constraints WHERE constraint_schema=DATABASE() AND table_name IN ('topic_periods','period_members') AND delete_rule='RESTRICT'") == 4, "RESTRICT_FKS");
    Require(await ScalarAsync(connection, "SELECT COUNT(*) FROM information_schema.statistics WHERE table_schema=DATABASE() AND table_name='period_members' AND index_name='ix_period_members_period_id_user_id' AND non_unique=0") == 2, "UNIQUE_MEMBER_INDEX");
    Console.WriteLine("MIGRATION_TOPIC_PERIODS=PASS");
    Console.WriteLine("MIGRATION_EXISTING_DATA_PRESERVED=PASS");
    Console.WriteLine("MYSQL_FK_AND_UNIQUE_METADATA=PASS");
}

async Task FixturesAsync()
{
    await using var connection = await VerifiedConnectionAsync();
    var facultyId = await ScalarAsync(connection, "SELECT id FROM faculties ORDER BY id LIMIT 1");
    if (facultyId == 0)
    {
        await ExecuteAsync(connection, "INSERT INTO faculties(code,name,created_at,updated_at) VALUES('PERIOD','Khoa kiểm thử đợt',UTC_TIMESTAMP(6),UTC_TIMESTAMP(6))");
        facultyId = await ScalarAsync(connection, "SELECT LAST_INSERT_ID()");
    }
    await EnsureUserAsync(connection, LecturerUsername, LecturerPassword, "Giảng viên kiểm thử đợt", "LECTURER", facultyId, true, "GV-PERIOD");
    await EnsureUserAsync(connection, NoFacultyUsername, LecturerPassword, "Giảng viên chưa khoa", "LECTURER", null, true, "GV-NOFAC");
    await EnsureUserAsync(connection, StudentUsername, StudentPassword, "Sinh viên kiểm thử đợt", "STUDENT", facultyId, true, "SV-PERIOD");
    await EnsureUserAsync(connection, "period_inactive", LecturerPassword, "Giảng viên khóa", "LECTURER", facultyId, false, "GV-INACTIVE");
    await EnsureUserAsync(connection, "period_racer1", StudentPassword, "Sinh viên tranh chỗ 1", "STUDENT", facultyId, true, "SV-RACER1");
    await EnsureUserAsync(connection, "period_racer2", StudentPassword, "Sinh viên tranh chỗ 2", "STUDENT", facultyId, true, "SV-RACER2");
    var otherFacultyId = await ScalarAsync(connection, "SELECT id FROM faculties WHERE code='PERIOD_OTHER' LIMIT 1");
    if (otherFacultyId == 0)
    {
        await ExecuteAsync(connection, "INSERT INTO faculties(code,name,created_at,updated_at) VALUES('PERIOD_OTHER','Khoa khác kiểm thử',UTC_TIMESTAMP(6),UTC_TIMESTAMP(6))");
        otherFacultyId = await ScalarAsync(connection, "SELECT LAST_INSERT_ID()");
    }
    await EnsureUserAsync(connection, "period_other_faculty", StudentPassword, "Sinh viên khác khoa", "STUDENT", otherFacultyId, true, "SV-OTHERFAC");
    Console.WriteLine("TOPIC_PERIOD_FIXTURES=PASS");
}

async Task ConstraintsAsync()
{
    await using var connection = await VerifiedConnectionAsync();
    var periodId = await ScalarAsync(connection, "SELECT id FROM topic_periods ORDER BY id LIMIT 1");
    var userId = await ScalarAsync(connection, "SELECT user_id FROM period_members WHERE period_id=@period LIMIT 1", ("@period", periodId));
    Require(periodId > 0 && userId > 0, "CONSTRAINT_FIXTURE_EXISTS");
    var unique = await ExpectMySqlAsync(1062, () => ExecuteAsync(connection,
        "INSERT INTO period_members(period_id,user_id,member_role,status,join_date) VALUES(@period,@user,'OWNER','JOINED',UTC_TIMESTAMP(6))",
        ("@period", periodId), ("@user", userId)));
    var foreignKey = await ExpectMySqlAsync(1452, () => ExecuteAsync(connection,
        "INSERT INTO period_members(period_id,user_id,member_role,status,join_date) VALUES(2147483647,@user,'STUDENT','JOINED',UTC_TIMESTAMP(6))",
        ("@user", userId)));
    Require(unique, "UNIQUE_ENFORCED");
    Require(foreignKey, "FK_ENFORCED");
    Console.WriteLine("MYSQL_UNIQUE_PERIOD_USER_ENFORCED=PASS");
    Console.WriteLine("MYSQL_FOREIGN_KEY_ENFORCED=PASS");
}

async Task ApiTestsAsync()
{
    using var lecturer = new HttpClient { BaseAddress = new Uri("http://localhost:5150") };
    lecturer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LoginAsync(lecturer, LecturerUsername, LecturerPassword));
    var now = DateTime.UtcNow;
    var payload = new { name = "Đợt công khai API", description = "Integration", isPublic = true, maxMember = 5, allowProposal = true, startDate = now.AddHours(-1), endDate = now.AddDays(5), ownerId = 999999 };
    var created = await SendAsync(lecturer, HttpMethod.Post, "/api/topic-periods", payload);
    Require(created.Status == HttpStatusCode.Created, "LECTURER_CREATE_PUBLIC");
    var periodId = created.Json?["data"]?["id"]?.GetValue<int>() ?? 0;
    var lecturerId = created.Json?["data"]?["ownerId"]?.GetValue<int>() ?? 0;
    Require(periodId > 0 && lecturerId != 999999 && created.Json?["data"]?["joinedMemberCount"]?.GetValue<int>() == 1, "OWNER_FROM_IDENTITY");
    Require(created.Json?["data"]?["isOwner"]?.GetValue<bool>() == true && created.Json?["data"]?["status"]?.GetValue<string>() == "OPEN", "OWNER_CONTEXT");
    Pass("LECTURER_CREATE_PUBLIC"); Pass("OWNER_FROM_IDENTITY_AND_SINGLE_MEMBER");

    var faculty = await SendAsync(lecturer, HttpMethod.Post, "/api/topic-periods", new { name = "Đợt theo khoa API", isPublic = false, maxMember = 2, allowProposal = false, startDate = now, endDate = now.AddDays(4) });
    Require(faculty.Status == HttpStatusCode.Created && faculty.Json?["data"]?["facultyId"] is not null, "FACULTY_PERIOD"); Pass("FACULTY_PERIOD");

    using var noFaculty = new HttpClient { BaseAddress = lecturer.BaseAddress };
    noFaculty.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LoginAsync(noFaculty, NoFacultyUsername, LecturerPassword));
    var rejectedFaculty = await SendAsync(noFaculty, HttpMethod.Post, "/api/topic-periods", new { name = "Sai", isPublic = false, maxMember = 2, startDate = now, endDate = now.AddDays(2) });
    Require(rejectedFaculty.Status == HttpStatusCode.BadRequest && rejectedFaculty.Json?["errors"]?["facultyId"] is not null, "NO_FACULTY_REJECTED"); Pass("NO_FACULTY_REJECTED");

    var invalidCapacity = await SendAsync(lecturer, HttpMethod.Post, "/api/topic-periods", new { name = "Sai", isPublic = true, maxMember = 0, startDate = now, endDate = now.AddDays(2) });
    var invalidDates = await SendAsync(lecturer, HttpMethod.Post, "/api/topic-periods", new { name = "Sai", isPublic = true, maxMember = 1, startDate = now.AddDays(2), endDate = now.AddDays(1) });
    Require(invalidCapacity.Status == HttpStatusCode.BadRequest && invalidDates.Status == HttpStatusCode.BadRequest, "VALIDATION"); Pass("VALIDATION");

    using var student = new HttpClient { BaseAddress = lecturer.BaseAddress };
    student.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LoginAsync(student, StudentUsername, StudentPassword));
    var studentCreate = await SendAsync(student, HttpMethod.Post, "/api/topic-periods", payload);
    Require(studentCreate.Status == HttpStatusCode.Forbidden, "STUDENT_CREATE_FORBIDDEN");
    var studentDetail = await SendAsync(student, HttpMethod.Get, $"/api/topic-periods/{periodId}");
    Require(studentDetail.Status == HttpStatusCode.OK && studentDetail.Json?["data"]?["isOwner"]?.GetValue<bool>() == false && studentDetail.Json?["data"]?["myMembershipStatus"] is null, "STUDENT_VIEW_CONTEXT");
    Pass("STUDENT_CREATE_FORBIDDEN"); Pass("STUDENT_VIEW_CONTEXT");

    var adminUsername = configuration["Seed:AdminUsername"]!;
    var adminPassword = configuration["Seed:AdminPassword"]!;
    using var admin = new HttpClient { BaseAddress = lecturer.BaseAddress };
    admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LoginAsync(admin, adminUsername, adminPassword));
    Require((await SendAsync(admin, HttpMethod.Post, "/api/topic-periods", payload)).Status == HttpStatusCode.Forbidden, "ADMIN_CREATE_FORBIDDEN");
    Require((await SendAsync(admin, HttpMethod.Get, "/api/topic-periods?page=1&pageSize=10")).Status == HttpStatusCode.OK, "ADMIN_VIEW");
    Pass("ADMIN_CREATE_FORBIDDEN"); Pass("ADMIN_VIEW");

    Require((await SendAsync(new HttpClient { BaseAddress = lecturer.BaseAddress }, HttpMethod.Post, "/api/auth/login", new { username = "period_inactive", password = LecturerPassword })).Status == HttpStatusCode.Forbidden, "INACTIVE_REJECTED"); Pass("INACTIVE_REJECTED");

    await using (var connection = await VerifiedConnectionAsync())
    {
        await ExecuteAsync(connection, "UPDATE topic_periods SET start_date=UTC_TIMESTAMP(6)-INTERVAL 2 DAY,end_date=UTC_TIMESTAMP(6)-INTERVAL 1 MINUTE,status='OPEN' WHERE id=@id", ("@id", periodId));
        Require(await ScalarAsync(connection, "SELECT COUNT(*) FROM period_members WHERE period_id=@id AND user_id=@user AND member_role='OWNER' AND status='JOINED'", ("@id", periodId), ("@user", lecturerId)) == 1, "MYSQL_SINGLE_OWNER");
    }
    var expired = await SendAsync(student, HttpMethod.Get, $"/api/topic-periods/{periodId}");
    Require(expired.Json?["data"]?["status"]?.GetValue<string>() == "CLOSED" && expired.Json?["data"]?["isRegistrationOpen"]?.GetValue<bool>() == false, "EFFECTIVE_CLOSED");
    Pass("MYSQL_SINGLE_OWNER"); Pass("EFFECTIVE_CLOSED_WITHOUT_DB_STATUS_UPDATE");
}

async Task ApiTests3BAsync()
{
    var baseAddress = new Uri("http://localhost:5150");
    using var owner = await ClientAsync(baseAddress, LecturerUsername, LecturerPassword);
    using var student = await ClientAsync(baseAddress, StudentUsername, StudentPassword);
    using var legacyNoFaculty = await ClientAsync(baseAddress, NoFacultyUsername, LecturerPassword);
    using var otherFaculty = await ClientAsync(baseAddress, "period_other_faculty", StudentPassword);
    using var racer1 = await ClientAsync(baseAddress, "period_racer1", StudentPassword);
    using var racer2 = await ClientAsync(baseAddress, "period_racer2", StudentPassword);
    var now = DateTime.UtcNow;

    async Task<int> CreateAsync(string name, bool isPublic, int max, DateTime? start = null, DateTime? end = null)
    {
        var response = await SendAsync(owner, HttpMethod.Post, "/api/topic-periods", new
        {
            name, isPublic, maxMember = max, allowProposal = true,
            startDate = start ?? now.AddMinutes(-5), endDate = end ?? now.AddDays(2)
        });
        Require(response.Status == HttpStatusCode.Created, "CREATE_PERIOD_3B");
        return response.Json?["data"]?["id"]?.GetValue<int>() ?? 0;
    }

    var publicId = await CreateAsync("3B Public " + Guid.NewGuid(), true, 5);
    var publicJoin = await SendAsync(legacyNoFaculty, HttpMethod.Post, $"/api/topic-periods/{publicId}/join");
    Require(publicJoin.Status == HttpStatusCode.OK && publicJoin.Json?["data"]?["member"]?["memberRole"]?.GetValue<string>() == "LECTURER", "PUBLIC_NULL_FACULTY");
    Pass("PUBLIC_ACCEPTS_NULL_FACULTY");

    var facultyId = await CreateAsync("3B Faculty " + Guid.NewGuid(), false, 5);
    Require((await SendAsync(student, HttpMethod.Post, $"/api/topic-periods/{facultyId}/join")).Status == HttpStatusCode.OK, "MATCH_FACULTY");
    Require((await SendAsync(otherFaculty, HttpMethod.Post, $"/api/topic-periods/{facultyId}/join")).Status == HttpStatusCode.Forbidden, "WRONG_FACULTY");
    Pass("FACULTY_MATCH_AND_MISMATCH");

    using var anonymous = new HttpClient { BaseAddress = baseAddress };
    Require((await SendAsync(anonymous, HttpMethod.Post, "/api/auth/login", new { username = "period_inactive", password = LecturerPassword })).Status == HttpStatusCode.Forbidden, "INACTIVE");
    var admin = await ClientAsync(baseAddress, configuration["Seed:AdminUsername"]!, configuration["Seed:AdminPassword"]!);
    Require((await SendAsync(admin, HttpMethod.Post, $"/api/topic-periods/{publicId}/join")).Status == HttpStatusCode.Forbidden, "ADMIN_JOIN");
    Pass("ADMIN_AND_INACTIVE_REJECTED");

    var futureId = await CreateAsync("3B Future " + Guid.NewGuid(), true, 3, now.AddDays(1), now.AddDays(2));
    Require((await SendAsync(student, HttpMethod.Post, $"/api/topic-periods/{futureId}/join")).Status == HttpStatusCode.Conflict, "FUTURE_JOIN");
    var lockedId = await CreateAsync("3B Locked " + Guid.NewGuid(), true, 3);
    var closedId = await CreateAsync("3B Closed " + Guid.NewGuid(), true, 3);
    var expiredId = await CreateAsync("3B Expired " + Guid.NewGuid(), true, 3);
    await using (var c = await VerifiedConnectionAsync())
    {
        await ExecuteAsync(c, "UPDATE topic_periods SET status='LOCKED' WHERE id=@id", ("@id", lockedId));
        await ExecuteAsync(c, "UPDATE topic_periods SET status='CLOSED' WHERE id=@id", ("@id", closedId));
        await ExecuteAsync(c, "UPDATE topic_periods SET start_date=UTC_TIMESTAMP(6)-INTERVAL 2 DAY,end_date=UTC_TIMESTAMP(6)-INTERVAL 1 MINUTE WHERE id=@id", ("@id", expiredId));
    }
    Require((await SendAsync(student, HttpMethod.Post, $"/api/topic-periods/{lockedId}/join")).Status == HttpStatusCode.Conflict, "LOCKED_JOIN");
    Require((await SendAsync(student, HttpMethod.Post, $"/api/topic-periods/{closedId}/join")).Status == HttpStatusCode.Conflict, "CLOSED_JOIN");
    Require((await SendAsync(student, HttpMethod.Post, $"/api/topic-periods/{expiredId}/join")).Status == HttpStatusCode.Conflict, "EXPIRED_JOIN");
    Pass("TIME_AND_STATUS_GATES");

    var fullId = await CreateAsync("3B Full " + Guid.NewGuid(), true, 1);
    var full = await SendAsync(student, HttpMethod.Post, $"/api/topic-periods/{fullId}/join");
    Require(full.Status == HttpStatusCode.Conflict && full.Json?["code"]?.GetValue<string>() == "IN_USE", "OWNER_CAPACITY");
    Pass("OWNER_COUNTS_TOWARD_CAPACITY");

    var lifecycleId = await CreateAsync("3B Lifecycle " + Guid.NewGuid(), true, 4);
    await using (var c = await VerifiedConnectionAsync())
    {
        var beforeJoin = await ScalarAsync(c, "SELECT COUNT(*) FROM audit_logs WHERE action='PERIOD_MEMBER_JOINED' AND JSON_EXTRACT(details,'$.PeriodId')=@id", ("@id", lifecycleId));
        var first = await SendAsync(student, HttpMethod.Post, $"/api/topic-periods/{lifecycleId}/join");
        var second = await SendAsync(student, HttpMethod.Post, $"/api/topic-periods/{lifecycleId}/join");
        Require(first.Json?["data"]?["changed"]?.GetValue<bool>() == true && second.Json?["data"]?["changed"]?.GetValue<bool>() == false, "JOIN_IDEMPOTENT");
        var memberId = await ScalarAsync(c, "SELECT id FROM period_members WHERE period_id=@id AND user_id=(SELECT id FROM users WHERE username=@username)", ("@id", lifecycleId), ("@username", StudentUsername));
        var leave1 = await SendAsync(student, HttpMethod.Post, $"/api/topic-periods/{lifecycleId}/leave");
        var leave2 = await SendAsync(student, HttpMethod.Post, $"/api/topic-periods/{lifecycleId}/leave");
        Require(leave1.Json?["data"]?["changed"]?.GetValue<bool>() == true && leave2.Json?["data"]?["changed"]?.GetValue<bool>() == false, "LEAVE_IDEMPOTENT");
        Require((await SendAsync(student, HttpMethod.Post, $"/api/topic-periods/{lifecycleId}/join")).Status == HttpStatusCode.OK, "REJOIN");
        Require(memberId == await ScalarAsync(c, "SELECT id FROM period_members WHERE period_id=@id AND user_id=(SELECT id FROM users WHERE username=@username)", ("@id", lifecycleId), ("@username", StudentUsername)), "REUSE_ROW");
        var joinAudits = await ScalarAsync(c, "SELECT COUNT(*) FROM audit_logs WHERE action='PERIOD_MEMBER_JOINED' AND JSON_EXTRACT(details,'$.PeriodId')=@id", ("@id", lifecycleId));
        var leaveAudits = await ScalarAsync(c, "SELECT COUNT(*) FROM audit_logs WHERE action='PERIOD_MEMBER_LEFT' AND JSON_EXTRACT(details,'$.PeriodId')=@id", ("@id", lifecycleId));
        Require(joinAudits - beforeJoin == 2 && leaveAudits == 1, "AUDIT_IDEMPOTENT");
    }
    Require((await SendAsync(owner, HttpMethod.Post, $"/api/topic-periods/{lifecycleId}/leave")).Status == HttpStatusCode.Conflict, "OWNER_LEAVE");
    Pass("JOIN_LEAVE_REJOIN_IDEMPOTENCY_AND_AUDIT"); Pass("OWNER_CANNOT_LEAVE");

    var list = await SendAsync(student, HttpMethod.Get, $"/api/topic-periods/{lifecycleId}/members?page=1&pageSize=20");
    Require(list.Status == HttpStatusCode.OK && list.Json?["data"]?["items"]?.AsArray().Count >= 2, "MEMBER_LIST");
    var item = list.Json?["data"]?["items"]?[0];
    Require(item?["email"] is null && item?["phone"] is null && item?["username"] is null, "SAFE_MEMBER_DATA");
    Require((await SendAsync(otherFaculty, HttpMethod.Get, $"/api/topic-periods/{lifecycleId}/members")).Status == HttpStatusCode.Forbidden, "OUTSIDER_LIST");
    await SendAsync(legacyNoFaculty, HttpMethod.Post, $"/api/topic-periods/{lifecycleId}/join");
    await SendAsync(legacyNoFaculty, HttpMethod.Post, $"/api/topic-periods/{lifecycleId}/leave");
    var ownerLeft = await SendAsync(owner, HttpMethod.Get, $"/api/topic-periods/{lifecycleId}/members?status=LEFT");
    var adminLeft = await SendAsync(admin, HttpMethod.Get, $"/api/topic-periods/{lifecycleId}/members?status=LEFT");
    var ordinaryLeft = await SendAsync(student, HttpMethod.Get, $"/api/topic-periods/{lifecycleId}/members?status=LEFT");
    Require(ownerLeft.Status == HttpStatusCode.OK && adminLeft.Status == HttpStatusCode.OK && ordinaryLeft.Status == HttpStatusCode.Forbidden, "LEFT_FILTER_ACCESS");
    Pass("MEMBER_LIST_ACCESS_AND_SAFE_DATA"); Pass("LEFT_FILTER_OWNER_ADMIN_ONLY");

    var raceId = await CreateAsync("3B Race slot " + Guid.NewGuid(), true, 2);
    var raceResults = await Task.WhenAll(
        SendAsync(racer1, HttpMethod.Post, $"/api/topic-periods/{raceId}/join"),
        SendAsync(racer2, HttpMethod.Post, $"/api/topic-periods/{raceId}/join"));
    Require(raceResults.Count(r => r.Status == HttpStatusCode.OK) == 1 && raceResults.Count(r => r.Status == HttpStatusCode.Conflict) == 1, "LAST_SLOT_RACE");
    await using (var c = await VerifiedConnectionAsync())
        Require(await ScalarAsync(c, "SELECT COUNT(*) FROM period_members WHERE period_id=@id AND status='JOINED'", ("@id", raceId)) == 2, "RACE_CAPACITY");
    Pass("TWO_USERS_LAST_SLOT_ONE_WINS");

    var sameUserId = await CreateAsync("3B Same user race " + Guid.NewGuid(), true, 3);
    var sameResults = await Task.WhenAll(
        SendAsync(racer1, HttpMethod.Post, $"/api/topic-periods/{sameUserId}/join"),
        SendAsync(racer1, HttpMethod.Post, $"/api/topic-periods/{sameUserId}/join"));
    Require(sameResults.All(r => r.Status == HttpStatusCode.OK) && sameResults.Count(r => r.Json?["data"]?["changed"]?.GetValue<bool>() == true) == 1, "SAME_USER_RACE_RESULTS");
    await using (var c = await VerifiedConnectionAsync())
    {
        Require(await ScalarAsync(c, "SELECT COUNT(*) FROM period_members WHERE period_id=@id AND user_id=(SELECT id FROM users WHERE username='period_racer1')", ("@id", sameUserId)) == 1, "SAME_USER_ONE_ROW");
        Require(await ScalarAsync(c, "SELECT COUNT(*) FROM audit_logs WHERE action='PERIOD_MEMBER_JOINED' AND JSON_EXTRACT(details,'$.PeriodId')=@id", ("@id", sameUserId)) == 1, "SAME_USER_ONE_AUDIT");
    }
    Pass("SAME_USER_CONCURRENT_ONE_ROW_ONE_AUDIT");
}

static async Task<HttpClient> ClientAsync(Uri baseAddress, string username, string password)
{
    var client = new HttpClient { BaseAddress = baseAddress };
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LoginAsync(client, username, password));
    return client;
}

async Task ApiTests3CAsync()
{
    var baseAddress = new Uri("http://localhost:5150");
    using var owner = await ClientAsync(baseAddress, LecturerUsername, LecturerPassword);
    using var outsider = await ClientAsync(baseAddress, NoFacultyUsername, LecturerPassword);
    using var student = await ClientAsync(baseAddress, StudentUsername, StudentPassword);
    using var racer1 = await ClientAsync(baseAddress, "period_racer1", StudentPassword);
    using var racer2 = await ClientAsync(baseAddress, "period_racer2", StudentPassword);
    using var admin = await ClientAsync(baseAddress, configuration["Seed:AdminUsername"]!, configuration["Seed:AdminPassword"]!);
    await using (var verified = await VerifiedConnectionAsync()) { }
    var now = DateTime.UtcNow;

    async Task<JsonNode> CreateAsync(string name, int max = 4, DateTime? start = null, DateTime? end = null, bool allowProposal = true)
    {
        var response = await SendAsync(owner, HttpMethod.Post, "/api/topic-periods", new
        {
            name, isPublic = true, maxMember = max, allowProposal,
            startDate = start ?? now.AddMinutes(-5), endDate = end ?? now.AddDays(3)
        });
        Require(response.Status == HttpStatusCode.Created, "CREATE_3C");
        return response.Json?["data"] ?? throw new InvalidOperationException("Missing created period.");
    }

    static object UpdatePayload(JsonNode p, string name, int max, DateTime start, DateTime end) => new
    {
        name, description = "3C updated", maxMember = max, startDate = start, endDate = end,
        ownerId = 999999, status = "CLOSED", isPublic = false, facultyId = 999999
    };

    var future = await CreateAsync("3C Future " + Guid.NewGuid(), start: now.AddDays(1), end: now.AddDays(4));
    var futureId = future["id"]!.GetValue<int>();
    var originalOwner = future["ownerId"]!.GetValue<int>();
    var update = await SendAsync(owner, HttpMethod.Put, $"/api/topic-periods/{futureId}",
        UpdatePayload(future, "3C Future Updated", 6, now.AddDays(2), now.AddDays(5)));
    Require(update.Status == HttpStatusCode.OK && update.Json?["data"]?["changed"]?.GetValue<bool>() == true, "UPDATE_FUTURE");
    var updatedPeriod = update.Json?["data"]?["period"];
    Require(updatedPeriod?["ownerId"]?.GetValue<int>() == originalOwner && updatedPeriod?["status"]?.GetValue<string>() == "OPEN" && updatedPeriod?["isPublic"]?.GetValue<bool>() == true, "IMMUTABLE_FIELDS");
    var noOp = await SendAsync(owner, HttpMethod.Put, $"/api/topic-periods/{futureId}", new
    {
        name = "3C Future Updated", description = "3C updated", maxMember = 6,
        startDate = updatedPeriod!["startDate"]!.GetValue<DateTime>(),
        endDate = updatedPeriod["endDate"]!.GetValue<DateTime>()
    });
    Require(noOp.Json?["data"]?["changed"]?.GetValue<bool>() == false, "UPDATE_IDEMPOTENT");
    Pass("UPDATE_AND_IMMUTABLE_FIELDS");

    var started = await CreateAsync("3C Started " + Guid.NewGuid(), max: 3);
    var startedId = started["id"]!.GetValue<int>();
    var changeStart = await SendAsync(owner, HttpMethod.Put, $"/api/topic-periods/{startedId}",
        UpdatePayload(started, "Changed", 3, now.AddHours(-1), now.AddDays(4)));
    Require(changeStart.Status == HttpStatusCode.BadRequest && changeStart.Json?["errors"]?["startDate"] is not null, "START_LOCKED");
    await SendAsync(student, HttpMethod.Post, $"/api/topic-periods/{startedId}/join");
    var shrink = await SendAsync(owner, HttpMethod.Put, $"/api/topic-periods/{startedId}", new
    {
        name = started["name"]!.GetValue<string>(), description = started["description"]?.GetValue<string>(), maxMember = 1,
        startDate = started["startDate"]!.GetValue<DateTime>(), endDate = now.AddDays(4)
    });
    Require(shrink.Status == HttpStatusCode.BadRequest && shrink.Json?["errors"]?["maxMember"] is not null, "SHRINK_REJECTED");
    Pass("START_DATE_AND_CAPACITY_VALIDATION");

    Require((await SendAsync(outsider, HttpMethod.Post, $"/api/topic-periods/{futureId}/lock")).Status == HttpStatusCode.Forbidden, "OUTSIDER_MUTATE");
    Require((await SendAsync(admin, HttpMethod.Post, $"/api/topic-periods/{futureId}/lock")).Status == HttpStatusCode.Forbidden, "ADMIN_MUTATE");
    Pass("OWNER_ONLY_MUTATION");

    var state = await CreateAsync("3C State " + Guid.NewGuid(), start: now.AddDays(1));
    var stateId = state["id"]!.GetValue<int>();
    var lock1 = await SendAsync(owner, HttpMethod.Post, $"/api/topic-periods/{stateId}/lock");
    var lock2 = await SendAsync(owner, HttpMethod.Post, $"/api/topic-periods/{stateId}/lock");
    var open1 = await SendAsync(owner, HttpMethod.Post, $"/api/topic-periods/{stateId}/open");
    var open2 = await SendAsync(owner, HttpMethod.Post, $"/api/topic-periods/{stateId}/open");
    var proposal1 = await SendAsync(owner, HttpMethod.Patch, $"/api/topic-periods/{stateId}/allow-proposal", new { allowProposal = false });
    var proposal2 = await SendAsync(owner, HttpMethod.Patch, $"/api/topic-periods/{stateId}/allow-proposal", new { allowProposal = false });
    var close1 = await SendAsync(owner, HttpMethod.Post, $"/api/topic-periods/{stateId}/close");
    var close2 = await SendAsync(owner, HttpMethod.Post, $"/api/topic-periods/{stateId}/close");
    var reopen = await SendAsync(owner, HttpMethod.Post, $"/api/topic-periods/{stateId}/open");
    Require(lock1.Json?["data"]?["changed"]?.GetValue<bool>() == true && lock2.Json?["data"]?["changed"]?.GetValue<bool>() == false, "LOCK_IDEMPOTENT");
    Require(open1.Json?["data"]?["changed"]?.GetValue<bool>() == true && open2.Json?["data"]?["changed"]?.GetValue<bool>() == false, "OPEN_IDEMPOTENT");
    Require(proposal1.Json?["data"]?["changed"]?.GetValue<bool>() == true && proposal2.Json?["data"]?["changed"]?.GetValue<bool>() == false, "PROPOSAL_IDEMPOTENT");
    Require(close1.Json?["data"]?["changed"]?.GetValue<bool>() == true && close2.Json?["data"]?["changed"]?.GetValue<bool>() == false && reopen.Status == HttpStatusCode.Conflict, "CLOSE_FINAL");
    await using (var c = await VerifiedConnectionAsync())
    {
        Require(await ScalarAsync(c, "SELECT COUNT(*) FROM audit_logs WHERE entity_type='TopicPeriod' AND entity_id=@id AND action='TOPIC_PERIOD_LOCKED'", ("@id", stateId.ToString())) == 1, "LOCK_AUDIT");
        Require(await ScalarAsync(c, "SELECT COUNT(*) FROM audit_logs WHERE entity_type='TopicPeriod' AND entity_id=@id AND action='TOPIC_PERIOD_OPENED'", ("@id", stateId.ToString())) == 1, "OPEN_AUDIT");
        Require(await ScalarAsync(c, "SELECT COUNT(*) FROM audit_logs WHERE entity_type='TopicPeriod' AND entity_id=@id AND action='TOPIC_PERIOD_CLOSED'", ("@id", stateId.ToString())) == 1, "CLOSE_AUDIT");
        Require(await ScalarAsync(c, "SELECT COUNT(*) FROM audit_logs WHERE entity_type='TopicPeriod' AND entity_id=@id AND action='TOPIC_PERIOD_ALLOW_PROPOSAL_CHANGED'", ("@id", stateId.ToString())) == 1, "PROPOSAL_AUDIT");
    }
    Pass("STATE_PROPOSAL_IDEMPOTENCY_AND_AUDIT");

    var deleteOnly = await CreateAsync("3C Delete only " + Guid.NewGuid());
    var deleteOnlyId = deleteOnly["id"]!.GetValue<int>();
    Require((await SendAsync(owner, HttpMethod.Delete, $"/api/topic-periods/{deleteOnlyId}")).Status == HttpStatusCode.OK, "DELETE_OWNER_ONLY");
    await using (var c = await VerifiedConnectionAsync())
    {
        Require(await ScalarAsync(c, "SELECT COUNT(*) FROM topic_periods WHERE id=@id", ("@id", deleteOnlyId)) == 0, "DELETE_ROW");
        Require(await ScalarAsync(c, "SELECT COUNT(*) FROM audit_logs WHERE entity_type='TopicPeriod' AND entity_id=@id AND action='TOPIC_PERIOD_DELETED'", ("@id", deleteOnlyId.ToString())) == 1, "DELETE_AUDIT");
    }
    var deleteHistory = await CreateAsync("3C Delete history " + Guid.NewGuid());
    var deleteHistoryId = deleteHistory["id"]!.GetValue<int>();
    await SendAsync(student, HttpMethod.Post, $"/api/topic-periods/{deleteHistoryId}/join");
    await SendAsync(student, HttpMethod.Post, $"/api/topic-periods/{deleteHistoryId}/leave");
    Require((await SendAsync(owner, HttpMethod.Delete, $"/api/topic-periods/{deleteHistoryId}")).Status == HttpStatusCode.Conflict, "DELETE_LEFT_REJECTED");
    Pass("DELETE_RULES_AND_AUDIT_PRESERVED");

    async Task RunRaceAsync(string label, Func<int, Task<(HttpStatusCode Status, JsonNode? Json)>> mutation)
    {
        var p = await CreateAsync("3C Race " + label + " " + Guid.NewGuid(), max: 2);
        var id = p["id"]!.GetValue<int>();
        var results = await Task.WhenAll(
            SendAsync(racer1, HttpMethod.Post, $"/api/topic-periods/{id}/join"), mutation(id));
        await using var c = await VerifiedConnectionAsync();
        var joined = await ScalarAsync(c, "SELECT COUNT(*) FROM period_members WHERE period_id=@id AND status='JOINED'", ("@id", id));
        var max = await ScalarAsync(c, "SELECT max_member FROM topic_periods WHERE id=@id", ("@id", id));
        Require(joined <= max, "RACE_CAPACITY_" + label);
        var status = Convert.ToString(await new MySqlCommand($"SELECT status FROM topic_periods WHERE id={id}", c).ExecuteScalarAsync());
        if (label is "lock" or "close")
        {
            Require(status == (label == "lock" ? "LOCKED" : "CLOSED"), "RACE_STATUS_" + label);
            Require((await SendAsync(racer2, HttpMethod.Post, $"/api/topic-periods/{id}/join")).Status == HttpStatusCode.Conflict, "NO_JOIN_AFTER_COMMIT_" + label);
        }
        if (label == "shrink")
        {
            var mutationSucceeded = results[1].Status == HttpStatusCode.OK;
            Require(mutationSucceeded ? max == 1 && joined == 1 : max == 2 && joined == 2, "RACE_SHRINK_CONSISTENT");
        }
        Pass("RACE_JOIN_VS_" + label.ToUpperInvariant());
    }

    await RunRaceAsync("shrink", async id =>
    {
        var detail = (await SendAsync(owner, HttpMethod.Get, $"/api/topic-periods/{id}")).Json!["data"]!;
        return await SendAsync(owner, HttpMethod.Put, $"/api/topic-periods/{id}", new
        {
            name = detail["name"]!.GetValue<string>(), description = detail["description"]?.GetValue<string>(), maxMember = 1,
            startDate = detail["startDate"]!.GetValue<DateTime>(), endDate = detail["endDate"]!.GetValue<DateTime>()
        });
    });
    await RunRaceAsync("lock", id => SendAsync(owner, HttpMethod.Post, $"/api/topic-periods/{id}/lock"));
    await RunRaceAsync("close", id => SendAsync(owner, HttpMethod.Post, $"/api/topic-periods/{id}/close"));
}

async Task ApiTests3DAsync()
{
    await using (var verified = await VerifiedConnectionAsync()) { }
    using var client = new HttpClient { BaseAddress = new Uri("http://localhost:5150") };
    var login = await SendAsync(client, HttpMethod.Post, "/api/auth/login", new
    {
        username = LecturerUsername,
        password = LecturerPassword
    });
    Require(login.Status == HttpStatusCode.OK, "3D_LOGIN");
    var user = login.Json?["data"]?["user"];
    Require(user?["facultyId"] is not null && user?["facultyCode"] is not null && user?["facultyName"] is not null,
        "3D_PROFILE_FACULTY");
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
        "Bearer", login.Json?["data"]?["accessToken"]?.GetValue<string>());

    var list = await SendAsync(client, HttpMethod.Get, "/api/topic-periods?page=1&pageSize=10");
    Require(list.Status == HttpStatusCode.OK && list.Json?["data"]?["items"] is JsonArray, "3D_LIST");
    var now = DateTime.UtcNow;
    var create = await SendAsync(client, HttpMethod.Post, "/api/topic-periods", new
    {
        name = "3D UI integration " + Guid.NewGuid(),
        description = "Kiểm thử hợp đồng frontend",
        isPublic = true,
        maxMember = 3,
        allowProposal = true,
        startDate = now.AddHours(1),
        endDate = now.AddDays(2)
    });
    Require(create.Status == HttpStatusCode.Created, "3D_CREATE");
    var id = create.Json?["data"]?["id"]?.GetValue<int>() ?? 0;
    var detail = await SendAsync(client, HttpMethod.Get, $"/api/topic-periods/{id}");
    Require(detail.Status == HttpStatusCode.OK && detail.Json?["data"]?["status"]?.GetValue<string>() == "OPEN"
        && detail.Json?["data"]?["isRegistrationOpen"]?.GetValue<bool>() == false
        && detail.Json?["data"]?["isOwner"]?.GetValue<bool>() == true, "3D_DETAIL");
    Console.WriteLine("API_3D_USERINFO_FACULTY=PASS");
    Console.WriteLine("API_3D_LIST_CREATE_DETAIL=PASS");
}

async Task EnsureUserAsync(MySqlConnection c, string username, string password, string fullName, string role, long? facultyId, bool active, string code)
{
    var id = await ScalarAsync(c, "SELECT id FROM users WHERE username=@username", ("@username", username));
    var hash = BCrypt.Net.BCrypt.HashPassword(password, 4);
    if (id == 0)
    {
        await ExecuteAsync(c, "INSERT INTO users(username,password_hash,full_name,faculty_id,role,is_active,must_change_password,password_changed_at,created_at,updated_at) VALUES(@username,@hash,@name,@faculty,@role,@active,0,UTC_TIMESTAMP(6),UTC_TIMESTAMP(6),UTC_TIMESTAMP(6))", ("@username", username), ("@hash", hash), ("@name", fullName), ("@faculty", facultyId ?? (object)DBNull.Value), ("@role", role), ("@active", active));
        id = await ScalarAsync(c, "SELECT LAST_INSERT_ID()");
        await ExecuteAsync(c, role == "STUDENT" ? "INSERT INTO students(user_id,student_code) VALUES(@id,@code)" : "INSERT INTO lecturers(user_id,lecturer_code) VALUES(@id,@code)", ("@id", id), ("@code", code));
    }
}

static async Task<string> LoginAsync(HttpClient client, string username, string password)
{
    var response = await SendAsync(client, HttpMethod.Post, "/api/auth/login", new { username, password });
    Require(response.Status == HttpStatusCode.OK, $"LOGIN_{username}");
    return response.Json?["data"]?["accessToken"]?.GetValue<string>() ?? throw new InvalidOperationException("Missing access token.");
}

static async Task<(HttpStatusCode Status, JsonNode? Json)> SendAsync(HttpClient client, HttpMethod method, string path, object? body = null)
{
    using var request = new HttpRequestMessage(method, path);
    if (body is not null) request.Content = JsonContent.Create(body);
    using var response = await client.SendAsync(request);
    var text = await response.Content.ReadAsStringAsync();
    return (response.StatusCode, string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text));
}

static async Task ExecuteAsync(MySqlConnection c, string sql, params (string, object)[] parameters)
{
    await using var cmd = new MySqlCommand(sql, c);
    foreach (var (name, value) in parameters) cmd.Parameters.AddWithValue(name, value);
    await cmd.ExecuteNonQueryAsync();
}

static async Task<long> ScalarAsync(MySqlConnection c, string sql, params (string, object)[] parameters)
{
    await using var cmd = new MySqlCommand(sql, c);
    foreach (var (name, value) in parameters) cmd.Parameters.AddWithValue(name, value);
    return Convert.ToInt64(await cmd.ExecuteScalarAsync());
}

static void Require(bool value, string scenario)
{
    if (!value) throw new InvalidOperationException($"Scenario failed: {scenario}");
}
static void Pass(string scenario) => Console.WriteLine($"API_{scenario}=PASS");

static async Task<bool> ExpectMySqlAsync(int number, Func<Task> action)
{
    try { await action(); return false; }
    catch (MySqlException ex) when (ex.Number == number) { return true; }
}
