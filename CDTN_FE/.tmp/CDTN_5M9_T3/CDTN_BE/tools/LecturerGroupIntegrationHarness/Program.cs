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

const string key = "FacultyIntegrationTest";
const string password = "Group3A!Test2026";
var repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
var apiProject = Path.Combine(repo, "CDTN.API", "CDTN.API.csproj");
var config = new ConfigurationBuilder().AddUserSecrets(Assembly.GetExecutingAssembly(), false).Build();
var raw = config.GetConnectionString(key) ?? throw new InvalidOperationException($"Missing ConnectionStrings:{key}.");
var cs = new MySqlConnectionStringBuilder(raw);
if (string.IsNullOrWhiteSpace(cs.Database) || cs.Database.Equals("cdtn", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Unsafe database.");
await using var connection = new MySqlConnection(cs.ConnectionString); await connection.OpenAsync();
var selected = Convert.ToString(await Scalar(connection, "SELECT DATABASE()"));
if (!string.Equals(selected, cs.Database, StringComparison.OrdinalIgnoreCase) || selected!.Equals("cdtn", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("SELECT DATABASE() failed safety check.");
Console.WriteLine($"DATABASE_VERIFIED={selected}");
var invalid = Convert.ToInt32(await Scalar(connection, "SELECT COUNT(*) FROM (SELECT g.id FROM lecturer_groups g LEFT JOIN lecturer_group_members m ON m.group_id=g.id AND m.role='LEADER' WHERE g.is_active=1 GROUP BY g.id HAVING COUNT(m.lecturer_id)<>1) x"));
Console.WriteLine($"LEGACY_INVALID_ACTIVE_GROUPS={invalid}");
var options = new DbContextOptionsBuilder<AppDbContext>().UseMySql(cs.ConnectionString, ServerVersion.AutoDetect(cs.ConnectionString)).UseSnakeCaseNamingConvention().Options;
var f = await Seed(options);
var port = FreePort(); using var api = StartApi(apiProject, port);
try
{
    using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
    await Wait(http, api); await Run(http, f, options); Console.WriteLine("LECTURER_GROUP_API_MYSQL=PASS");
}
finally { if (!api.HasExited) api.Kill(true); await api.WaitForExitAsync(); }

static async Task Run(HttpClient h, Fixture f, DbContextOptions<AppDbContext> options)
{
    var main = await Login(h, f.MainUser); var leader = await Login(h, f.LeaderUser); var support = await Login(h, f.SupportUser); var outsider = await Login(h, f.OutsiderUser);
    await E(h, HttpMethod.Get, "/api/topic-periods", null, null, 410);
    var mainClass = await E(h, HttpMethod.Get, $"/api/lecturer/classes/{f.ClassId}", main, null, 200);
    if (!mainClass.RootElement.GetProperty("data").GetProperty("canManageGroups").GetBoolean()) throw new Exception("Main lecturer capability was false.");
    var created = await E(h, HttpMethod.Post, $"/api/lecturer/classes/{f.ClassId}/lecturer-groups", main, new { name = "Group " + f.Prefix, leaderLecturerId = f.LeaderId }, 201);
    var gid = created.RootElement.GetProperty("data").GetProperty("id").GetInt32();
    var leaderClass = await E(h, HttpMethod.Get, $"/api/lecturer/classes/{f.ClassId}", leader, null, 200);
    if (leaderClass.RootElement.GetProperty("data").GetProperty("canManageGroups").GetBoolean()) throw new Exception("Group Leader capability was true.");
    await E(h, HttpMethod.Post, $"/api/lecturer/classes/{f.ClassId}/lecturer-groups", leader, new { name = "Forbidden", leaderLecturerId = f.LeaderId }, 403);
    await E(h, HttpMethod.Post, $"/api/lecturer/lecturer-groups/{gid}/members", main, new { lecturerId = f.SupportId, role = "SUPPORT" }, 200);
    var supportClass = await E(h, HttpMethod.Get, $"/api/lecturer/classes/{f.ClassId}", support, null, 200);
    if (supportClass.RootElement.GetProperty("data").GetProperty("canManageGroups").GetBoolean()) throw new Exception("Support capability was true.");
    await E(h, HttpMethod.Post, $"/api/lecturer/lecturer-groups/{gid}/members", main, new { lecturerId = f.SupportId, role = "SUPPORT" }, 409);
    await E(h, HttpMethod.Post, $"/api/lecturer/lecturer-groups/{gid}/members", main, new { lecturerId = f.StudentId, role = "SUPPORT" }, 400);
    await E(h, HttpMethod.Post, $"/api/lecturer/lecturer-groups/{gid}/members", main, new { lecturerId = f.LockedId, role = "SUPPORT" }, 400);
    await E(h, HttpMethod.Put, $"/api/lecturer/lecturer-groups/{gid}/members/{f.LeaderId}", main, new { role = "SUPPORT" }, 409);
    await E(h, HttpMethod.Put, $"/api/lecturer/lecturer-groups/{gid}/members/{f.SupportId}", main, new { role = "LEADER" }, 200);
    await E(h, HttpMethod.Delete, $"/api/lecturer/lecturer-groups/{gid}/members/{f.SupportId}", main, null, 409);
    await E(h, HttpMethod.Patch, $"/api/lecturer/lecturer-groups/{gid}/status", main, new { isActive = false }, 200);
    await E(h, HttpMethod.Delete, $"/api/lecturer/lecturer-groups/{gid}/members/{f.SupportId}", main, null, 200);
    await E(h, HttpMethod.Patch, $"/api/lecturer/lecturer-groups/{gid}/status", main, new { isActive = true }, 409);
    await E(h, HttpMethod.Put, $"/api/lecturer/lecturer-groups/{gid}/members/{f.LeaderId}", main, new { role = "LEADER" }, 200);
    await E(h, HttpMethod.Patch, $"/api/lecturer/lecturer-groups/{gid}/status", main, new { isActive = true }, 200);
    await E(h, HttpMethod.Get, $"/api/lecturer/classes/{f.ClassId}/lecturer-lookup?groupId={f.OtherGroupId}", main, null, 404);
    await E(h, HttpMethod.Get, $"/api/lecturer/classes/{f.ClassId}", outsider, null, 404);

    var race = await E(h, HttpMethod.Post, $"/api/lecturer/classes/{f.ClassId}/lecturer-groups", main, new { name = "Race " + f.Prefix, leaderLecturerId = f.LeaderId }, 201);
    var rid = race.RootElement.GetProperty("data").GetProperty("id").GetInt32();
    foreach (var id in new[] { f.SupportId, f.OutsiderId }) await E(h, HttpMethod.Post, $"/api/lecturer/lecturer-groups/{rid}/members", main, new { lecturerId = id, role = "SUPPORT" }, 200);
    var transfers = await Task.WhenAll(S(h, HttpMethod.Put, $"/api/lecturer/lecturer-groups/{rid}/members/{f.SupportId}", main, new { role = "LEADER" }), S(h, HttpMethod.Put, $"/api/lecturer/lecturer-groups/{rid}/members/{f.OutsiderId}", main, new { role = "LEADER" }));
    if (!transfers.Contains(200) || transfers.Any(x => x is not (200 or 409))) throw new Exception("Concurrent leader transfer failed: " + string.Join(',', transfers));
    var adds = await Task.WhenAll(S(h, HttpMethod.Post, $"/api/lecturer/lecturer-groups/{rid}/members", main, new { lecturerId = f.CandidateId, role = "SUPPORT" }), S(h, HttpMethod.Post, $"/api/lecturer/lecturer-groups/{rid}/members", main, new { lecturerId = f.CandidateId, role = "SUPPORT" }));
    if (!adds.Order().SequenceEqual(new[] { 200, 409 })) throw new Exception("Concurrent add failed: " + string.Join(',', adds));
    await using var db = new AppDbContext(options);
    if (await db.LecturerGroupMembers.CountAsync(x => x.GroupId == rid && x.Role == LecturerGroupRole.Leader) != 1) throw new Exception("Leader invariant failed.");
    if (await db.LecturerGroupMembers.CountAsync(x => x.GroupId == rid && x.LecturerId == f.CandidateId) != 1) throw new Exception("Duplicate membership created.");
    var candidateAudits = await db.AuditLogs.Where(x => x.Action == "LECTURER_GROUP_MEMBER_ADDED" && x.EntityId == rid.ToString()).Select(x => x.Details).ToListAsync();
    if (candidateAudits.Count(x => x?.Contains(f.CandidateId.ToString(), StringComparison.Ordinal) == true) != 1) throw new Exception("Duplicate audit created.");
    Console.WriteLine("MYSQL_CONCURRENCY=PASS");
}

static async Task<Fixture> Seed(DbContextOptions<AppDbContext> o)
{
    await using var db = new AppDbContext(o); var p = "it3a" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff"); var hash = new BCryptPasswordHasher(4);
    User U(string s, UserRole r, bool a = true) => new() { Username = p + s, PasswordHash = hash.Hash(password), FullName = "Fixture " + s, Role = r, IsActive = a, MustChangePassword = false };
    var main=U("main",UserRole.Lecturer); var lead=U("lead",UserRole.Lecturer); var sup=U("sup",UserRole.Lecturer); var outsider=U("out",UserRole.Lecturer); var cand=U("cand",UserRole.Lecturer); var locked=U("lock",UserRole.Lecturer,false); var stu=U("stu",UserRole.Student); var admin=U("adm",UserRole.Admin);
    db.Users.AddRange(main,lead,sup,outsider,cand,locked,stu,admin); await db.SaveChangesAsync();
    foreach(var u in new[]{main,lead,sup,outsider,cand,locked}) db.Lecturers.Add(new Lecturer{UserId=u.Id,LecturerCode=p+u.Id}); db.Students.Add(new Student{UserId=stu.Id,StudentCode=p+"S"}); await db.SaveChangesAsync();
    var c1=new TopicClass{Code=p+"C1",Name="3A",Semester="HK1",AcademicYear="2026",Status=ClassStatus.Open,MainLecturerId=main.Id,CreatedById=admin.Id}; var c2=new TopicClass{Code=p+"C2",Name="Other",Semester="HK1",AcademicYear="2026",Status=ClassStatus.Open,MainLecturerId=main.Id,CreatedById=admin.Id}; db.TopicClasses.AddRange(c1,c2); await db.SaveChangesAsync();
    var og=new LecturerGroup{ClassId=c2.Id,Name="Other",IsActive=true,CreatedById=main.Id}; db.LecturerGroups.Add(og); await db.SaveChangesAsync(); db.LecturerGroupMembers.Add(new LecturerGroupMember{GroupId=og.Id,LecturerId=main.Id,Role=LecturerGroupRole.Leader,AssignedById=main.Id,AssignedAt=DateTime.UtcNow}); await db.SaveChangesAsync();
    Console.WriteLine($"FIXTURE_PREFIX={p}"); return new(p,c1.Id,og.Id,main.Username,lead.Username,sup.Username,outsider.Username,lead.Id,sup.Id,outsider.Id,cand.Id,locked.Id,stu.Id);
}

static async Task<string> Login(HttpClient h,string u)=>(await E(h,HttpMethod.Post,"/api/auth/login",null,new{username=u,password},200)).RootElement.GetProperty("data").GetProperty("accessToken").GetString()!;
static HttpRequestMessage R(HttpMethod m,string p,string? t,object? b){var r=new HttpRequestMessage(m,p);if(t!=null)r.Headers.Authorization=new AuthenticationHeaderValue("Bearer",t);if(b!=null)r.Content=JsonContent.Create(b);return r;}
static async Task<JsonDocument> E(HttpClient h,HttpMethod m,string p,string? t,object? b,int s){using var q=R(m,p,t,b);using var r=await h.SendAsync(q);var x=await r.Content.ReadAsStringAsync();if((int)r.StatusCode!=s)throw new Exception($"{m} {p}: expected {s}, got {(int)r.StatusCode}; {Safe(x)}");return string.IsNullOrWhiteSpace(x)?JsonDocument.Parse("{}"):JsonDocument.Parse(x);}
static async Task<int> S(HttpClient h,HttpMethod m,string p,string t,object b){using var q=R(m,p,t,b);using var r=await h.SendAsync(q);return(int)r.StatusCode;}
static string Safe(string x){try{using var j=JsonDocument.Parse(x);return j.RootElement.TryGetProperty("code",out var c)?"code="+c.GetString():"json";}catch{return"non-json";}}
static Process StartApi(string project,int port){var s=new ProcessStartInfo("dotnet"){WorkingDirectory=Path.GetDirectoryName(project)!,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true};foreach(var a in new[]{"run","--no-build","--project",project,"--no-launch-profile"})s.ArgumentList.Add(a);s.Environment["ASPNETCORE_ENVIRONMENT"]="Development";s.Environment["ASPNETCORE_URLS"]=$"http://127.0.0.1:{port}";s.Environment["CDTN_CONNECTION_STRING_NAME"]=key;var p=Process.Start(s)!;p.BeginOutputReadLine();p.BeginErrorReadLine();return p;}
static async Task Wait(HttpClient h,Process p){for(var i=0;i<120;i++){if(p.HasExited)throw new Exception("API exited.");try{using var r=await h.GetAsync("/api/topic-periods");if((int)r.StatusCode==410)return;}catch(HttpRequestException){}await Task.Delay(250);}throw new TimeoutException();}
static int FreePort(){var l=new TcpListener(IPAddress.Loopback,0);l.Start();var p=((IPEndPoint)l.LocalEndpoint).Port;l.Stop();return p;}
static async Task<object?> Scalar(MySqlConnection c,string s){await using var q=c.CreateCommand();q.CommandText=s;return await q.ExecuteScalarAsync();}
file sealed record Fixture(string Prefix,int ClassId,int OtherGroupId,string MainUser,string LeaderUser,string SupportUser,string OutsiderUser,int LeaderId,int SupportId,int OutsiderId,int CandidateId,int LockedId,int StudentId);
