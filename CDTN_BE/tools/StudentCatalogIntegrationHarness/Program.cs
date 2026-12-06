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
const string expectedDatabase = "cdtn_faculty_test_20261101155931";
const string password = "Student5A!2026";
var repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
var apiProject = Path.Combine(repo, "CDTN.API", "CDTN.API.csproj");
var config = new ConfigurationBuilder().AddUserSecrets(Assembly.GetExecutingAssembly(), false).Build();
var raw = config.GetConnectionString(key) ?? throw new InvalidOperationException($"Missing ConnectionStrings:{key}.");
var cs = new MySqlConnectionStringBuilder(raw);
if (!string.Equals(cs.Database, expectedDatabase, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Unsafe database target.");
await using var connection = new MySqlConnection(cs.ConnectionString); await connection.OpenAsync();
var selected = Convert.ToString(await Scalar(connection, "SELECT DATABASE()"));
if (!string.Equals(selected, expectedDatabase, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("SELECT DATABASE() safety check failed.");
Console.WriteLine($"DATABASE_VERIFIED={selected}");
var options = new DbContextOptionsBuilder<AppDbContext>().UseMySql(cs.ConnectionString, DbSetup.ServerVersion).UseSnakeCaseNamingConvention().Options;
await using (var check = new AppDbContext(options))
{
    var pending = (await check.Database.GetPendingMigrationsAsync()).ToList();
    if (pending.Count != 0) throw new InvalidOperationException("Pending migrations: " + string.Join(',', pending));
    var applied = (await check.Database.GetAppliedMigrationsAsync()).ToList();
    if (!applied.Any(m => m.EndsWith("AddTopicDetails", StringComparison.Ordinal))) throw new InvalidOperationException("AddTopicDetails is not applied.");
    Console.WriteLine($"MIGRATION_CURRENT={applied.Last()}");
}
var fixture = await Seed(options);
var port = FreePort(); using var api = StartApi(apiProject, port); Console.WriteLine($"API_ADDRESS=http://127.0.0.1:{port}");
try { using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") }; await Wait(http, api); await Verify(http, fixture); }
finally { if (!api.HasExited) api.Kill(true); await api.WaitForExitAsync(); }
Console.WriteLine("STUDENT_CATALOG_5A_API_MYSQL=PASS");

static async Task<Fixture> Seed(DbContextOptions<AppDbContext> options)
{
    await using var db=new AppDbContext(options);var prefix="it5a"+DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");var now=DateTime.UtcNow;var hash=new BCryptPasswordHasher(4);
    var admin=await db.Users.Where(u=>u.Role==UserRole.Admin).OrderBy(u=>u.Id).Select(u=>u.Id).FirstAsync();
    var faculty=await db.Faculties.OrderBy(f=>f.Id).Select(f=>f.Id).FirstAsync();
    User U(string suffix,UserRole role)=>new(){Username=prefix+suffix,PasswordHash=hash.Hash(password),FullName="IT5A "+suffix,FacultyId=faculty,Role=role,IsActive=true,MustChangePassword=false,PasswordChangedAt=now};
    var lecturer=U("lecturer",UserRole.Lecturer);var allowed=U("allowed",UserRole.Student);var removed=U("removed",UserRole.Student);var same=U("samefaculty",UserRole.Student);
    db.Users.AddRange(lecturer,allowed,removed,same);await db.SaveChangesAsync();
    db.Lecturers.Add(new Lecturer{UserId=lecturer.Id,LecturerCode=(prefix+"L")[..Math.Min(30,(prefix+"L").Length)]});
    foreach(var pair in new[]{(allowed,"A"),(removed,"R"),(same,"S")})db.Students.Add(new Student{UserId=pair.Item1.Id,StudentCode=(prefix+pair.Item2)[..Math.Min(30,(prefix+pair.Item2).Length)]});await db.SaveChangesAsync();
    TopicClass C(string suffix)=>new(){Code=prefix+suffix,Name="IT5A "+suffix,Semester="1",AcademicYear="2026",FacultyId=faculty,MainLecturerId=lecturer.Id,Status=ClassStatus.Open,RegistrationStart=now.AddDays(-1),RegistrationEnd=now.AddDays(10),MinGroupSize=1,MaxGroupSize=4,CreatedById=admin};
    var cls=C("CLASS");var other=C("OTHER");db.TopicClasses.AddRange(cls,other);await db.SaveChangesAsync();
    db.ClassStudents.AddRange(new ClassStudent{ClassId=cls.Id,StudentId=allowed.Id,AddedById=admin,AddedAt=now},new ClassStudent{ClassId=cls.Id,StudentId=removed.Id,AddedById=admin,AddedAt=now.AddDays(-2),RemovedAt=now,RemovedById=admin});
    var group=new LecturerGroup{ClassId=cls.Id,Name="IT5A active group",IsActive=true,CreatedById=lecturer.Id};var inactive=new LecturerGroup{ClassId=cls.Id,Name="IT5A inactive group",IsActive=false,CreatedById=lecturer.Id};var cross=new LecturerGroup{ClassId=other.Id,Name="IT5A other group",IsActive=true,CreatedById=lecturer.Id};db.LecturerGroups.AddRange(group,inactive,cross);await db.SaveChangesAsync();
    db.LecturerGroupMembers.Add(new LecturerGroupMember{GroupId=group.Id,LecturerId=lecturer.Id,Role=LecturerGroupRole.Leader,AssignedById=lecturer.Id,AssignedAt=now});
    Topic T(int classId,int groupId,string code,TopicStatus status,TopicRegistrationStatus? registration,bool complete=true)=>new(){ClassId=classId,LecturerGroupId=groupId,Code=complete?(prefix+code).ToUpperInvariant():null,Title="IT5A "+code,Description="Description",Objective=complete?"Objective":null,SupervisorLecturerId=complete?lecturer.Id:null,MaxMember=complete?3:null,RegistrationStatus=registration,Difficulty=TopicDifficulty.Medium,Source=TopicSource.Lecturer,Status=status,CreatedById=lecturer.Id};
    var locked=T(cls.Id,group.Id,"LOCKED",TopicStatus.Published,TopicRegistrationStatus.Locked);var legacy=T(cls.Id,group.Id,"LEGACY",TopicStatus.Published,null,false);var draft=T(cls.Id,group.Id,"DRAFT",TopicStatus.Draft,TopicRegistrationStatus.Open);var hidden=T(cls.Id,group.Id,"HIDDEN",TopicStatus.Hidden,TopicRegistrationStatus.Open);var inactiveTopic=T(cls.Id,inactive.Id,"INACTIVE",TopicStatus.Published,TopicRegistrationStatus.Open);var crossTopic=T(other.Id,cross.Id,"CROSS",TopicStatus.Published,TopicRegistrationStatus.Open);db.Topics.AddRange(locked,legacy,draft,hidden,inactiveTopic,crossTopic);await db.SaveChangesAsync();
    Console.WriteLine($"FIXTURE_PREFIX={prefix}");return new(cls.Id,other.Id,group.Id,inactive.Id,cross.Id,locked.Id,legacy.Id,draft.Id,hidden.Id,allowed.Username,removed.Username,same.Username);
}

static async Task Verify(HttpClient h,Fixture f)
{
    var allowed=await Login(h,f.Allowed);var removed=await Login(h,f.Removed);var same=await Login(h,f.SameFaculty);
    var groups=await E(h,HttpMethod.Get,$"/api/student/classes/{f.ClassId}/lecturer-groups?page=1&pageSize=1",allowed,null,200);var gp=groups.RootElement.GetProperty("data");if(gp.GetProperty("total").GetInt32()!=1||gp.GetProperty("items")[0].GetProperty("id").GetInt32()!=f.GroupId)throw new Exception("Group filtering/paging failed.");
    var topics=await E(h,HttpMethod.Get,$"/api/student/classes/{f.ClassId}/lecturer-groups/{f.GroupId}/topics?page=1&pageSize=1",allowed,null,200);var tp=topics.RootElement.GetProperty("data");if(tp.GetProperty("total").GetInt32()!=2)throw new Exception("Topic count leaked non-published data.");
    var locked=await E(h,HttpMethod.Get,$"/api/student/classes/{f.ClassId}/lecturer-groups/{f.GroupId}/topics/{f.LockedId}",allowed,null,200);var dto=locked.RootElement.GetProperty("data");if(dto.GetProperty("registrationStatus").GetString()!="LOCKED"||dto.TryGetProperty("canRegister",out _))throw new Exception("Locked topic contract mismatch.");
    var legacy=await E(h,HttpMethod.Get,$"/api/student/classes/{f.ClassId}/lecturer-groups/{f.GroupId}/topics/{f.LegacyId}",allowed,null,200);if(!legacy.RootElement.GetProperty("data").GetProperty("requiresCompletion").GetBoolean())throw new Exception("Legacy nullable topic mismatch.");
    await E(h,HttpMethod.Get,$"/api/student/classes/{f.ClassId}/lecturer-groups/{f.GroupId}/topics/{f.DraftId}",allowed,null,404);await E(h,HttpMethod.Get,$"/api/student/classes/{f.ClassId}/lecturer-groups/{f.GroupId}/topics/{f.HiddenId}",allowed,null,404);await E(h,HttpMethod.Get,$"/api/student/classes/{f.ClassId}/lecturer-groups/{f.InactiveGroupId}/topics",allowed,null,404);await E(h,HttpMethod.Get,$"/api/student/classes/{f.ClassId}/lecturer-groups/{f.CrossGroupId}/topics",allowed,null,404);await E(h,HttpMethod.Get,$"/api/student/classes/{f.OtherClassId}/lecturer-groups/{f.GroupId}/topics/{f.LockedId}",allowed,null,404);
    await E(h,HttpMethod.Get,$"/api/student/classes/{f.ClassId}/lecturer-groups",removed,null,404);await E(h,HttpMethod.Get,$"/api/student/classes/{f.ClassId}/lecturer-groups",same,null,404);
    Console.WriteLine("STUDENT_ACCESS_AND_CATALOG_FILTERS=PASS");
}

static async Task<string> Login(HttpClient h,string u)=>(await E(h,HttpMethod.Post,"/api/auth/login",null,new{username=u,password},200)).RootElement.GetProperty("data").GetProperty("accessToken").GetString()!;
static HttpRequestMessage R(HttpMethod m,string p,string? t,object? b){var r=new HttpRequestMessage(m,p);if(t is not null)r.Headers.Authorization=new AuthenticationHeaderValue("Bearer",t);if(b is not null)r.Content=JsonContent.Create(b);return r;}
static async Task<JsonDocument> E(HttpClient h,HttpMethod m,string p,string? t,object? b,int s){using var q=R(m,p,t,b);using var r=await h.SendAsync(q);var x=await r.Content.ReadAsStringAsync();if((int)r.StatusCode!=s)throw new Exception($"{m} {p}: expected {s}, got {(int)r.StatusCode}; {Safe(x)}");return string.IsNullOrWhiteSpace(x)?JsonDocument.Parse("{}"):JsonDocument.Parse(x);}
static string Safe(string x){try{using var j=JsonDocument.Parse(x);return j.RootElement.TryGetProperty("code",out var c)?"code="+c.GetString():"json";}catch{return"non-json";}}
static Process StartApi(string project,int port){var s=new ProcessStartInfo("dotnet"){WorkingDirectory=Path.GetDirectoryName(project)!,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true};foreach(var a in new[]{"run","--no-build","--project",project,"--no-launch-profile"})s.ArgumentList.Add(a);s.Environment["ASPNETCORE_ENVIRONMENT"]="Development";s.Environment["ASPNETCORE_URLS"]=$"http://127.0.0.1:{port}";s.Environment["CDTN_CONNECTION_STRING_NAME"]=key;var p=Process.Start(s)!;p.BeginOutputReadLine();p.BeginErrorReadLine();return p;}
static async Task Wait(HttpClient h,Process p){for(var i=0;i<120;i++){if(p.HasExited)throw new Exception("API exited.");try{using var r=await h.GetAsync("/api/topic-periods");if((int)r.StatusCode==410)return;}catch(HttpRequestException){}await Task.Delay(250);}throw new TimeoutException();}
static int FreePort(){var l=new TcpListener(IPAddress.Loopback,0);l.Start();var p=((IPEndPoint)l.LocalEndpoint).Port;l.Stop();return p;}
static async Task<object?> Scalar(MySqlConnection c,string s){await using var q=c.CreateCommand();q.CommandText=s;return await q.ExecuteScalarAsync();}
file sealed record Fixture(int ClassId,int OtherClassId,int GroupId,int InactiveGroupId,int CrossGroupId,int LockedId,int LegacyId,int DraftId,int HiddenId,string Allowed,string Removed,string SameFaculty);
