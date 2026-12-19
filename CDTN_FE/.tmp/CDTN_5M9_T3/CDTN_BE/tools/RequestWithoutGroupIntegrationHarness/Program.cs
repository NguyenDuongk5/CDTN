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

const string key = "FacultyIntegrationTest", expectedDatabase = "cdtn_faculty_test_20261101155931", password = "Request5E1!2026";
var repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
var apiProject = Path.Combine(repo, "CDTN.API", "CDTN.API.csproj");
var config = new ConfigurationBuilder().AddUserSecrets(Assembly.GetExecutingAssembly(), false).Build();
var raw = config.GetConnectionString(key) ?? throw new InvalidOperationException($"Missing ConnectionStrings:{key}.");
var cs = new MySqlConnectionStringBuilder(raw);
if (!string.Equals(cs.Database, expectedDatabase, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Integration connection targets the wrong database.");
await using var connection = new MySqlConnection(cs.ConnectionString); await connection.OpenAsync();
var selected = Convert.ToString(await Scalar(connection, "SELECT DATABASE()"));
if (!string.Equals(selected, expectedDatabase, StringComparison.OrdinalIgnoreCase) || string.Equals(selected, "cdtn", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("SELECT DATABASE() safety check failed.");
Console.WriteLine($"DATABASE_VERIFIED={selected}");
var options = new DbContextOptionsBuilder<AppDbContext>().UseMySql(cs.ConnectionString, DbSetup.ServerVersion).UseSnakeCaseNamingConvention().Options;
int requestsBefore, assignmentsBefore, linkedBefore;
await using (var before = new AppDbContext(options))
{
    requestsBefore = await before.TopicRequests.CountAsync(); assignmentsBefore = await before.TopicAssignments.CountAsync();
    linkedBefore = await before.TopicAssignments.CountAsync(a => a.Request.StudentGroupId == a.StudentGroupId);
    Console.WriteLine($"MIGRATION_BEFORE={(await before.Database.GetAppliedMigrationsAsync()).LastOrDefault() ?? "NONE"}");
    await before.Database.MigrateAsync();
}
await using (var after = new AppDbContext(options))
{
    var applied = (await after.Database.GetAppliedMigrationsAsync()).ToList();
    if (!applied.Any(m => m.EndsWith("AllowTopicRequestWithoutGroup", StringComparison.Ordinal))) throw new InvalidOperationException("5E1 migration missing.");
    if (await after.TopicRequests.CountAsync() != requestsBefore || await after.TopicAssignments.CountAsync() != assignmentsBefore || await after.TopicAssignments.CountAsync(a => a.Request.StudentGroupId == a.StudentGroupId) != linkedBefore) throw new InvalidOperationException("Legacy reconciliation changed.");
    Console.WriteLine($"MIGRATION_AFTER={applied.Last()}");
    Console.WriteLine($"LEGACY_RECONCILED=requests:{requestsBefore},assignments:{assignmentsBefore},matchingLinks:{linkedBefore}");
}
var fixture = await Seed(options); var port = FreePort(); using var api = StartApi(apiProject, port); Console.WriteLine($"API_ADDRESS=http://127.0.0.1:{port}");
try
{
    using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") }; await Wait(http, api);
    var leader = await Login(http, fixture.LeaderUsername); var outsider = await Login(http, fixture.OutsiderUsername);
    var list = await Send(http, HttpMethod.Get, $"/api/lecturer/classes/{fixture.ClassId}/requests?keyword={Uri.EscapeDataString(fixture.Prefix)}", leader, null, 200);
    var items = list.RootElement.GetProperty("data").GetProperty("items");
    if (items.GetArrayLength() != 3 || items.EnumerateArray().Any(x => x.GetProperty("studentGroupId").ValueKind != JsonValueKind.Null)) throw new InvalidOperationException("List did not return nullable requests.");
    var detail = await Send(http, HttpMethod.Get, $"/api/lecturer/requests/{fixture.RegisterId}", leader, null, 200); var dto = detail.RootElement.GetProperty("data");
    if (dto.GetProperty("studentGroupName").ValueKind != JsonValueKind.Null || dto.GetProperty("submittedById").GetInt32() != fixture.StudentId) throw new InvalidOperationException("Detail contract mismatch.");
    await Send(http, HttpMethod.Get, $"/api/lecturer/requests/{fixture.RegisterId}", outsider, null, 404);
    await Send(http, HttpMethod.Post, $"/api/lecturer/requests/{fixture.RegisterId}/approve", leader, new { }, 409);
    await Send(http, HttpMethod.Post, $"/api/lecturer/requests/{fixture.ProposalId}/approve", leader, new { topic = (object?)null }, 409);
    await Send(http, HttpMethod.Post, $"/api/lecturer/requests/{fixture.RejectId}/reject", leader, new { reviewNote = "5E1 integration rejection" }, 200);
}
finally { if (!api.HasExited) api.Kill(true); await api.WaitForExitAsync(); }
await using (var verify = new AppDbContext(options))
{
    var pending = new[] { fixture.RegisterId, fixture.ProposalId };
    if (await verify.TopicRequests.CountAsync(r => pending.Contains(r.Id) && r.Status == RequestStatus.Pending && r.StudentGroupId == null) != 2) throw new InvalidOperationException("Blocked approval mutated requests.");
    if (await verify.TopicAssignments.AnyAsync(a => pending.Contains(a.RequestId)) || await verify.StudentGroups.AnyAsync(g => g.Name.StartsWith(fixture.Prefix))) throw new InvalidOperationException("Blocked approval left partial data.");
    if (!await verify.Notifications.AnyAsync(n => n.UserId == fixture.StudentId && n.Type == "REQUEST_REJECTED")) throw new InvalidOperationException("Submitter notification missing.");
}
Console.WriteLine($"FIXTURE_PREFIX={fixture.Prefix}"); Console.WriteLine("REQUEST_WITHOUT_GROUP_API_MYSQL=PASS");

static async Task<Fixture> Seed(DbContextOptions<AppDbContext> o)
{
    await using var db = new AppDbContext(o); var p = "it5e1" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff"); var now = DateTime.UtcNow; var hash = new BCryptPasswordHasher(4);
    var admin = await db.Users.Where(u => u.Role == UserRole.Admin).OrderBy(u => u.Id).Select(u => (int?)u.Id).FirstOrDefaultAsync() ?? throw new Exception("No admin.");
    var faculty = await db.Faculties.OrderBy(f => f.Id).Select(f => (int?)f.Id).FirstOrDefaultAsync() ?? throw new Exception("No faculty.");
    User LU(string s) => new() { Username=p+s,PasswordHash=hash.Hash(password),FullName=p+" "+s,FacultyId=faculty,Role=UserRole.Lecturer,IsActive=true,MustChangePassword=false,PasswordChangedAt=now };
    var main=LU("main");var leader=LU("leader");var outsider=LU("outsider");var student=new User{Username=p+"student",PasswordHash=hash.Hash(password),FullName=p+" submitter",FacultyId=faculty,Role=UserRole.Student,IsActive=true,MustChangePassword=false,PasswordChangedAt=now};
    db.Users.AddRange(main,leader,outsider,student);await db.SaveChangesAsync();
    db.Lecturers.AddRange(new Lecturer{UserId=main.Id,LecturerCode=p+"M"},new Lecturer{UserId=leader.Id,LecturerCode=p+"L"},new Lecturer{UserId=outsider.Id,LecturerCode=p+"O"});db.Students.Add(new Student{UserId=student.Id,StudentCode=p+"S"});await db.SaveChangesAsync();
    var cls=new TopicClass{Code=p+"C",Name=p+" class",Semester="1",AcademicYear="2026-2027",FacultyId=faculty,MainLecturerId=main.Id,Status=ClassStatus.Open,RegistrationStart=now.AddDays(-1),RegistrationEnd=now.AddDays(7),MinGroupSize=1,MaxGroupSize=3,AllowProposal=true,ApprovalPolicy=ApprovalPolicy.GroupLeader,CreatedById=admin};db.TopicClasses.Add(cls);await db.SaveChangesAsync();
    var group=new LecturerGroup{ClassId=cls.Id,Name=p+" group",IsActive=true,CreatedById=main.Id};var other=new LecturerGroup{ClassId=cls.Id,Name=p+" outsider",IsActive=true,CreatedById=main.Id};db.LecturerGroups.AddRange(group,other);await db.SaveChangesAsync();
    db.LecturerGroupMembers.AddRange(new LecturerGroupMember{GroupId=group.Id,LecturerId=leader.Id,Role=LecturerGroupRole.Leader,AssignedById=main.Id,AssignedAt=now},new LecturerGroupMember{GroupId=other.Id,LecturerId=outsider.Id,Role=LecturerGroupRole.Leader,AssignedById=main.Id,AssignedAt=now});db.ClassStudents.Add(new ClassStudent{ClassId=cls.Id,StudentId=student.Id,AddedById=admin,AddedAt=now});
    var topic=new Topic{ClassId=cls.Id,LecturerGroupId=group.Id,Code=(p+"T").ToUpperInvariant(),Title=p+" topic",Description="5E1",Objective="5E1",SupervisorLecturerId=leader.Id,MaxMember=3,RegistrationStatus=TopicRegistrationStatus.Open,Status=TopicStatus.Published,Difficulty=TopicDifficulty.Medium,Source=TopicSource.Lecturer,CreatedById=leader.Id};db.Topics.Add(topic);await db.SaveChangesAsync();
    TopicRequest P(string s)=>new(){ClassId=cls.Id,StudentGroupId=null,LecturerGroupId=group.Id,Type=RequestType.Proposal,ProposedTitle=p+s,ProposedDescription="5E1",SubmittedById=student.Id,Status=RequestStatus.Pending};
    var register=new TopicRequest{ClassId=cls.Id,StudentGroupId=null,LecturerGroupId=group.Id,TopicId=topic.Id,Type=RequestType.Register,SubmittedById=student.Id,Status=RequestStatus.Pending};var proposal=P(" proposal");var reject=P(" reject");db.TopicRequests.AddRange(register,proposal,reject);await db.SaveChangesAsync();
    return new Fixture(p,cls.Id,student.Id,register.Id,proposal.Id,reject.Id,leader.Username,outsider.Username);
}
static async Task<string> Login(HttpClient h,string u)=>(await Send(h,HttpMethod.Post,"/api/auth/login",null,new{username=u,password},200)).RootElement.GetProperty("data").GetProperty("accessToken").GetString()!;
static async Task<JsonDocument> Send(HttpClient h,HttpMethod m,string path,string? token,object? body,int expected){using var q=new HttpRequestMessage(m,path);if(token is not null)q.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);if(body is not null)q.Content=JsonContent.Create(body);using var r=await h.SendAsync(q);var x=await r.Content.ReadAsStringAsync();if((int)r.StatusCode!=expected)throw new Exception($"{m} {path}: expected {expected}, got {(int)r.StatusCode}; {Safe(x)}");return string.IsNullOrWhiteSpace(x)?JsonDocument.Parse("{}"):JsonDocument.Parse(x);}
static string Safe(string x){try{using var j=JsonDocument.Parse(x);return j.RootElement.TryGetProperty("code",out var c)?"code="+c.GetString():"json";}catch{return"non-json";}}
static Process StartApi(string project,int port){var s=new ProcessStartInfo("dotnet"){WorkingDirectory=Path.GetDirectoryName(project)!,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true};foreach(var a in new[]{"run","--no-build","--project",project,"--no-launch-profile"})s.ArgumentList.Add(a);s.Environment["ASPNETCORE_ENVIRONMENT"]="Development";s.Environment["ASPNETCORE_URLS"]=$"http://127.0.0.1:{port}";s.Environment["CDTN_CONNECTION_STRING_NAME"]=key;var p=Process.Start(s)!;p.BeginOutputReadLine();p.BeginErrorReadLine();return p;}
static async Task Wait(HttpClient h,Process p){for(var i=0;i<120;i++){if(p.HasExited)throw new Exception("API exited.");try{using var r=await h.GetAsync("/api/topic-periods");if((int)r.StatusCode==410)return;}catch(HttpRequestException){}await Task.Delay(250);}throw new TimeoutException();}
static int FreePort(){var l=new TcpListener(IPAddress.Loopback,0);l.Start();var p=((IPEndPoint)l.LocalEndpoint).Port;l.Stop();return p;}
static async Task<object?> Scalar(MySqlConnection c,string sql){await using var q=c.CreateCommand();q.CommandText=sql;return await q.ExecuteScalarAsync();}
file sealed record Fixture(string Prefix,int ClassId,int StudentId,int RegisterId,int ProposalId,int RejectId,string LeaderUsername,string OutsiderUsername);
