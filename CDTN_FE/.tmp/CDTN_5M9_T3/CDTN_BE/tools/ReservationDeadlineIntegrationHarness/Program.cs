using System.Reflection;
using System.Text.Json;
using CDTN.DAL;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MySqlConnector;

const string key = "FacultyIntegrationTest";
const string expected = "cdtn_faculty_test_20261101155931";
var config = new ConfigurationBuilder().AddUserSecrets(Assembly.GetExecutingAssembly(), false).Build();
var raw = config.GetConnectionString(key) ?? throw new InvalidOperationException("Missing FacultyIntegrationTest.");
var cs = new MySqlConnectionStringBuilder(raw);
if (!string.Equals(cs.Database, expected, StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("Configured database is not the approved test database.");
await using (var connection = new MySqlConnection(cs.ConnectionString))
{
    await connection.OpenAsync();
    await using var command = connection.CreateCommand();
    command.CommandText = "SELECT DATABASE()";
    var selected = Convert.ToString(await command.ExecuteScalarAsync());
    if (!string.Equals(selected, expected, StringComparison.OrdinalIgnoreCase)
        || string.Equals(selected, "cdtn", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("SELECT DATABASE() safety check failed.");
    Console.WriteLine($"DATABASE_VERIFIED={selected}");
}
var options = new DbContextOptionsBuilder<AppDbContext>()
    .UseMySql(cs.ConnectionString, DbSetup.ServerVersion).UseSnakeCaseNamingConvention().Options;
await using var db = new AppDbContext(options);
var before = await db.TopicRequests.AsNoTracking().Where(r => r.Id == 5)
    .Select(r => new { r.Id, r.Status, r.TopicId, r.StudentGroupId, r.UpdatedAt }).SingleOrDefaultAsync();
Console.WriteLine("PROPOSAL_5_BEFORE=" + JsonSerializer.Serialize(before));
var pendingBefore = (await db.Database.GetPendingMigrationsAsync()).ToArray();
Console.WriteLine("PENDING_BEFORE=" + string.Join(',', pendingBefore));
await db.Database.MigrateAsync();
var pendingAfter = (await db.Database.GetPendingMigrationsAsync()).ToArray();
if (pendingAfter.Length != 0) throw new InvalidOperationException("Migrations remain pending.");
var legacyNull = await db.TopicAssignments.AsNoTracking().CountAsync(a => a.ReservationExpiresAt == null);
var after = await db.TopicRequests.AsNoTracking().Where(r => r.Id == 5)
    .Select(r => new { r.Id, r.Status, r.TopicId, r.StudentGroupId, r.UpdatedAt }).SingleOrDefaultAsync();
Console.WriteLine($"LEGACY_ASSIGNMENTS_WITH_NULL_DEADLINE={legacyNull}");
Console.WriteLine("PROPOSAL_5_AFTER=" + JsonSerializer.Serialize(after));
Console.WriteLine("MIGRATION_VERIFIED=20261112150304_AddReservationDeadlines");
