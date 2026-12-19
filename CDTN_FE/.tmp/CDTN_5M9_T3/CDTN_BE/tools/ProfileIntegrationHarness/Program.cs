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
const string password = "Profile5M4!2026";
var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
var raw = new ConfigurationBuilder().AddUserSecrets(Assembly.GetExecutingAssembly(), false).Build().GetConnectionString(connectionName) ?? throw new InvalidOperationException("Missing test connection.");
var connection = new MySqlConnectionStringBuilder(raw);
await using (var sql = new MySqlConnection(connection.ConnectionString))
{
    await sql.OpenAsync(); await using var command = sql.CreateCommand(); command.CommandText = "SELECT DATABASE()";
    var actual = Convert.ToString(await command.ExecuteScalarAsync());
    if (actual != expectedDatabase) throw new InvalidOperationException($"Wrong database: {actual}");
    Console.WriteLine($"DATABASE_VERIFIED={actual}");
}
var options = new DbContextOptionsBuilder<AppDbContext>().UseMySql(connection.ConnectionString, DbSetup.ServerVersion).UseSnakeCaseNamingConvention().Options;
var proposalBefore = await Proposal5(options); Console.WriteLine($"PROPOSAL_5_BEFORE={proposalBefore}");
if (args.Contains("--verify-only")) return;
var fixture = await Seed(options); var port = FreePort(); using var api = StartApi(Path.Combine(root, "CDTN.API", "CDTN.API.csproj"), port);
try
{
    using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") }; await WaitForApi(http, api);
    var token = await Login(http, fixture.Username, password);
    var valid = await Send(http, HttpMethod.Put, "/api/auth/me", token, new { fullName = "  Hồ sơ API 5M4  ", phone = "+84912345678" }, 200);
    var saved = valid.RootElement.GetProperty("data");
    Assert(saved.GetProperty("fullName").GetString() == "Hồ sơ API 5M4", "Name was not trimmed.");
    Assert(saved.GetProperty("phone").GetString() == "+84912345678", "Phone was not saved.");
    Console.WriteLine("VALID_UPDATE=200/PASS");
    await Send(http, HttpMethod.Put, "/api/auth/me", token, new { fullName = "   ", phone = "0912345678" }, 400);
    await Send(http, HttpMethod.Put, "/api/auth/me", token, new { fullName = new string('A', 151), phone = "0912345678" }, 400);
    await Send(http, HttpMethod.Put, "/api/auth/me", token, new { fullName = "Tên hợp lệ", phone = "09-123" }, 400);
    Console.WriteLine("VALIDATION_BLANK_LONG_PHONE=400/PASS");
    await Send(http, HttpMethod.Put, "/api/auth/me", token, new { fullName = "Hồ sơ bảo vệ 5M4", phone = (string?)null, userId = fixture.OtherUserId, username = "hacked", email = "hacked@example.test", role = "ADMIN", facultyId = 999999, isActive = false }, 200);
    await using (var db = new AppDbContext(options))
    {
        var own = await db.Users.AsNoTracking().SingleAsync(x => x.Id == fixture.UserId); var other = await db.Users.AsNoTracking().SingleAsync(x => x.Id == fixture.OtherUserId);
        Assert(own.Username == fixture.Username && own.Email == fixture.Email && own.Role == UserRole.Student && own.FacultyId == fixture.FacultyId && own.IsActive, "Protected own fields changed.");
        Assert(other.FullName == fixture.OtherName, "Another account was changed.");
    }
    Console.WriteLine("SELF_ONLY_AND_ADMIN_FIELDS_PROTECTED=PASS");
    await using (var db = new AppDbContext(options)) { var own = await db.Users.SingleAsync(x => x.Id == fixture.UserId); own.IsActive = false; await db.SaveChangesAsync(); }
    using var locked = await SendAny(http, HttpMethod.Put, "/api/auth/me", token, new { fullName = "Không được lưu", phone = "0912345678" });
    Assert(locked.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, "Locked account was not denied.");
    await using (var db = new AppDbContext(options)) { var own = await db.Users.SingleAsync(x => x.Id == fixture.UserId); Assert(own.FullName == "Hồ sơ bảo vệ 5M4", "Locked update mutated data."); own.IsActive = true; await db.SaveChangesAsync(); }
    Console.WriteLine($"LOCKED_ACCOUNT={(int)locked.StatusCode}/PASS");
}
finally { if (!api.HasExited) api.Kill(true); await api.WaitForExitAsync(); }
var proposalAfter = await Proposal5(options); Console.WriteLine($"PROPOSAL_5_AFTER={proposalAfter}"); Assert(proposalBefore == proposalAfter, "Proposal 5 changed.");
Console.WriteLine($"FIXTURE={JsonSerializer.Serialize(fixture)}"); Console.WriteLine("PROFILE_5M4=PASS");

static async Task<Fixture> Seed(DbContextOptions<AppDbContext> options)
{
    await using var db = new AppDbContext(options); var prefix = "it5m4" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");
    var facultyId = await db.Faculties.OrderBy(x => x.Id).Select(x => x.Id).FirstAsync(); var hasher = new BCryptPasswordHasher(4); var now = DateTime.UtcNow;
    User New(string suffix, string name) => new() { Username = prefix + suffix, PasswordHash = hasher.Hash(password), FullName = name, Role = UserRole.Student, FacultyId = facultyId, IsActive = true, MustChangePassword = false, PasswordChangedAt = now };
    var user = New("student", prefix + " student"); user.Email = prefix + "@example.test"; user.Phone = "0900000000"; var other = New("other", prefix + " other");
    db.Users.AddRange(user, other); await db.SaveChangesAsync(); db.Students.AddRange(new Student { UserId = user.Id, StudentCode = prefix.ToUpperInvariant() + "S1" }, new Student { UserId = other.Id, StudentCode = prefix.ToUpperInvariant() + "S2" }); await db.SaveChangesAsync();
    return new(prefix, user.Id, user.Username, user.Email!, facultyId, other.Id, other.FullName);
}
static async Task<string> Login(HttpClient http, string username, string password) { var json = await Send(http, HttpMethod.Post, "/api/auth/login", null, new { username, password }, 200); return json.RootElement.GetProperty("data").GetProperty("accessToken").GetString()!; }
static async Task<JsonDocument> Send(HttpClient http, HttpMethod method, string path, string? token, object body, int expected) { using var response = await SendAny(http, method, path, token, body); var text = await response.Content.ReadAsStringAsync(); if ((int)response.StatusCode != expected) throw new InvalidOperationException($"{method} {path}: {(int)response.StatusCode} {text}"); return JsonDocument.Parse(text); }
static async Task<HttpResponseMessage> SendAny(HttpClient http, HttpMethod method, string path, string? token, object body) { var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) }; if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token); return await http.SendAsync(request); }
static Process StartApi(string project, int port) { var start = new ProcessStartInfo("dotnet") { WorkingDirectory = Path.GetDirectoryName(project)!, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true }; foreach (var argument in new[] { "run", "--no-build", "-c", "Release", "--project", project, "--no-launch-profile" }) start.ArgumentList.Add(argument); start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development"; start.Environment["ASPNETCORE_URLS"] = $"http://127.0.0.1:{port}"; start.Environment["CDTN_CONNECTION_STRING_NAME"] = connectionName; var process = Process.Start(start)!; process.BeginOutputReadLine(); process.BeginErrorReadLine(); return process; }
static async Task WaitForApi(HttpClient http, Process process) { for (var i = 0; i < 120; i++) { if (process.HasExited) throw new InvalidOperationException("API exited during startup."); try { using var response = await http.GetAsync("/api/topic-periods"); if ((int)response.StatusCode == 410) return; } catch { } await Task.Delay(250); } throw new TimeoutException("API did not start."); }
static int FreePort() { var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start(); var port = ((IPEndPoint)listener.LocalEndpoint).Port; listener.Stop(); return port; }
static async Task<string> Proposal5(DbContextOptions<AppDbContext> options) { await using var db = new AppDbContext(options); return JsonSerializer.Serialize(await db.TopicRequests.AsNoTracking().Where(x => x.Id == 5).Select(x => new { x.Id, x.Status, x.TopicId, x.StudentGroupId, x.UpdatedAt }).SingleOrDefaultAsync()); }
static void Assert(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
file sealed record Fixture(string Prefix, int UserId, string Username, string Email, int FacultyId, int OtherUserId, string OtherName);
