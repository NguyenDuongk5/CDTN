using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using CDTN.DAL;
using CDTN.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MySqlConnector;

const string expected = "cdtn_faculty_test_20261101155931";
var password = Environment.GetEnvironmentVariable("CDTN_DEMO_PASSWORD") ?? throw new InvalidOperationException("CDTN_DEMO_PASSWORD required.");
var raw = new ConfigurationBuilder().AddUserSecrets(Assembly.GetExecutingAssembly(), false).Build()
    .GetConnectionString("FacultyIntegrationTest") ?? throw new InvalidOperationException("Missing test connection.");
var cs = new MySqlConnectionStringBuilder(raw);
if (!string.Equals(cs.Database, expected, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Wrong configured database.");
await using (var c = new MySqlConnection(cs.ConnectionString)) {
    await c.OpenAsync(); await using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT DATABASE()";
    var selected = Convert.ToString(await cmd.ExecuteScalarAsync());
    if (!string.Equals(selected, expected, StringComparison.OrdinalIgnoreCase) || selected == "cdtn") throw new InvalidOperationException("Database safety check failed.");
    Console.WriteLine($"DATABASE_VERIFIED={selected}");
}
var options = new DbContextOptionsBuilder<AppDbContext>().UseMySql(cs.ConnectionString, DbSetup.ServerVersion).UseSnakeCaseNamingConvention().Options;
var code = $"NOTIFY-5J1-{DateTime.UtcNow:yyyyMMddHHmmssfff}"; object? proposalBefore; int ownerNoticeId;
await using (var db = new AppDbContext(options)) {
    proposalBefore = await Proposal5(db); Console.WriteLine("PROPOSAL_5_BEFORE=" + JsonSerializer.Serialize(proposalBefore));
    var owner = await db.Users.Where(x => x.Username == "demo_sv01").Select(x => x.Id).SingleAsync();
    var other = await db.Users.Where(x => x.Username == "demo_sv08").Select(x => x.Id).SingleAsync();
    var now = DateTime.UtcNow;
    var rows = new[] { N(owner,"TOPIC_RESERVATION_EXPIRING",now.AddSeconds(-4),false), N(owner,"TOPIC_RESERVATION_EXPIRED",now.AddSeconds(-3),false), N(owner,"REQUEST_APPROVED",now.AddSeconds(-2),true), N(owner,"PROGRESS_UPDATED",now.AddSeconds(-1),false), N(other,"TOPIC_RESERVATION_EXPIRING",now,false) };
    db.Notifications.AddRange(rows); await db.SaveChangesAsync(); ownerNoticeId = rows[0].Id;
    Console.WriteLine($"FIXTURE={code};OWNER_NOTIFICATION={ownerNoticeId}");
}
using var http = new HttpClient { BaseAddress = new Uri(Environment.GetEnvironmentVariable("API_BASE_URL") ?? "http://127.0.0.1:5201") };
var ownerToken = await Login("demo_sv01"); var otherToken = await Login("demo_sv08");
var page = (await Get(ownerToken,"/api/notifications?page=1&pageSize=2&isRead=false")).GetProperty("data");
if (page.GetProperty("items").GetArrayLength()!=2 || page.GetProperty("pageSize").GetInt32()!=2) throw new InvalidOperationException("Pagination invalid.");
var ids=page.GetProperty("items").EnumerateArray().Select(x=>x.GetProperty("id").GetInt32()).ToArray();
if(ids[0]<=ids[1]) throw new InvalidOperationException("Stable newest order invalid.");
Console.WriteLine($"LIST_UNREAD_STATUS=200;PAGE_ITEMS=2;TOTAL={page.GetProperty("total").GetInt32()}");
var before=(await Get(ownerToken,"/api/notifications/unread-count")).GetProperty("data").GetProperty("count").GetInt32();
var first=(await Post(ownerToken,$"/api/notifications/{ownerNoticeId}/read")).GetProperty("data").GetProperty("readAt").GetDateTime();
var second=(await Post(ownerToken,$"/api/notifications/{ownerNoticeId}/read")).GetProperty("data").GetProperty("readAt").GetDateTime();
var after=(await Get(ownerToken,"/api/notifications/unread-count")).GetProperty("data").GetProperty("count").GetInt32();
Console.WriteLine($"IDEMPOTENCY_VALUES=READ_AT_FIRST:{first:O};READ_AT_SECOND:{second:O};UNREAD:{before}->{after}");
if(first!=second || after!=before-1) throw new InvalidOperationException("Idempotency/count invalid.");
Console.WriteLine($"MARK_READ_STATUS=200,200;UNREAD={before}->{after};READ_AT_STABLE=true");
var readPage=(await Get(ownerToken,"/api/notifications?page=1&pageSize=100&isRead=true")).GetProperty("data");
if(readPage.GetProperty("items").EnumerateArray().Any(x=>!x.GetProperty("isRead").GetBoolean())) throw new InvalidOperationException("Read filter leaked unread rows.");
var otherPage=(await Get(otherToken,"/api/notifications?page=1&pageSize=100")).GetProperty("data");
if(otherPage.GetProperty("items").EnumerateArray().Any(x=>x.GetProperty("id").GetInt32()==ownerNoticeId)) throw new InvalidOperationException("Cross-account list leaked owner notification.");
Console.WriteLine("LIST_READ_FILTER_STATUS=200;CROSS_ACCOUNT_LIST_HIDDEN=true");
using var cross = new HttpRequestMessage(HttpMethod.Post,$"/api/notifications/{ownerNoticeId}/read"); cross.Headers.Authorization=new("Bearer",otherToken);
var crossResponse=await http.SendAsync(cross); var crossBody=await crossResponse.Content.ReadFromJsonAsync<JsonElement>();
if(crossResponse.StatusCode!=HttpStatusCode.NotFound || crossBody.GetProperty("code").GetString()!="NOT_FOUND") throw new InvalidOperationException("Cross-account protection invalid.");
Console.WriteLine("CROSS_ACCOUNT_MARK_STATUS=404;CODE=NOT_FOUND");
await using(var db=new AppDbContext(options)) {
    var fixture=await db.Notifications.AsNoTracking().Where(x=>x.Title==code).ToListAsync(); if(fixture.Count!=5||fixture.Count(x=>x.IsRead)!=2) throw new InvalidOperationException("MySQL reconciliation failed.");
    var proposalAfter=await Proposal5(db); Console.WriteLine("PROPOSAL_5_AFTER="+JsonSerializer.Serialize(proposalAfter));
    if(JsonSerializer.Serialize(proposalBefore)!=JsonSerializer.Serialize(proposalAfter)) throw new InvalidOperationException("Proposal 5 changed.");
}
Console.WriteLine("NOTIFICATION_API_INTEGRATION=PASS");

Notification N(int uid,string type,DateTime created,bool read)=>new(){UserId=uid,Type=type,Title=code,Content=$"Fixture {type}",Link="/student/classes",CreatedAt=created,IsRead=read,ReadAt=read?created.AddMilliseconds(1):null};
async Task<string> Login(string username){var r=await http.PostAsJsonAsync("/api/auth/login",new{username,password});r.EnsureSuccessStatusCode();return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("accessToken").GetString()!;}
async Task<JsonElement> Get(string token,string path){using var q=new HttpRequestMessage(HttpMethod.Get,path);q.Headers.Authorization=new("Bearer",token);var r=await http.SendAsync(q);r.EnsureSuccessStatusCode();return await r.Content.ReadFromJsonAsync<JsonElement>();}
async Task<JsonElement> Post(string token,string path){using var q=new HttpRequestMessage(HttpMethod.Post,path);q.Headers.Authorization=new("Bearer",token);var r=await http.SendAsync(q);r.EnsureSuccessStatusCode();return await r.Content.ReadFromJsonAsync<JsonElement>();}
static async Task<object?> Proposal5(AppDbContext db)=>await db.TopicRequests.AsNoTracking().Where(x=>x.Id==5).Select(x=>new{x.Id,x.Status,x.TopicId,x.StudentGroupId,x.UpdatedAt}).SingleOrDefaultAsync();
