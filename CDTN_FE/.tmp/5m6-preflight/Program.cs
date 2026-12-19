using System.Text.Json;
using MySqlConnector;

var mode = args.FirstOrDefault() ?? "preflight";
var secretPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "UserSecrets", "8b756c61-4684-475d-9cf8-bb38ff5c1d74", "secrets.json");
using var json = JsonDocument.Parse(await File.ReadAllTextAsync(secretPath));
var raw = json.RootElement.GetProperty("ConnectionStrings:FacultyIntegrationTest").GetString()!;
var cs = new MySqlConnectionStringBuilder(raw);
cs.SslMode = MySqlSslMode.None;
var allowed = new[] { "cdtn_faculty_test_20261101155931", "cdtn_5m6_fresh_test", "cdtn_5m6_upgrade_test" };
Console.WriteLine($"TARGET_SERVER={cs.Server};PORT={cs.Port};USER={cs.UserID};SSL_MODE={cs.SslMode}");
if (mode == "preflight")
{
    await Preflight(cs, allowed);
    return;
}
await using var db = new MySqlConnection(cs.ConnectionString);
await db.OpenAsync();
await using (var verify = db.CreateCommand())
{
    verify.CommandText = "SELECT DATABASE()";
    Console.WriteLine($"SELECT_DATABASE={Convert.ToString(await verify.ExecuteScalarAsync())}");
}
await using (var cmd = db.CreateCommand())
{
    cmd.CommandText = "SHOW GRANTS";
    await using var reader = await cmd.ExecuteReaderAsync();
    while (await reader.ReadAsync()) Console.WriteLine($"GRANT={reader.GetString(0)}");
}
await using (var cmd = db.CreateCommand())
{
    cmd.CommandText = "SELECT SCHEMA_NAME FROM INFORMATION_SCHEMA.SCHEMATA WHERE SCHEMA_NAME IN ('cdtn_faculty_test_20261101155931','cdtn_5m6_fresh_test','cdtn_5m6_upgrade_test') ORDER BY SCHEMA_NAME";
    await using var reader = await cmd.ExecuteReaderAsync();
    while (await reader.ReadAsync()) Console.WriteLine($"EXISTING_DB={reader.GetString(0)}");
}

if (mode == "create-and-fresh")
{
    var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    await using (var check = db.CreateCommand())
    {
        check.CommandText = "SELECT SCHEMA_NAME FROM INFORMATION_SCHEMA.SCHEMATA WHERE SCHEMA_NAME IN ('cdtn_5m6_fresh_test','cdtn_5m6_upgrade_test')";
        await using var reader = await check.ExecuteReaderAsync();
        while (await reader.ReadAsync()) existing.Add(reader.GetString(0));
    }
    if (existing.Count > 0) throw new InvalidOperationException($"TARGET_ALREADY_EXISTS={string.Join(',', existing)}");
    await ExecuteAsync(db, "CREATE DATABASE `cdtn_5m6_fresh_test` CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci");
    await ExecuteAsync(db, "CREATE DATABASE `cdtn_5m6_upgrade_test` CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci");
    Console.WriteLine("DATABASES_CREATED=cdtn_5m6_fresh_test,cdtn_5m6_upgrade_test");
    var migrationPath = Path.GetFullPath(Path.Combine("..", "CDTN_DB", "fresh-install", "migrate-latest.sql"));
    await using var fresh = new MySqlConnection(new MySqlConnectionStringBuilder(cs.ConnectionString) { Database = "cdtn_5m6_fresh_test" }.ConnectionString);
    await fresh.OpenAsync();
    await using (var verify = fresh.CreateCommand()) { verify.CommandText = "SELECT DATABASE()"; Console.WriteLine($"FRESH_SELECT_DATABASE={Convert.ToString(await verify.ExecuteScalarAsync())}"); }
    await ExecuteScriptAsync(fresh, await File.ReadAllTextAsync(migrationPath));
    await using (var verify = fresh.CreateCommand()) { verify.CommandText = "SELECT COUNT(*) FROM `__EFMigrationsHistory`"; Console.WriteLine($"FRESH_MIGRATION_COUNT={Convert.ToInt32(await verify.ExecuteScalarAsync())}"); }
}

if (mode == "baseline-upgrade")
{
    var baselinePath = args.Length > 1 ? Path.GetFullPath(args[1]) : throw new InvalidOperationException("baseline path required");
    await using var upgrade = new MySqlConnection(new MySqlConnectionStringBuilder(cs.ConnectionString) { Database = "cdtn_5m6_upgrade_test" }.ConnectionString);
    await upgrade.OpenAsync();
    await using (var verify = upgrade.CreateCommand()) { verify.CommandText = "SELECT DATABASE()"; Console.WriteLine($"UPGRADE_SELECT_DATABASE={Convert.ToString(await verify.ExecuteScalarAsync())}"); }
    await ExecuteScriptAsync(upgrade, await File.ReadAllTextAsync(baselinePath));
    await using (var verify = upgrade.CreateCommand()) { verify.CommandText = "SELECT COUNT(*) FROM `__EFMigrationsHistory`"; Console.WriteLine($"UPGRADE_BASELINE_MIGRATION_COUNT={Convert.ToInt32(await verify.ExecuteScalarAsync())}"); }
}

if (mode == "seed-upgrade-fixture")
{
    await using var upgrade = new MySqlConnection(new MySqlConnectionStringBuilder(cs.ConnectionString) { Database = "cdtn_5m6_upgrade_test" }.ConnectionString);
    await upgrade.OpenAsync();
    await using (var verify = upgrade.CreateCommand()) { verify.CommandText = "SELECT DATABASE()"; Console.WriteLine($"FIXTURE_SELECT_DATABASE={Convert.ToString(await verify.ExecuteScalarAsync())}"); }
    await using (var exists = upgrade.CreateCommand())
    {
        exists.CommandText = "SELECT COUNT(*) FROM users WHERE username LIKE '5m6_upgrade_%'";
        if (Convert.ToInt32(await exists.ExecuteScalarAsync()) > 0) throw new InvalidOperationException("FIXTURE_ALREADY_EXISTS");
    }
    var fixture = """
START TRANSACTION;
INSERT INTO faculties (id, code, name, created_at, updated_at) VALUES (5101, '5M6-FAC-A', '5M6 Faculty A', UTC_TIMESTAMP(6), UTC_TIMESTAMP(6));
INSERT INTO users (id, username, password_hash, full_name, email, phone, role, is_active, must_change_password, created_at, updated_at) VALUES
 (5101, '5m6_upgrade_lecturer_1', 'fixture-hash', '5M6 Lecturer One', '5m6_l1@example.test', NULL, 'LECTURER', 1, 0, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
 (5102, '5m6_upgrade_lecturer_2', 'fixture-hash', '5M6 Lecturer Two', '5m6_l2@example.test', NULL, 'LECTURER', 1, 0, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
 (5201, '5m6_upgrade_student_1', 'fixture-hash', '5M6 Student One', '5m6_s1@example.test', NULL, 'STUDENT', 1, 0, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
 (5202, '5m6_upgrade_student_2', 'fixture-hash', '5M6 Student Two', '5m6_s2@example.test', NULL, 'STUDENT', 1, 0, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6));
INSERT INTO users (id, username, password_hash, full_name, email, phone, role, is_active, must_change_password, faculty_id, created_at, updated_at) VALUES (5103, '5m6_upgrade_admin', 'fixture-hash', '5M6 Admin', '5m6_admin@example.test', NULL, 'ADMIN', 1, 0, 5101, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6));
UPDATE users SET faculty_id = 5101 WHERE id IN (5101,5102,5201,5202);
INSERT INTO lecturers (user_id, lecturer_code) VALUES (5101, '5M6-L001'), (5102, '5M6-L002');
INSERT INTO students (user_id, student_code) VALUES (5201, '5M6-S001'), (5202, '5M6-S002');
INSERT INTO topic_classes (id, code, name, semester, academic_year, description, main_lecturer_id, status, registration_start, registration_end, min_group_size, max_group_size, allow_proposal, approval_policy, faculty_id, created_by_id, created_at, updated_at) VALUES (5301, '5M6-CLASS-A', '5M6 Upgrade Class', '1', '2026-2027', 'Fixture for upgrade verification', 5101, 'OPEN', UTC_TIMESTAMP(6), DATE_ADD(UTC_TIMESTAMP(6), INTERVAL 30 DAY), 1, 4, 1, 'MAIN_LECTURER_ONLY', 5101, 5101, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6));
INSERT INTO class_students (class_id, student_id, added_by_id, added_at) VALUES (5301, 5201, 5101, UTC_TIMESTAMP(6)), (5301, 5202, 5101, UTC_TIMESTAMP(6));
INSERT INTO lecturer_groups (id, class_id, name, description, is_active, created_by_id, created_at, updated_at) VALUES (5401, 5301, '5M6 Lecturer Group', 'Fixture group', 1, 5101, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6));
INSERT INTO lecturer_group_members (group_id, lecturer_id, role, assigned_by_id, assigned_at) VALUES (5401, 5101, 'LEADER', 5101, UTC_TIMESTAMP(6)), (5401, 5102, 'SUPPORT', 5101, UTC_TIMESTAMP(6));
INSERT INTO topics (id, class_id, lecturer_group_id, title, description, requirements, expected_output, technologies, field, difficulty, source, status, created_by_id, code, max_member, objective, registration_start, registration_end, registration_status, supervisor_lecturer_id, created_at, updated_at) VALUES (5501, 5301, 5401, '5M6 Upgrade Topic', 'Fixture topic', NULL, NULL, 'SQL', 'Testing', 'MEDIUM', 'LECTURER', 'PUBLISHED', 5101, '5M6-T001', 4, 'Verify upgrade preservation', UTC_TIMESTAMP(6), DATE_ADD(UTC_TIMESTAMP(6), INTERVAL 30 DAY), 'OPEN', 5101, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6));
INSERT INTO student_groups (id, class_id, name, leader_student_id, status, created_at, updated_at) VALUES (5601, 5301, '5M6 Upgrade Group', 5201, 'ACTIVE', UTC_TIMESTAMP(6), UTC_TIMESTAMP(6));
INSERT INTO student_group_members (id, group_id, class_id, student_id, joined_at) VALUES (5601, 5601, 5301, 5201, UTC_TIMESTAMP(6)), (5602, 5601, 5301, 5202, UTC_TIMESTAMP(6));
INSERT INTO topic_requests (id, class_id, student_group_id, lecturer_group_id, type, topic_id, student_note, submitted_by_id, status, reviewed_by_id, closed_at, created_at, updated_at) VALUES (5701, 5301, 5601, 5401, 'REGISTER', 5501, '5M6 fixture request', 5201, 'APPROVED', 5101, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6), UTC_TIMESTAMP(6));
INSERT INTO topic_assignments (id, class_id, topic_id, student_group_id, request_id, assigned_by_id, assigned_at, progress_status, created_at, updated_at) VALUES (5801, 5301, 5501, 5601, 5701, 5101, UTC_TIMESTAMP(6), 'NOT_STARTED', UTC_TIMESTAMP(6), UTC_TIMESTAMP(6));
COMMIT;
""";
    await ExecuteScriptAsync(upgrade, fixture);
    Console.WriteLine("FIXTURE_SEEDED=5m6_upgrade_*");
}

if (mode == "upgrade-latest")
{
    var upgradePath = args.Length > 1 ? Path.GetFullPath(args[1]) : throw new InvalidOperationException("upgrade path required");
    await using var upgrade = new MySqlConnection(new MySqlConnectionStringBuilder(cs.ConnectionString) { Database = "cdtn_5m6_upgrade_test" }.ConnectionString);
    await upgrade.OpenAsync();
    await using (var verify = upgrade.CreateCommand()) { verify.CommandText = "SELECT DATABASE()"; Console.WriteLine($"UPGRADE_SELECT_DATABASE={Convert.ToString(await verify.ExecuteScalarAsync())}"); }
    await ExecuteScriptAsync(upgrade, await File.ReadAllTextAsync(upgradePath));
    await using (var verify = upgrade.CreateCommand()) { verify.CommandText = "SELECT COUNT(*) FROM `__EFMigrationsHistory`"; Console.WriteLine($"UPGRADE_MIGRATION_COUNT={Convert.ToInt32(await verify.ExecuteScalarAsync())}"); }
    await using (var verify = upgrade.CreateCommand()) { verify.CommandText = "SELECT reservation_duration_hours, reservation_expires_at, reservation_reminded_for_expires_at, proposed_objective FROM topic_classes tc LEFT JOIN topic_assignments ta ON ta.id=5801 LEFT JOIN topic_requests tr ON tr.id=5701 WHERE tc.id=5301"; await using var reader = await verify.ExecuteReaderAsync(); if(await reader.ReadAsync()) Console.WriteLine($"NEW_COLUMNS_NULL={reader.IsDBNull(0)},{reader.IsDBNull(1)},{reader.IsDBNull(2)},{reader.IsDBNull(3)}"); }
}

if (mode == "verify-final")
{
    foreach (var database in new[] { "cdtn_5m6_fresh_test", "cdtn_5m6_upgrade_test" })
    {
        await using var target = new MySqlConnection(new MySqlConnectionStringBuilder(cs.ConnectionString) { Database = database }.ConnectionString);
        await target.OpenAsync();
        await using (var verify = target.CreateCommand()) { verify.CommandText = "SELECT DATABASE(), DEFAULT_CHARACTER_SET_NAME, DEFAULT_COLLATION_NAME FROM information_schema.SCHEMATA WHERE SCHEMA_NAME=DATABASE()"; await using var reader = await verify.ExecuteReaderAsync(); if (await reader.ReadAsync()) Console.WriteLine($"DB={reader.GetString(0)};CHARSET={reader.GetString(1)};COLLATION={reader.GetString(2)}"); }
        await using (var verify = target.CreateCommand()) { verify.CommandText = "SELECT migration_id FROM __EFMigrationsHistory ORDER BY migration_id"; await using var reader = await verify.ExecuteReaderAsync(); var ids = new List<string>(); while (await reader.ReadAsync()) ids.Add(reader.GetString(0)); Console.WriteLine($"MIGRATIONS={database}:{string.Join('|', ids)}"); }
        if (database == "cdtn_5m6_upgrade_test")
        {
            {
                await using var verify = target.CreateCommand(); verify.CommandText = "SELECT u.id,u.username,tc.id,tc.code,t.id,t.code,sg.id,sg.name,tr.id,tr.status,ta.id,ta.progress_status,ta.active_topic_key,ta.active_group_key FROM users u JOIN topic_classes tc ON tc.id=5301 JOIN topics t ON t.id=5501 JOIN student_groups sg ON sg.id=5601 JOIN topic_requests tr ON tr.id=5701 JOIN topic_assignments ta ON ta.id=5801 WHERE u.id=5101"; await using var reader = await verify.ExecuteReaderAsync(); if (await reader.ReadAsync()) Console.WriteLine($"FIXTURE_ROW={reader.GetInt32(0)}|{reader.GetString(1)}|{reader.GetInt32(2)}|{reader.GetString(3)}|{reader.GetInt32(4)}|{reader.GetString(5)}|{reader.GetInt32(6)}|{reader.GetString(7)}|{reader.GetInt32(8)}|{reader.GetString(9)}|{reader.GetInt32(10)}|{reader.GetString(11)}|{reader.GetInt32(12)}|{reader.GetInt32(13)}");
            }
            await using var counts = target.CreateCommand(); counts.CommandText = "SELECT (SELECT COUNT(*) FROM users WHERE username LIKE '5m6_upgrade_%'),(SELECT COUNT(*) FROM class_students WHERE class_id=5301),(SELECT COUNT(*) FROM student_group_members WHERE group_id=5601),(SELECT COUNT(*) FROM topic_assignments WHERE topic_id=5501)"; await using var cr = await counts.ExecuteReaderAsync(); if(await cr.ReadAsync()) Console.WriteLine($"FIXTURE_COUNTS={cr.GetInt32(0)},{cr.GetInt32(1)},{cr.GetInt32(2)},{cr.GetInt32(3)}");
        }
    }
}

if (mode == "protected-proposal")
{
    await using var protectedDb = new MySqlConnection(new MySqlConnectionStringBuilder(cs.ConnectionString) { Database = "cdtn_faculty_test_20261101155931" }.ConnectionString);
    await protectedDb.OpenAsync();
    await using var cmd = protectedDb.CreateCommand(); cmd.CommandText = "SELECT DATABASE(), id, class_id, student_group_id, lecturer_group_id, type, topic_id, status, submitted_by_id, reviewed_by_id, created_at, updated_at FROM topic_requests WHERE id=5";
    await using var reader = await cmd.ExecuteReaderAsync();
    if (await reader.ReadAsync()) Console.WriteLine($"PROPOSAL5={reader.GetString(0)}|id={reader.GetInt32(1)}|class={reader.GetInt32(2)}|group={(reader.IsDBNull(3) ? "NULL" : reader.GetInt32(3).ToString())}|lecturerGroup={reader.GetInt32(4)}|type={reader.GetString(5)}|topic={(reader.IsDBNull(6) ? "NULL" : reader.GetInt32(6).ToString())}|status={reader.GetString(7)}|submittedBy={reader.GetInt32(8)}|reviewedBy={(reader.IsDBNull(9) ? "NULL" : reader.GetInt32(9).ToString())}|created={reader.GetDateTime(10):O}|updated={reader.GetDateTime(11):O}");
    else Console.WriteLine("PROPOSAL5=NOT_FOUND");
}

static async Task Preflight(MySqlConnectionStringBuilder cs, string[] allowed)
{
    await using var db = new MySqlConnection(cs.ConnectionString); await db.OpenAsync();
    await using var verify = db.CreateCommand(); verify.CommandText = "SELECT DATABASE()"; Console.WriteLine($"SELECT_DATABASE={Convert.ToString(await verify.ExecuteScalarAsync())}");
    await using var grants = db.CreateCommand(); grants.CommandText = "SHOW GRANTS"; await using var reader = await grants.ExecuteReaderAsync(); while (await reader.ReadAsync()) Console.WriteLine($"GRANT={reader.GetString(0)}");
}

static async Task ExecuteAsync(MySqlConnection connection, string sql)
{
    await using var cmd = connection.CreateCommand(); cmd.CommandText = sql; await cmd.ExecuteNonQueryAsync();
}

static async Task ExecuteScriptAsync(MySqlConnection connection, string sql)
{
    foreach (var statement in sql.Split(';'))
    {
        var text = statement.Trim();
        if (text.Length == 0 || text.All(char.IsWhiteSpace)) continue;
        await ExecuteAsync(connection, text);
    }
}
