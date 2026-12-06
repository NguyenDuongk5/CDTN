using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Net;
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
const string password = "Topic4D!2026";
const string expectedDatabase = "cdtn_faculty_test_20261101155931";
var repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
var apiProject = Path.Combine(repo, "CDTN.API", "CDTN.API.csproj");
var config = new ConfigurationBuilder().AddUserSecrets(Assembly.GetExecutingAssembly(), false).Build();
var raw = config.GetConnectionString(key) ?? throw new InvalidOperationException($"Missing ConnectionStrings:{key}.");
var cs = new MySqlConnectionStringBuilder(raw);
if (!string.Equals(cs.Database, expectedDatabase, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("ConnectionStrings:FacultyIntegrationTest does not target the approved 4D database.");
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
var fixture = await SeedFixture(options);
var port = FreePort(); using var api = StartApi(apiProject, port);
Console.WriteLine($"API_ADDRESS=http://127.0.0.1:{port}");
try { using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") }; await Wait(http, api); await VerifyApi(http, fixture, options); }
finally { if (!api.HasExited) api.Kill(true); await api.WaitForExitAsync(); }
Console.WriteLine("TOPIC_4D_API_MYSQL=PASS");

static async Task<Fixture> SeedFixture(DbContextOptions<AppDbContext> options)
{
    await using var db = new AppDbContext(options); var prefix = "it4d" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff"); var hash = new BCryptPasswordHasher(4); var now = DateTime.UtcNow;
    var adminId = await db.Users.Where(u => u.Role == UserRole.Admin).OrderBy(u => u.Id).Select(u => (int?)u.Id).FirstOrDefaultAsync() ?? throw new InvalidOperationException("No Admin.");
    var facultyId = await db.Faculties.OrderBy(f => f.Id).Select(f => (int?)f.Id).FirstOrDefaultAsync() ?? throw new InvalidOperationException("No Faculty.");
    User U(string suffix, bool active = true) => new() { Username = prefix + suffix, PasswordHash = hash.Hash(password), FullName = "IT4D " + suffix, FacultyId = facultyId, Role = UserRole.Lecturer, IsActive = active, MustChangePassword = false, PasswordChangedAt = now };
    var main=U("main"); var leader=U("leader"); var support=U("support"); var outsider=U("outside"); var locked=U("locked",false);
    User S(string suffix) => new() { Username=prefix+suffix,PasswordHash=hash.Hash(password),FullName="IT4D "+suffix,FacultyId=facultyId,Role=UserRole.Student,IsActive=true,MustChangePassword=false,PasswordChangedAt=now };
    var proposalStudent=S("proposalstudent"); var registerStudent=S("registerstudent"); var manualStudent=S("manualstudent");
    db.Users.AddRange(main,leader,support,outsider,locked,proposalStudent,registerStudent,manualStudent); await db.SaveChangesAsync();
    foreach(var u in new[]{main,leader,support,outsider,locked}) db.Lecturers.Add(new Lecturer{UserId=u.Id,LecturerCode=(prefix+u.Id)[..Math.Min(30,(prefix+u.Id).Length)]});
    db.Students.AddRange(
        new Student{UserId=proposalStudent.Id,StudentCode=(prefix+"P")[..Math.Min(30,(prefix+"P").Length)]},
        new Student{UserId=registerStudent.Id,StudentCode=(prefix+"R")[..Math.Min(30,(prefix+"R").Length)]},
        new Student{UserId=manualStudent.Id,StudentCode=(prefix+"M")[..Math.Min(30,(prefix+"M").Length)]}); await db.SaveChangesAsync();
    var cls=new TopicClass{Code=prefix+"C",Name="IT4D proposal class",Semester="1",AcademicYear="2026-2027",FacultyId=facultyId,MainLecturerId=main.Id,Status=ClassStatus.Open,RegistrationStart=now.AddDays(-10),RegistrationEnd=now.AddDays(30),MinGroupSize=1,MaxGroupSize=3,AllowProposal=true,ApprovalPolicy=ApprovalPolicy.GroupLeader,CreatedById=adminId};
    db.TopicClasses.Add(cls); await db.SaveChangesAsync();
    var group=new LecturerGroup{ClassId=cls.Id,Name="IT4D reviewer group",IsActive=true,CreatedById=main.Id}; db.LecturerGroups.Add(group); await db.SaveChangesAsync();
    db.LecturerGroupMembers.AddRange(
        new LecturerGroupMember{GroupId=group.Id,LecturerId=leader.Id,Role=LecturerGroupRole.Leader,AssignedById=main.Id,AssignedAt=now},
        new LecturerGroupMember{GroupId=group.Id,LecturerId=support.Id,Role=LecturerGroupRole.Support,AssignedById=main.Id,AssignedAt=now},
        new LecturerGroupMember{GroupId=group.Id,LecturerId=locked.Id,Role=LecturerGroupRole.Support,AssignedById=main.Id,AssignedAt=now});
    db.ClassStudents.AddRange(new[] { proposalStudent, registerStudent, manualStudent }
        .Select(s => new ClassStudent{ClassId=cls.Id,StudentId=s.Id,AddedById=adminId,AddedAt=now}));
    var proposalSg=new StudentGroup{ClassId=cls.Id,Name="IT4D automated proposal",LeaderStudentId=proposalStudent.Id};
    var registerSg=new StudentGroup{ClassId=cls.Id,Name="IT4D register regression",LeaderStudentId=registerStudent.Id};
    var manualSg=new StudentGroup{ClassId=cls.Id,Name="IT4D manual proposal",LeaderStudentId=manualStudent.Id};
    db.StudentGroups.AddRange(proposalSg,registerSg,manualSg); await db.SaveChangesAsync();
    db.StudentGroupMembers.AddRange(
        new StudentGroupMember{GroupId=proposalSg.Id,ClassId=cls.Id,StudentId=proposalStudent.Id,JoinedAt=now},
        new StudentGroupMember{GroupId=registerSg.Id,ClassId=cls.Id,StudentId=registerStudent.Id,JoinedAt=now},
        new StudentGroupMember{GroupId=manualSg.Id,ClassId=cls.Id,StudentId=manualStudent.Id,JoinedAt=now});
    var proposal=new TopicRequest{ClassId=cls.Id,StudentGroupId=proposalSg.Id,LecturerGroupId=group.Id,Type=RequestType.Proposal,ProposedTitle="IT4D automated proposal",ProposedDescription="Automated proposal integration fixture",ProposedTechnologies="Vue, ASP.NET Core",ProposedField="Education",ProposedDifficulty=TopicDifficulty.Medium,SubmittedById=proposalStudent.Id,Status=RequestStatus.Pending};
    var manualProposal=new TopicRequest{ClassId=cls.Id,StudentGroupId=manualSg.Id,LecturerGroupId=group.Id,Type=RequestType.Proposal,ProposedTitle="IT4D manual UI proposal",ProposedDescription="Open this pending proposal in the 4C form",ProposedTechnologies="Vue",ProposedField="Testing",ProposedDifficulty=TopicDifficulty.Easy,SubmittedById=manualStudent.Id,Status=RequestStatus.Pending};
    var registerTopic=new Topic{ClassId=cls.Id,LecturerGroupId=group.Id,Code=(prefix+"-REGISTER").ToUpperInvariant(),Title="IT4D register topic",Description="Register regression",Objective="Regression",SupervisorLecturerId=leader.Id,MaxMember=3,RegistrationStatus=TopicRegistrationStatus.Open,Difficulty=TopicDifficulty.Medium,Source=TopicSource.Lecturer,Status=TopicStatus.Published,CreatedById=leader.Id};
    db.Topics.Add(registerTopic); await db.SaveChangesAsync();
    var register=new TopicRequest{ClassId=cls.Id,StudentGroupId=registerSg.Id,LecturerGroupId=group.Id,TopicId=registerTopic.Id,Type=RequestType.Register,SubmittedById=registerStudent.Id,Status=RequestStatus.Pending};
    db.TopicRequests.AddRange(proposal,manualProposal,register); await db.SaveChangesAsync(); Console.WriteLine($"FIXTURE_PREFIX={prefix}");
    Console.WriteLine($"MANUAL_PROPOSAL_ID={manualProposal.Id}"); Console.WriteLine($"REVIEWER_USERNAME={leader.Username}");
    return new(prefix,cls.Id,group.Id,proposal.Id,manualProposal.Id,register.Id,registerTopic.Id,proposalStudent.Id,main.Username,leader.Username,support.Username,outsider.Username,main.Id,leader.Id,support.Id,outsider.Id,locked.Id);
}

static async Task VerifyApi(HttpClient h, Fixture f, DbContextOptions<AppDbContext> options)
{
    var main=await Login(h,f.MainUser);var leader=await Login(h,f.LeaderUser);var support=await Login(h,f.SupportUser);var outsider=await Login(h,f.OutsiderUser);
    object Topic(string code,int supervisor,int max=3)=>new{code,title="Approved proposal",description="Approved description",objective="Approved objective",requirements=(string?)null,expectedOutput=(string?)null,technologies="Vue",field="Testing",difficulty="MEDIUM",supervisorLecturerId=supervisor,maxMember=max,registrationStart=(DateTime?)null,registrationEnd=(DateTime?)null,registrationStatus="OPEN"};
    object Body(object? topic)=>new{reviewNote="4D integration",topic};

    await using (var before = new AppDbContext(options))
    {
        var notificationCount=await before.Notifications.CountAsync(n=>n.UserId==f.ProposalStudentId);
        var topicCount=await before.Topics.CountAsync(); var assignmentCount=await before.TopicAssignments.CountAsync();
        await E(h,HttpMethod.Post,$"/api/lecturer/requests/{f.ProposalId}/approve",leader,Body(new{title="Incomplete"}),400);
        before.ChangeTracker.Clear(); var request=await before.TopicRequests.FindAsync(f.ProposalId);
        if(request is null||request.Status!=RequestStatus.Pending||request.TopicId is not null)throw new Exception("Invalid proposal changed request.");
        if(await before.Topics.CountAsync()!=topicCount||await before.TopicAssignments.CountAsync()!=assignmentCount||await before.Notifications.CountAsync(n=>n.UserId==f.ProposalStudentId)!=notificationCount)throw new Exception("Invalid proposal produced side effects.");
        Console.WriteLine("PROPOSAL_INVALID_ATOMIC=PASS");
    }

    await E(h,HttpMethod.Post,$"/api/lecturer/requests/{f.ProposalId}/approve",support,Body(Topic(f.Prefix+"-SUPPORT",f.LeaderId)),403);
    await E(h,HttpMethod.Post,$"/api/lecturer/requests/{f.ProposalId}/approve",outsider,Body(Topic(f.Prefix+"-OUTSIDE",f.LeaderId)),404);
    Console.WriteLine("PROPOSAL_APPROVAL_POLICY=PASS");

    var normalized=(f.Prefix+"-approved").ToUpperInvariant();
    var approved=await E(h,HttpMethod.Post,$"/api/lecturer/requests/{f.ProposalId}/approve",leader,Body(Topic("  "+normalized.ToLowerInvariant()+"  ",f.LeaderId)),200);
    if(approved.RootElement.GetProperty("data").GetProperty("request").GetProperty("status").GetString()!="APPROVED")throw new Exception("Approve response status mismatch.");
    await using (var after = new AppDbContext(options))
    {
        var request=await after.TopicRequests.FindAsync(f.ProposalId)??throw new Exception("Proposal missing.");
        var topic=await after.Topics.FindAsync(request.TopicId)??throw new Exception("Created topic missing.");
        var assignment=await after.TopicAssignments.SingleOrDefaultAsync(a=>a.RequestId==f.ProposalId)??throw new Exception("Assignment missing.");
        if(request.Status!=RequestStatus.Approved||topic.Code!=normalized||topic.SupervisorLecturerId!=f.LeaderId||topic.MaxMember!=3||topic.RegistrationStatus!=TopicRegistrationStatus.Open||topic.RegistrationStart is not null||topic.RegistrationEnd is not null||topic.Source!=TopicSource.Proposal||topic.Status!=TopicStatus.Published||assignment.TopicId!=topic.Id)throw new Exception("Approved proposal persistence mismatch.");
        if(!await after.Notifications.AnyAsync(n=>n.UserId==f.ProposalStudentId&&n.Type=="REQUEST_APPROVED"))throw new Exception("Approval notification missing.");
    }
    Console.WriteLine("PROPOSAL_VALID_PERSISTENCE=PASS");

    await E(h,HttpMethod.Post,$"/api/lecturer/requests/{f.ProposalId}/approve",leader,Body(Topic(f.Prefix+"-AGAIN",f.LeaderId)),409);
    await using (var duplicate = new AppDbContext(options))
    {
        if(await duplicate.TopicAssignments.CountAsync(a=>a.RequestId==f.ProposalId)!=1)throw new Exception("Duplicate assignment after reapprove.");
        var request=await duplicate.TopicRequests.FindAsync(f.ProposalId); if(request?.TopicId is null||await duplicate.Topics.CountAsync(t=>t.Id==request.TopicId)!=1)throw new Exception("Duplicate/missing topic after reapprove.");
    }
    Console.WriteLine("PROPOSAL_REAPPROVE_CONFLICT=PASS");

    await E(h,HttpMethod.Post,$"/api/lecturer/requests/{f.RegisterId}/approve",leader,new{reviewNote="register regression",topic=(object?)null},200);
    await using (var regression = new AppDbContext(options))
    {
        var request=await regression.TopicRequests.FindAsync(f.RegisterId); var assignment=await regression.TopicAssignments.SingleOrDefaultAsync(a=>a.RequestId==f.RegisterId);
        if(request?.Status!=RequestStatus.Approved||request.TopicId!=f.RegisterTopicId||assignment?.TopicId!=f.RegisterTopicId)throw new Exception("REGISTER regression failed.");
        var manual=await regression.TopicRequests.FindAsync(f.ManualProposalId);
        if(manual?.Status!=RequestStatus.Pending||manual.TopicId is not null||await regression.TopicAssignments.AnyAsync(a=>a.RequestId==f.ManualProposalId))throw new Exception("Manual proposal was changed.");
    }
    Console.WriteLine("REGISTER_TOPIC_NULL_REGRESSION=PASS");
    Console.WriteLine("MANUAL_PROPOSAL_PENDING=PASS");
    await E(h,HttpMethod.Get,"/api/topic-periods",leader,null,410);
}

static async Task<string> Login(HttpClient h,string u)=>(await E(h,HttpMethod.Post,"/api/auth/login",null,new{username=u,password},200)).RootElement.GetProperty("data").GetProperty("accessToken").GetString()!;
static HttpRequestMessage R(HttpMethod m,string p,string? t,object? b){var r=new HttpRequestMessage(m,p);if(t is not null)r.Headers.Authorization=new AuthenticationHeaderValue("Bearer",t);if(b is not null)r.Content=JsonContent.Create(b);return r;}
static async Task<JsonDocument> E(HttpClient h,HttpMethod m,string p,string? t,object? b,int s){using var q=R(m,p,t,b);using var r=await h.SendAsync(q);var x=await r.Content.ReadAsStringAsync();if((int)r.StatusCode!=s)throw new Exception($"{m} {p}: expected {s}, got {(int)r.StatusCode}; {Safe(x)}");return string.IsNullOrWhiteSpace(x)?JsonDocument.Parse("{}"):JsonDocument.Parse(x);}
static string Safe(string x){try{using var j=JsonDocument.Parse(x);return j.RootElement.TryGetProperty("code",out var c)?"code="+c.GetString():"json";}catch{return"non-json";}}
static Process StartApi(string project,int port){var s=new ProcessStartInfo("dotnet"){WorkingDirectory=Path.GetDirectoryName(project)!,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true};foreach(var a in new[]{"run","--no-build","--project",project,"--no-launch-profile"})s.ArgumentList.Add(a);s.Environment["ASPNETCORE_ENVIRONMENT"]="Development";s.Environment["ASPNETCORE_URLS"]=$"http://127.0.0.1:{port}";s.Environment["CDTN_CONNECTION_STRING_NAME"]=key;var p=Process.Start(s)!;p.BeginOutputReadLine();p.BeginErrorReadLine();return p;}
static async Task Wait(HttpClient h,Process p){for(var i=0;i<120;i++){if(p.HasExited)throw new Exception("API exited.");try{using var r=await h.GetAsync("/api/topic-periods");if((int)r.StatusCode==410)return;}catch(HttpRequestException){}await Task.Delay(250);}throw new TimeoutException();}
static int FreePort(){var l=new TcpListener(IPAddress.Loopback,0);l.Start();var p=((IPEndPoint)l.LocalEndpoint).Port;l.Stop();return p;}
static async Task<object?> Scalar(MySqlConnection c,string s){await using var q=c.CreateCommand();q.CommandText=s;return await q.ExecuteScalarAsync();}
file sealed record Fixture(string Prefix,int ClassId,int GroupId,int ProposalId,int ManualProposalId,int RegisterId,int RegisterTopicId,int ProposalStudentId,string MainUser,string LeaderUser,string SupportUser,string OutsiderUser,int MainId,int LeaderId,int SupportId,int OutsiderId,int LockedId);
