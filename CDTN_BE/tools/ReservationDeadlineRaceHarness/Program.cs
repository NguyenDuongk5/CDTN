using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Reflection;
using System.Text.Json;
using CDTN.BLL.Auth;
using CDTN.BLL.Reservations;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using MySqlConnector;

const string Key="FacultyIntegrationTest", Expected="cdtn_faculty_test_20261101155931", Password="Deadline5I2!2026";
var repo=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","..","..","..",".."));
var apiProject=Path.Combine(repo,"CDTN.API","CDTN.API.csproj");
var config=new ConfigurationBuilder().SetBasePath(Path.Combine(repo,"CDTN.API"))
    .AddJsonFile("appsettings.json").AddJsonFile("appsettings.Development.json",true)
    .AddUserSecrets(Assembly.GetExecutingAssembly(),false).Build();
var raw=config.GetConnectionString(Key)??throw new Exception("Missing FacultyIntegrationTest");
var cs=new MySqlConnectionStringBuilder(raw);
if(!string.Equals(cs.Database,Expected,StringComparison.OrdinalIgnoreCase))throw new Exception("Wrong configured database");
await using(var c=new MySqlConnection(cs.ConnectionString)){await c.OpenAsync();await using var q=c.CreateCommand();q.CommandText="SELECT DATABASE()";var selected=Convert.ToString(await q.ExecuteScalarAsync());if(!string.Equals(selected,Expected,StringComparison.OrdinalIgnoreCase)||string.Equals(selected,"cdtn",StringComparison.OrdinalIgnoreCase))throw new Exception("SELECT DATABASE() safety check failed");Console.WriteLine("DATABASE_VERIFIED="+selected);}
var options=new DbContextOptionsBuilder<AppDbContext>().UseMySql(cs.ConnectionString,DbSetup.ServerVersion).UseSnakeCaseNamingConvention().Options;
await using(var check=new AppDbContext(options))
{
    if((await check.Database.GetPendingMigrationsAsync()).Any())throw new Exception("Pending migrations");
    if(await check.TopicAssignments.AnyAsync(a=>a.ReservationExpiresAt!=null&&a.ReservationExpiresAt<=DateTime.UtcNow&&a.UnassignedAt==null&&a.ProgressStatus==ProgressStatus.NotStarted))
        throw new Exception("Existing due assignment detected; refusing to process unrelated test data");
}
var proposal5Before=await Proposal5(options);Console.WriteLine("PROPOSAL_5_BEFORE="+proposal5Before);
var fixture=await Seed(options);Console.WriteLine("FIXTURE_PREFIX="+fixture.Prefix);
Console.WriteLine("FIXTURE_IDS="+string.Join(';',fixture.Cases.Select(c=>$"{c.Code}:class={c.ClassId},group={c.GroupId},topic={c.TopicId},assignment={c.AssignmentId},request={c.RequestId},competing={c.CompetingRequestId},invitation={c.InvitationId}")));
var port=FreePort();using var api=StartApi(apiProject,port);
try
{
    using var http=new HttpClient{BaseAddress=new Uri($"http://127.0.0.1:{port}")};await Wait(http,api);
    var tokenService=new TokenService(Options.Create(config.GetSection("Jwt").Get<JwtOptions>()!));
    var allTokens=await Tokens(options,tokenService,fixture.Cases.SelectMany(c=>new[]{c.LeaderUsername,c.InviteeUsername}).Append(fixture.Main).Append(fixture.Admin));
    var main=allTokens[fixture.Main];
    var admin=allTokens[fixture.Admin];
    var tokens=new Dictionary<int,string>();
    foreach(var c in fixture.Cases)tokens[c.Id]=allTokens[c.LeaderUsername];
    var inviteTokens=new Dictionary<int,string>();
    foreach(var c in fixture.Cases)inviteTokens[c.Id]=allTokens[c.InviteeUsername];

    var wait=fixture["WAIT"];
    await Due(options,wait.AssignmentId);
    var current=await Send(http,HttpMethod.Get,$"/api/student/classes/{wait.ClassId}/my-group",tokens[wait.Id],null,200);
    var currentData=current.RootElement.GetProperty("data");
    if(currentData.GetProperty("canStart").GetBoolean()||!currentData.GetProperty("isReservationExpired").GetBoolean())throw new Exception("Waiting DTO deadline flags invalid");
    var waitStart=await Post(http,tokens[wait.Id],$"/api/student/classes/{wait.ClassId}/my-group/start");Require(waitStart,409,"RESERVATION_EXPIRED");
    var waitAccept=await Post(http,inviteTokens[wait.Id],$"/api/student/invitations/{wait.InvitationId}/accept");Require(waitAccept,409,"RESERVATION_EXPIRED");
    var waitApprove=await Post(http,main,$"/api/lecturer/requests/{wait.CompetingRequestId}/approve",new{topic=(object?)null,reviewNote="before worker"});
    if(waitApprove.Status!=409)throw new Exception("Competing approval was not blocked before worker");
    await AssertRequest(options,wait.CompetingRequestId,RequestStatus.Pending);
    var processed=await Process(options);if(processed!=1)throw new Exception($"Expected one waiting assignment, got {processed}");
    var retry=await Post(http,main,$"/api/lecturer/requests/{wait.CompetingRequestId}/approve",new{topic=(object?)null,reviewNote="after worker"});
    if(retry.Status!=200)throw new Exception($"Approval retry failed {retry.Status}/{retry.Code}");
    await VerifyOneActive(options,wait.TopicId);
    Console.WriteLine($"WAITING_WINDOW=start:{Fmt(waitStart)};accept:{Fmt(waitAccept)};approve-before:{Fmt(waitApprove)};processor:{processed};approve-after:{Fmt(retry)};PASS");

    var startBefore=fixture["START_BEFORE"];var sb=await Post(http,tokens[startBefore.Id],$"/api/student/classes/{startBefore.ClassId}/my-group/start");if(sb.Status!=200)throw new Exception("Start before deadline failed");Console.WriteLine("START_BEFORE_DEADLINE="+Fmt(sb)+";PASS");
    var acceptBefore=fixture["ACCEPT_BEFORE"];var ab=await Post(http,inviteTokens[acceptBefore.Id],$"/api/student/invitations/{acceptBefore.InvitationId}/accept");if(ab.Status!=200)throw new Exception("Accept before deadline failed");Console.WriteLine("ACCEPT_BEFORE_DEADLINE="+Fmt(ab)+";PASS");

    var twice=fixture["DOUBLE_WORKER"];await Due(options,twice.AssignmentId);var doubleResult=await Task.WhenAll(Process(options),Process(options));await VerifyExpiredOnce(options,twice);if(doubleResult.Sum()!=1)throw new Exception("Two processors did not process exactly once");Console.WriteLine("DOUBLE_PROCESSOR="+string.Join(',',doubleResult)+";PASS");

    var ps=fixture["RACE_START"];await Due(options,ps.AssignmentId);var ps1=Process(options);var ps2=Post(http,tokens[ps.Id],$"/api/student/classes/{ps.ClassId}/my-group/start");await Task.WhenAll(ps1,ps2);await VerifyExpiredOnce(options,ps);Console.WriteLine($"PROCESSOR_VS_START=processor:{ps1.Result};api:{Fmt(ps2.Result)};order=concurrent-at-deadline;PASS");
    var pa=fixture["RACE_ACCEPT"];await Due(options,pa.AssignmentId);var pa1=Process(options);var pa2=Post(http,inviteTokens[pa.Id],$"/api/student/invitations/{pa.InvitationId}/accept");await Task.WhenAll(pa1,pa2);await VerifyExpiredOnce(options,pa);Console.WriteLine($"PROCESSOR_VS_ACCEPT=processor:{pa1.Result};api:{Fmt(pa2.Result)};order=concurrent-at-deadline;PASS");
    var pp=fixture["RACE_APPROVE"];await Due(options,pp.AssignmentId);var pp1=Process(options);var pp2=Post(http,main,$"/api/lecturer/requests/{pp.CompetingRequestId}/approve",new{topic=(object?)null,reviewNote="race"});await Task.WhenAll(pp1,pp2);await VerifyAtMostOne(options,pp.TopicId);Console.WriteLine($"PROCESSOR_VS_APPROVE=processor:{pp1.Result};api:{Fmt(pp2.Result)};order=concurrent-at-deadline;PASS");
    var pm=fixture["RACE_MANUAL"];await Due(options,pm.AssignmentId);var pm1=Process(options);var pm2=Post(http,main,$"/api/lecturer/student-groups/{pm.GroupId}/unassign",new{reason="manual at deadline"});await Task.WhenAll(pm1,pm2);await VerifyExpiredOnce(options,pm);Console.WriteLine($"PROCESSOR_VS_MANUAL=processor:{pm1.Result};api:{Fmt(pm2.Result)};releaseType=EXPIRED;PASS");
    var pc=fixture["RACE_CLOSE"];await Due(options,pc.AssignmentId);var pc1=Process(options);var pc2=Post(http,admin,$"/api/admin/classes/{pc.ClassId}/close",new{});await Task.WhenAll(pc1,pc2);await VerifyExpiredOnce(options,pc);await AssertClass(options,pc.ClassId,ClassStatus.Closed);Console.WriteLine($"PROCESSOR_VS_CLOSE=processor:{pc1.Result};api:{Fmt(pc2.Result)};deadline-processed-after/before-close;PASS");

    var legacy=fixture["LEGACY_CLOSED"];var closeLegacy=await Post(http,admin,$"/api/admin/classes/{legacy.ClassId}/close",new{});if(closeLegacy.Status!=200)throw new Exception("Close legacy class failed");var legacyProcessed=await Process(options);await AssertActive(options,legacy.AssignmentId);Console.WriteLine($"CLOSED_LEGACY_NULL=close:{Fmt(closeLegacy)};processor:{legacyProcessed};assignment-active;PASS");
    var closedDue=fixture["CLOSED_DUE"];var closeDue=await Post(http,admin,$"/api/admin/classes/{closedDue.ClassId}/close",new{});if(closeDue.Status!=200)throw new Exception("Close due class failed");await Due(options,closedDue.AssignmentId);var closedDueProcessed=await Process(options);if(closedDueProcessed!=1)throw new Exception("Closed due assignment was not processed");await VerifyExpiredOnce(options,closedDue);Console.WriteLine($"CLOSED_THEN_EXPIRE=close:{Fmt(closeDue)};processor:{closedDueProcessed};order=close-before-processor;PASS");

    var proposal=fixture["PROPOSAL_EXPIRED"];await Due(options,proposal.AssignmentId);if(await Process(options)!=1)throw new Exception("Proposal expiration not processed");await VerifyProposalExpired(options,proposal);var history=await Send(http,HttpMethod.Get,$"/api/student/classes/{proposal.ClassId}/requests/{proposal.RequestId}",tokens[proposal.Id],null,200);var releaseType=history.RootElement.GetProperty("data").GetProperty("assignmentReleaseType").GetString();if(releaseType!="EXPIRED")throw new Exception("Student history release type is not EXPIRED");Console.WriteLine("PROPOSAL_EXPIRED=processor:1;topic:HIDDEN/LOCKED;request:APPROVED;history:EXPIRED;PASS");

    var after=await Proposal5(options);if(after!=proposal5Before)throw new Exception("Proposal ID 5 changed");Console.WriteLine("PROPOSAL_5_AFTER="+after);
}
finally{if(!api.HasExited)api.Kill(true);await api.WaitForExitAsync();}
Console.WriteLine("RESERVATION_DEADLINE_5I2_API_MYSQL=PASS");

static async Task<int> Process(DbContextOptions<AppDbContext> o){await using var db=new AppDbContext(o);return await new ReservationExpirationProcessor(db,TimeProvider.System).ProcessDueBatchAsync(100);}
static async Task Due(DbContextOptions<AppDbContext> o,int id){await using var db=new AppDbContext(o);var a=await db.TopicAssignments.FindAsync(id)??throw new Exception("assignment missing");a.ReservationExpiresAt=DateTime.UtcNow.AddSeconds(-1);await db.SaveChangesAsync();}
static async Task VerifyExpiredOnce(DbContextOptions<AppDbContext> o,CaseFixture f){await using var db=new AppDbContext(o);var a=await db.TopicAssignments.SingleAsync(x=>x.Id==f.AssignmentId);if(a.UnassignedAt is null||a.ActiveTopicKey is not null||a.ActiveGroupKey is not null)throw new Exception(f.Code+" not released");if((await db.TopicRequests.FindAsync(f.RequestId))?.Status!=RequestStatus.Approved)throw new Exception(f.Code+" approved request changed");if(await db.AuditLogs.CountAsync(x=>x.EntityType=="TopicAssignment"&&x.EntityId==a.Id.ToString()&&x.Action=="TOPIC_RESERVATION_EXPIRED")!=1)throw new Exception(f.Code+" audit count invalid");if((await db.StudentGroupInvitations.FindAsync(f.InvitationId))?.Status!=InvitationStatus.Cancelled)throw new Exception(f.Code+" pending invitation not cancelled");var members=await db.StudentGroupMembers.Where(x=>x.GroupId==f.GroupId).ToListAsync();if(members.Any(x=>x.LeftAt==null||x.ActiveStudentKey!=null))throw new Exception(f.Code+" membership not ended");var expected=members.Select(x=>x.StudentId).Distinct().Count();if(await db.Notifications.CountAsync(x=>x.Type=="TOPIC_RESERVATION_EXPIRED"&&members.Select(m=>m.StudentId).Contains(x.UserId)&&x.CreatedAt>=f.CreatedAt)!=expected)throw new Exception(f.Code+" notification count invalid");}
static async Task VerifyProposalExpired(DbContextOptions<AppDbContext> o,CaseFixture f){await VerifyExpiredOnce(o,f);await using var db=new AppDbContext(o);var t=await db.Topics.FindAsync(f.TopicId)??throw new Exception("topic missing");var r=await db.TopicRequests.FindAsync(f.RequestId)??throw new Exception("request missing");if(t.Status!=TopicStatus.Hidden||t.RegistrationStatus!=TopicRegistrationStatus.Locked||r.Status!=RequestStatus.Approved)throw new Exception("proposal expiration state invalid");}
static async Task VerifyOneActive(DbContextOptions<AppDbContext> o,int topicId){await using var db=new AppDbContext(o);if(await db.TopicAssignments.CountAsync(x=>x.TopicId==topicId&&x.UnassignedAt==null)!=1)throw new Exception("Topic does not have exactly one active assignment");}
static async Task VerifyAtMostOne(DbContextOptions<AppDbContext> o,int topicId){await using var db=new AppDbContext(o);if(await db.TopicAssignments.CountAsync(x=>x.TopicId==topicId&&x.UnassignedAt==null)>1)throw new Exception("Topic has duplicate active assignments");}
static async Task AssertRequest(DbContextOptions<AppDbContext> o,int id,RequestStatus s){await using var db=new AppDbContext(o);if((await db.TopicRequests.FindAsync(id))?.Status!=s)throw new Exception("Request status mismatch");}
static async Task AssertClass(DbContextOptions<AppDbContext> o,int id,ClassStatus s){await using var db=new AppDbContext(o);if((await db.TopicClasses.FindAsync(id))?.Status!=s)throw new Exception("Class status mismatch");}
static async Task AssertActive(DbContextOptions<AppDbContext> o,int id){await using var db=new AppDbContext(o);if((await db.TopicAssignments.FindAsync(id))?.UnassignedAt!=null)throw new Exception("Legacy assignment changed");}
static string Fmt((int Status,string? Code)x)=>$"{x.Status}/{x.Code??"OK"}";
static void Require((int Status,string? Code)x,int s,string c){if(x.Status!=s||x.Code!=c)throw new Exception($"Expected {s}/{c}, got {Fmt(x)}");}
static async Task<string> Proposal5(DbContextOptions<AppDbContext> o){await using var db=new AppDbContext(o);return JsonSerializer.Serialize(await db.TopicRequests.AsNoTracking().Where(x=>x.Id==5).Select(x=>new{x.Id,x.Status,x.TopicId,x.StudentGroupId,x.UpdatedAt}).SingleOrDefaultAsync());}

static async Task<Fixture> Seed(DbContextOptions<AppDbContext> o)
{
    await using var db=new AppDbContext(o);var now=DateTime.UtcNow;var prefix="it5i2"+now.ToString("yyyyMMddHHmmssfff");var hash=new BCryptPasswordHasher(4);var faculty=await db.Faculties.Select(x=>x.Id).FirstAsync();
    User U(string n,UserRole r)=>new(){Username=prefix+n,PasswordHash=hash.Hash(Password),FullName=prefix+n,Role=r,FacultyId=faculty,IsActive=true,MustChangePassword=false,PasswordChangedAt=now};
    var admin=U("admin",UserRole.Admin);var main=U("main",UserRole.Lecturer);db.Users.AddRange(admin,main);await db.SaveChangesAsync();db.Lecturers.Add(new Lecturer{UserId=main.Id,LecturerCode=prefix+"L"});await db.SaveChangesAsync();
    var cases=new List<CaseFixture>();var codes=new[]{"WAIT","START_BEFORE","ACCEPT_BEFORE","DOUBLE_WORKER","RACE_START","RACE_ACCEPT","RACE_APPROVE","RACE_MANUAL","RACE_CLOSE","LEGACY_CLOSED","PROPOSAL_EXPIRED","CLOSED_DUE"};
    for(var i=0;i<codes.Length;i++)
    {
        var leader=U("leader"+i,UserRole.Student);var member=U("member"+i,UserRole.Student);var invitee=U("invitee"+i,UserRole.Student);var competitor=U("competitor"+i,UserRole.Student);db.Users.AddRange(leader,member,invitee,competitor);await db.SaveChangesAsync();foreach(var u in new[]{leader,member,invitee,competitor})db.Students.Add(new Student{UserId=u.Id,StudentCode=(prefix+u.Id).ToUpperInvariant()});await db.SaveChangesAsync();
        var cls=new TopicClass{Code=(prefix+"C"+i).ToUpperInvariant(),Name=prefix+" class "+i,Semester="1",AcademicYear="2026",FacultyId=faculty,MainLecturerId=main.Id,CreatedById=admin.Id,Status=ClassStatus.Open,RegistrationStart=now.AddDays(-1),RegistrationEnd=now.AddDays(1),MinGroupSize=2,MaxGroupSize=3,ApprovalPolicy=ApprovalPolicy.MainLecturerOnly,ReservationDurationHours=1};db.TopicClasses.Add(cls);await db.SaveChangesAsync();
        foreach(var u in new[]{leader,member,invitee,competitor})db.ClassStudents.Add(new ClassStudent{ClassId=cls.Id,StudentId=u.Id,AddedById=admin.Id,AddedAt=now});
        var lg=new LecturerGroup{ClassId=cls.Id,Name=prefix+" LG "+i,CreatedById=main.Id};db.LecturerGroups.Add(lg);await db.SaveChangesAsync();db.LecturerGroupMembers.Add(new LecturerGroupMember{GroupId=lg.Id,LecturerId=main.Id,Role=LecturerGroupRole.Leader,AssignedById=main.Id,AssignedAt=now});
        var source=codes[i]=="PROPOSAL_EXPIRED"?TopicSource.Proposal:TopicSource.Lecturer;var topic=new Topic{ClassId=cls.Id,LecturerGroupId=lg.Id,Code=(prefix+"T"+i).ToUpperInvariant(),Title=prefix+" topic "+i,Description="deadline",Objective="deadline",SupervisorLecturerId=main.Id,MaxMember=3,RegistrationStart=now.AddDays(-1),RegistrationEnd=now.AddDays(1),RegistrationStatus=TopicRegistrationStatus.Open,Status=TopicStatus.Published,Source=source,CreatedById=main.Id};db.Topics.Add(topic);await db.SaveChangesAsync();
        var group=new StudentGroup{ClassId=cls.Id,Name=prefix+" group "+i,LeaderStudentId=leader.Id};db.StudentGroups.Add(group);await db.SaveChangesAsync();db.StudentGroupMembers.AddRange(new StudentGroupMember{GroupId=group.Id,ClassId=cls.Id,StudentId=leader.Id,JoinedAt=now},new StudentGroupMember{GroupId=group.Id,ClassId=cls.Id,StudentId=member.Id,JoinedAt=now});
        var request=new TopicRequest{ClassId=cls.Id,StudentGroupId=group.Id,LecturerGroupId=lg.Id,TopicId=topic.Id,Type=source==TopicSource.Proposal?RequestType.Proposal:RequestType.Register,SubmittedById=leader.Id,Status=RequestStatus.Approved,ReviewedById=main.Id,ClosedAt=now,ProposedTitle=source==TopicSource.Proposal?"proposal":null,ProposedDescription=source==TopicSource.Proposal?"proposal":null,ProposedObjective=source==TopicSource.Proposal?"proposal":null};db.TopicRequests.Add(request);await db.SaveChangesAsync();
        var assignment=new TopicAssignment{ClassId=cls.Id,TopicId=topic.Id,StudentGroupId=group.Id,RequestId=request.Id,AssignedById=main.Id,AssignedAt=now,ReservationExpiresAt=codes[i]=="LEGACY_CLOSED"?null:now.AddHours(1),ProgressStatus=ProgressStatus.NotStarted};db.TopicAssignments.Add(assignment);
        var invitation=new StudentGroupInvitation{ClassId=cls.Id,GroupId=group.Id,InvitedStudentId=invitee.Id,InvitedById=leader.Id,Status=InvitationStatus.Pending};db.StudentGroupInvitations.Add(invitation);
        var competing=new TopicRequest{ClassId=cls.Id,StudentGroupId=null,LecturerGroupId=lg.Id,TopicId=topic.Id,Type=RequestType.Register,SubmittedById=competitor.Id,Status=RequestStatus.Pending,StudentNote="deadline competitor"};db.TopicRequests.Add(competing);await db.SaveChangesAsync();
        cases.Add(new CaseFixture(i,codes[i],now,cls.Id,lg.Id,topic.Id,group.Id,assignment.Id,request.Id,competing.Id,invitation.Id,leader.Username,invitee.Username));
    }
    return new Fixture(prefix,admin.Username,main.Username,cases);
}

static async Task<Dictionary<string,string>> Tokens(DbContextOptions<AppDbContext> o,TokenService service,IEnumerable<string> names){await using var db=new AppDbContext(o);var wanted=names.Distinct().ToArray();var users=await db.Users.AsNoTracking().Where(u=>wanted.Contains(u.Username)).ToListAsync();if(users.Count!=wanted.Length)throw new Exception("Token fixture user missing");return users.ToDictionary(u=>u.Username,u=>service.CreateAccessToken(u,DateTime.UtcNow).Token);}
static async Task<(int Status,string? Code)> Post(HttpClient h,string token,string path,object? body=null){using var q=new HttpRequestMessage(HttpMethod.Post,path);q.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);if(body is not null)q.Content=JsonContent.Create(body);using var r=await h.SendAsync(q);var text=await r.Content.ReadAsStringAsync();string? code=null;if(text.Length>0){using var j=JsonDocument.Parse(text);if(j.RootElement.TryGetProperty("code",out var c))code=c.GetString();}return((int)r.StatusCode,code);}
static async Task<JsonDocument> Send(HttpClient h,HttpMethod method,string path,string? token,object? body,int status){using var q=new HttpRequestMessage(method,path);if(token is not null)q.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);if(body is not null)q.Content=JsonContent.Create(body);using var r=await h.SendAsync(q);var text=await r.Content.ReadAsStringAsync();if((int)r.StatusCode!=status)throw new Exception($"{method} {path}: {(int)r.StatusCode} {text}");return JsonDocument.Parse(text);}
static System.Diagnostics.Process StartApi(string project,int port){var s=new ProcessStartInfo("dotnet"){WorkingDirectory=Path.GetDirectoryName(project)!,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true};foreach(var a in new[]{"run","--no-build","--project",project,"--no-launch-profile"})s.ArgumentList.Add(a);s.Environment["ASPNETCORE_ENVIRONMENT"]="Development";s.Environment["ASPNETCORE_URLS"]=$"http://127.0.0.1:{port}";s.Environment["CDTN_CONNECTION_STRING_NAME"]=Key;var p=System.Diagnostics.Process.Start(s)!;p.BeginOutputReadLine();p.BeginErrorReadLine();return p;}
static async Task Wait(HttpClient h,System.Diagnostics.Process p){for(var i=0;i<120;i++){if(p.HasExited)throw new Exception("API exited");try{using var r=await h.GetAsync("/api/topic-periods");if((int)r.StatusCode==410)return;}catch(HttpRequestException){}await Task.Delay(250);}throw new TimeoutException();}
static int FreePort(){var l=new TcpListener(System.Net.IPAddress.Loopback,0);l.Start();var p=((System.Net.IPEndPoint)l.LocalEndpoint).Port;l.Stop();return p;}
file sealed record Fixture(string Prefix,string Admin,string Main,List<CaseFixture> Cases){public CaseFixture this[string code]=>Cases.Single(x=>x.Code==code);}
file sealed record CaseFixture(int Id,string Code,DateTime CreatedAt,int ClassId,int LecturerGroupId,int TopicId,int GroupId,int AssignmentId,int RequestId,int CompetingRequestId,int InvitationId,string LeaderUsername,string InviteeUsername);
