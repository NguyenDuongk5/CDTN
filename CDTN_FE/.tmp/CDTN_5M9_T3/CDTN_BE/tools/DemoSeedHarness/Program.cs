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

const string connectionKey = "FacultyIntegrationTest";
const string demoPassword = "Demo@2026";
var expectedUsers = new[]
{
    "demo_gv_chinh", "demo_gv_truong_nhom", "demo_gv_ho_tro", "demo_gv_ngoai_pham_vi",
    "demo_sv01", "demo_sv02", "demo_sv03", "demo_sv04", "demo_sv05",
    "demo_sv06", "demo_sv07", "demo_sv08", "demo_sv09", "demo_sv10"
};

var repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
var apiProject = Path.Combine(repo, "CDTN.API", "CDTN.API.csproj");
var config = new ConfigurationBuilder().AddUserSecrets(Assembly.GetExecutingAssembly(), optional: false).Build();
var raw = config.GetConnectionString(connectionKey)
          ?? throw new InvalidOperationException($"Thiếu ConnectionStrings:{connectionKey} trong User Secrets.");
var builder = new MySqlConnectionStringBuilder(raw);
if (string.IsNullOrWhiteSpace(builder.Database) || builder.Database.Equals("cdtn", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("Database đích trống hoặc là database gốc cdtn. Đã dừng trước khi ghi.");

await using var connection = new MySqlConnection(builder.ConnectionString);
await connection.OpenAsync();
var selected = Convert.ToString(await ScalarAsync(connection, "SELECT DATABASE()"));
if (!string.Equals(selected, builder.Database, StringComparison.OrdinalIgnoreCase)
    || string.Equals(selected, "cdtn", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("SELECT DATABASE() không khớp database test. Đã dừng trước khi ghi.");
Console.WriteLine($"DATABASE_VERIFIED={selected}");

var options = new DbContextOptionsBuilder<AppDbContext>()
    .UseMySql(builder.ConnectionString, ServerVersion.AutoDetect(builder.ConnectionString))
    .UseSnakeCaseNamingConvention().Options;

await using (var db = new AppDbContext(options))
{
    var applied = (await db.Database.GetAppliedMigrationsAsync()).ToList();
    var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
    Console.WriteLine($"MIGRATIONS_APPLIED={applied.Count}; LATEST={applied.LastOrDefault() ?? "NONE"}");
    Console.WriteLine($"PRECHECK_COUNTS=users:{await db.Users.CountAsync()},classes:{await db.TopicClasses.CountAsync()},topics:{await db.Topics.CountAsync()},requests:{await db.TopicRequests.CountAsync()},assignments:{await db.TopicAssignments.CountAsync()}");
    if (pending.Count != 0)
    {
        if (!args.Contains("--apply-topic4a", StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Database test còn migration chưa áp dụng: " + string.Join(", ", pending));
        if (!pending.SequenceEqual(new[] { "20261105175837_AddTopicDetails" }))
            throw new InvalidOperationException("Từ chối migrate vì danh sách pending không đúng duy nhất AddTopicDetails: " + string.Join(", ", pending));
        await db.Database.MigrateAsync();
        Console.WriteLine("MIGRATION_APPLIED=20261105175837_AddTopicDetails");
    }
}

var topic4AColumns = Convert.ToInt32(await ScalarAsync(connection,
    "SELECT COUNT(*) FROM information_schema.columns WHERE table_schema = DATABASE() AND table_name = 'topics' AND column_name IN ('code','objective','supervisor_lecturer_id','max_member','registration_start','registration_end','registration_status')"));
Console.WriteLine($"TOPIC_4A_COLUMNS_PRESENT={topic4AColumns}/7 (legacy demo topics are never auto-completed)");

await using (var db = new AppDbContext(options))
{
    var existing = await db.Users.CountAsync(u => expectedUsers.Contains(u.Username));
    if (existing == 0)
    {
        await SeedAsync(db);
        Console.WriteLine("SEED_RESULT=CREATED");
    }
    else
    {
        var conflicts = await ValidateExistingAsync(db);
        if (conflicts.Count != 0)
            throw new InvalidOperationException("Dữ liệu demo đã tồn tại nhưng bị thay đổi; không ghi đè. Xung đột: " + string.Join(" | ", conflicts));
        Console.WriteLine("SEED_RESULT=ALREADY_VALID_NO_CHANGES");
    }
    var demoTopics = await db.Topics.Where(t => t.Title.StartsWith("[DEMO]"))
        .Select(t => new { t.Code, t.Objective, t.SupervisorLecturerId, t.MaxMember, t.RegistrationStart, t.RegistrationEnd, t.RegistrationStatus })
        .ToListAsync();
    var autoCompleted = demoTopics.Count(t => t.Code is not null || t.Objective is not null || t.SupervisorLecturerId is not null
                                          || t.MaxMember is not null || t.RegistrationStart is not null
                                          || t.RegistrationEnd is not null || t.RegistrationStatus is not null);
    Console.WriteLine($"POSTCHECK_COUNTS=users:{await db.Users.CountAsync()},classes:{await db.TopicClasses.CountAsync()},topics:{await db.Topics.CountAsync()},requests:{await db.TopicRequests.CountAsync()},assignments:{await db.TopicAssignments.CountAsync()}");
    Console.WriteLine($"LEGACY_DEMO_TOPICS={demoTopics.Count}; AUTO_COMPLETED={autoCompleted}");
}

await VerifyApiAsync();
Console.WriteLine("DEMO_SEED_AND_API_CHECK=PASS");

async Task SeedAsync(AppDbContext db)
{
    if (await db.Faculties.AnyAsync(f => f.Code == "DEMO-CNTT" || f.Code == "DEMO-KTPM")
        || await db.TopicClasses.AnyAsync(c => c.Code == "DEMO-CDTN-OPEN" || c.Code == "DEMO-CDTN-CLOSED"))
        throw new InvalidOperationException("Có một phần dữ liệu định danh demo nhưng thiếu tài khoản demo; không tự hợp nhất hoặc ghi đè.");

    var adminId = await db.Users.Where(u => u.Role == UserRole.Admin).OrderBy(u => u.Id).Select(u => (int?)u.Id).FirstOrDefaultAsync()
                  ?? throw new InvalidOperationException("Database test chưa có Admin; seed không tự tạo hoặc thay đổi Admin.");
    var hasher = new BCryptPasswordHasher();
    var now = DateTime.UtcNow;
    await using var tx = await db.Database.BeginTransactionAsync();

    var cntt = new Faculty { Code = "DEMO-CNTT", Name = "[DEMO] Khoa Công nghệ thông tin" };
    var ktpm = new Faculty { Code = "DEMO-KTPM", Name = "[DEMO] Khoa Kỹ thuật phần mềm" };
    db.Faculties.AddRange(cntt, ktpm);
    await db.SaveChangesAsync();

    User NewUser(string username, string name, UserRole role, int facultyId) => new()
    {
        Username = username, FullName = name, Role = role, FacultyId = facultyId,
        PasswordHash = hasher.Hash(demoPassword), IsActive = true, MustChangePassword = false,
        PasswordChangedAt = now
    };

    var gvMain = NewUser("demo_gv_chinh", "[DEMO] Nguyễn Minh Chính", UserRole.Lecturer, cntt.Id);
    var gvLeader = NewUser("demo_gv_truong_nhom", "[DEMO] Trần Thu Hà", UserRole.Lecturer, cntt.Id);
    var gvSupport = NewUser("demo_gv_ho_tro", "[DEMO] Lê Quang Huy", UserRole.Lecturer, ktpm.Id);
    var gvOutside = NewUser("demo_gv_ngoai_pham_vi", "[DEMO] Phạm Lan Anh", UserRole.Lecturer, ktpm.Id);
    var students = Enumerable.Range(1, 10).Select(i => NewUser(
        $"demo_sv{i:00}", $"[DEMO] Sinh viên {i:00}", UserRole.Student, i <= 8 ? cntt.Id : ktpm.Id)).ToArray();
    db.Users.AddRange(new[] { gvMain, gvLeader, gvSupport, gvOutside }.Concat(students));
    await db.SaveChangesAsync();

    db.Lecturers.AddRange(
        new Lecturer { UserId = gvMain.Id, LecturerCode = "DEMO-GV01", Department = "Hệ thống thông tin", AcademicTitle = "Thạc sĩ" },
        new Lecturer { UserId = gvLeader.Id, LecturerCode = "DEMO-GV02", Department = "Công nghệ phần mềm", AcademicTitle = "Tiến sĩ" },
        new Lecturer { UserId = gvSupport.Id, LecturerCode = "DEMO-GV03", Department = "Kỹ thuật phần mềm", AcademicTitle = "Thạc sĩ" },
        new Lecturer { UserId = gvOutside.Id, LecturerCode = "DEMO-GV04", Department = "Kỹ thuật phần mềm", AcademicTitle = "Thạc sĩ" });
    for (var i = 0; i < students.Length; i++)
        db.Students.Add(new Student
        {
            UserId = students[i].Id, StudentCode = $"DEMO-SV{i + 1:00}",
            AdministrativeClass = i < 8 ? "DEMO-20CNTT" : "DEMO-20KTPM",
            Major = i < 8 ? "Công nghệ thông tin" : "Kỹ thuật phần mềm", Cohort = "2023"
        });
    await db.SaveChangesAsync();

    var openClass = new TopicClass
    {
        Code = "DEMO-CDTN-OPEN", Name = "[DEMO] Chuyên đề Web 2026", Semester = "HK1",
        AcademicYear = "2026-2027", Description = "Lớp demo đang mở để thử quyền và nghiệp vụ hiện hành.",
        FacultyId = cntt.Id, MainLecturerId = gvMain.Id, Status = ClassStatus.Open,
        RegistrationStart = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        RegistrationEnd = new DateTime(2027, 12, 31, 23, 59, 59, DateTimeKind.Utc),
        MinGroupSize = 2, MaxGroupSize = 4, AllowProposal = true,
        ApprovalPolicy = ApprovalPolicy.GroupLeader, CreatedById = adminId
    };
    var closedClass = new TopicClass
    {
        Code = "DEMO-CDTN-CLOSED", Name = "[DEMO] Chuyên đề đã đóng", Semester = "HK2",
        AcademicYear = "2025-2026", Description = "Lớp demo đã đóng để thử giới hạn thao tác.",
        FacultyId = ktpm.Id, MainLecturerId = gvOutside.Id, Status = ClassStatus.Closed,
        RegistrationStart = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        RegistrationEnd = new DateTime(2025, 12, 31, 23, 59, 59, DateTimeKind.Utc),
        MinGroupSize = 2, MaxGroupSize = 3, AllowProposal = false,
        ApprovalPolicy = ApprovalPolicy.MainLecturerOnly, ClosedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        CreatedById = adminId
    };
    db.TopicClasses.AddRange(openClass, closedClass);
    await db.SaveChangesAsync();

    var webGroup = new LecturerGroup
    {
        ClassId = openClass.Id, Name = "[DEMO] Web và ứng dụng", Description = "Nhóm phụ trách chủ đề Web.",
        IsActive = true, CreatedById = gvMain.Id
    };
    var softwareGroup = new LecturerGroup
    {
        ClassId = closedClass.Id, Name = "[DEMO] Quy trình phần mềm", Description = "Nhóm của lớp đã đóng.",
        IsActive = true, CreatedById = gvOutside.Id
    };
    db.LecturerGroups.AddRange(webGroup, softwareGroup);
    await db.SaveChangesAsync();
    db.LecturerGroupMembers.AddRange(
        new LecturerGroupMember { GroupId = webGroup.Id, LecturerId = gvLeader.Id, Role = LecturerGroupRole.Leader, AssignedById = gvMain.Id, AssignedAt = now },
        new LecturerGroupMember { GroupId = webGroup.Id, LecturerId = gvSupport.Id, Role = LecturerGroupRole.Support, AssignedById = gvMain.Id, AssignedAt = now },
        new LecturerGroupMember { GroupId = softwareGroup.Id, LecturerId = gvOutside.Id, Role = LecturerGroupRole.Leader, AssignedById = gvOutside.Id, AssignedAt = now },
        new LecturerGroupMember { GroupId = softwareGroup.Id, LecturerId = gvLeader.Id, Role = LecturerGroupRole.Support, AssignedById = gvOutside.Id, AssignedAt = now });

    for (var i = 0; i <= 5; i++)
        db.ClassStudents.Add(new ClassStudent { ClassId = openClass.Id, StudentId = students[i].Id, AddedById = adminId, AddedAt = now });
    db.ClassStudents.Add(new ClassStudent { ClassId = openClass.Id, StudentId = students[6].Id, AddedById = adminId, AddedAt = now.AddDays(-2), RemovedAt = now.AddDays(-1), RemovedById = adminId });
    db.ClassStudents.Add(new ClassStudent { ClassId = openClass.Id, StudentId = students[8].Id, AddedById = adminId, AddedAt = now });
    db.ClassStudents.AddRange(
        new ClassStudent { ClassId = closedClass.Id, StudentId = students[7].Id, AddedById = adminId, AddedAt = now.AddMonths(-6) },
        new ClassStudent { ClassId = closedClass.Id, StudentId = students[8].Id, AddedById = adminId, AddedAt = now.AddMonths(-6) },
        new ClassStudent { ClassId = closedClass.Id, StudentId = students[9].Id, AddedById = adminId, AddedAt = now.AddMonths(-6) });
    await db.SaveChangesAsync();

    var assignedTopic = new Topic
    {
        ClassId = openClass.Id, LecturerGroupId = webGroup.Id, Title = "[DEMO] Cổng quản lý câu lạc bộ",
        Description = "Chủ đề đã được giao cho một nhóm sinh viên.", Requirements = "ASP.NET Core và Vue",
        ExpectedOutput = "Ứng dụng web chạy được", Technologies = "ASP.NET Core, Vue, MySQL", Field = "Web",
        Difficulty = TopicDifficulty.Medium, Source = TopicSource.Lecturer, Status = TopicStatus.Published, CreatedById = gvLeader.Id
    };
    var availableTopic = new Topic
    {
        ClassId = openClass.Id, LecturerGroupId = webGroup.Id, Title = "[DEMO] Hệ thống đặt lịch phòng học",
        Description = "Chủ đề công bố để thử danh sách và yêu cầu đăng ký hiện hành.",
        Technologies = "Vue, .NET", Field = "Web", Difficulty = TopicDifficulty.Easy,
        Source = TopicSource.Lecturer, Status = TopicStatus.Published, CreatedById = gvSupport.Id
    };
    var draftTopic = new Topic
    {
        ClassId = openClass.Id, LecturerGroupId = webGroup.Id, Title = "[DEMO] Phân tích phản hồi sinh viên",
        Description = "Chủ đề nháp, sinh viên chưa được nhìn thấy theo trạng thái hiện hành.",
        Technologies = "Python, .NET", Field = "Phân tích dữ liệu", Difficulty = TopicDifficulty.Hard,
        Source = TopicSource.Lecturer, Status = TopicStatus.Draft, CreatedById = gvMain.Id
    };
    db.Topics.AddRange(assignedTopic, availableTopic, draftTopic);
    await db.SaveChangesAsync();

    var groupAssigned = new StudentGroup { ClassId = openClass.Id, Name = "[DEMO] Nhóm Sao Mai", LeaderStudentId = students[0].Id, Status = StudentGroupStatus.Active };
    var groupPending = new StudentGroup { ClassId = openClass.Id, Name = "[DEMO] Nhóm Mầm Xanh", LeaderStudentId = students[2].Id, Status = StudentGroupStatus.Active };
    db.StudentGroups.AddRange(groupAssigned, groupPending);
    await db.SaveChangesAsync();
    db.StudentGroupMembers.AddRange(
        new StudentGroupMember { GroupId = groupAssigned.Id, ClassId = openClass.Id, StudentId = students[0].Id, JoinedAt = now },
        new StudentGroupMember { GroupId = groupAssigned.Id, ClassId = openClass.Id, StudentId = students[1].Id, JoinedAt = now },
        new StudentGroupMember { GroupId = groupPending.Id, ClassId = openClass.Id, StudentId = students[2].Id, JoinedAt = now },
        new StudentGroupMember { GroupId = groupPending.Id, ClassId = openClass.Id, StudentId = students[3].Id, JoinedAt = now });
    await db.SaveChangesAsync();

    var approvedRequest = new TopicRequest
    {
        ClassId = openClass.Id, StudentGroupId = groupAssigned.Id, LecturerGroupId = webGroup.Id,
        Type = RequestType.Register, TopicId = assignedTopic.Id, StudentNote = "Dữ liệu demo đã duyệt.",
        SubmittedById = students[0].Id, Status = RequestStatus.Approved, ClosedReason = RequestClosedReason.Reviewed,
        ReviewedById = gvLeader.Id, ReviewNote = "Chấp nhận dữ liệu demo.", ClosedAt = now
    };
    var pendingRequest = new TopicRequest
    {
        ClassId = openClass.Id, StudentGroupId = groupPending.Id, LecturerGroupId = webGroup.Id,
        Type = RequestType.Register, TopicId = availableTopic.Id, StudentNote = "Yêu cầu demo đang chờ duyệt.",
        SubmittedById = students[2].Id, Status = RequestStatus.Pending
    };
    db.TopicRequests.AddRange(approvedRequest, pendingRequest);
    await db.SaveChangesAsync();
    db.TopicAssignments.Add(new TopicAssignment
    {
        ClassId = openClass.Id, TopicId = assignedTopic.Id, StudentGroupId = groupAssigned.Id,
        RequestId = approvedRequest.Id, AssignedById = gvLeader.Id, AssignedAt = now,
        ProgressStatus = ProgressStatus.InProgress
    });
    await db.SaveChangesAsync();
    await tx.CommitAsync();
}

async Task<List<string>> ValidateExistingAsync(AppDbContext db)
{
    var errors = new List<string>();
    var hasher = new BCryptPasswordHasher();
    var users = await db.Users.Include(u => u.Lecturer).Include(u => u.Student).Include(u => u.Faculty)
        .Where(u => expectedUsers.Contains(u.Username)).ToDictionaryAsync(u => u.Username);
    if (users.Count != expectedUsers.Length) errors.Add($"chỉ có {users.Count}/{expectedUsers.Length} tài khoản");
    foreach (var username in expectedUsers)
    {
        if (!users.TryGetValue(username, out var u)) continue;
        var expectedRole = username.StartsWith("demo_gv_", StringComparison.Ordinal) ? UserRole.Lecturer : UserRole.Student;
        if (!u.IsActive || u.Role != expectedRole || u.FacultyId is null) errors.Add($"{username}: role/active/faculty đã đổi");
        if (!hasher.Verify(demoPassword, u.PasswordHash)) errors.Add($"{username}: mật khẩu đã đổi");
        if (expectedRole == UserRole.Lecturer && u.Lecturer is null) errors.Add($"{username}: thiếu hồ sơ Lecturer");
        if (expectedRole == UserRole.Student && u.Student is null) errors.Add($"{username}: thiếu hồ sơ Student");
    }
    var faculties = await db.Faculties.CountAsync(f => f.Code == "DEMO-CNTT" || f.Code == "DEMO-KTPM");
    if (faculties != 2) errors.Add($"khoa demo: {faculties}/2");
    var classes = await db.TopicClasses.Where(c => c.Code == "DEMO-CDTN-OPEN" || c.Code == "DEMO-CDTN-CLOSED").ToListAsync();
    if (classes.Count != 2) errors.Add($"lớp demo: {classes.Count}/2");
    else
    {
        if (classes.Single(c => c.Code == "DEMO-CDTN-OPEN").Status != ClassStatus.Open) errors.Add("lớp OPEN đã đổi trạng thái");
        if (classes.Single(c => c.Code == "DEMO-CDTN-CLOSED").Status != ClassStatus.Closed) errors.Add("lớp CLOSED đã đổi trạng thái");
    }
    var groups = await db.LecturerGroups.CountAsync(g => g.Name == "[DEMO] Web và ứng dụng" || g.Name == "[DEMO] Quy trình phần mềm");
    if (groups != 2) errors.Add($"nhóm giảng viên demo: {groups}/2");
    var topics = await db.Topics.CountAsync(t => t.Title.StartsWith("[DEMO]"));
    if (topics != 3) errors.Add($"chủ đề demo: {topics}/3");
    var studentGroups = await db.StudentGroups.CountAsync(g => g.Name == "[DEMO] Nhóm Sao Mai" || g.Name == "[DEMO] Nhóm Mầm Xanh");
    if (studentGroups != 2) errors.Add($"nhóm sinh viên demo: {studentGroups}/2");
    return errors;
}

async Task VerifyApiAsync()
{
    var tokens = new Dictionary<string, string>();
    foreach (var batch in expectedUsers.Chunk(10))
    {
        var port = FreePort();
        using var api = StartApi(apiProject, port);
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
            await WaitForApiAsync(http, api);
            foreach (var username in batch) tokens[username] = await LoginAsync(http, username);
        }
        finally
        {
            if (!api.HasExited) api.Kill(entireProcessTree: true);
            await api.WaitForExitAsync();
        }
    }

    var verifyPort = FreePort();
    using var verifyApi = StartApi(apiProject, verifyPort);
    try
    {
        using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{verifyPort}") };
        await WaitForApiAsync(http, verifyApi);
        var classId = await GetClassIdAsync(options, "DEMO-CDTN-OPEN");
        await ExpectAsync(http, HttpMethod.Get, $"/api/lecturer/classes/{classId}", tokens["demo_gv_chinh"], 200);
        await ExpectAsync(http, HttpMethod.Get, $"/api/lecturer/classes/{classId}", tokens["demo_gv_truong_nhom"], 200);
        await ExpectAsync(http, HttpMethod.Get, $"/api/lecturer/classes/{classId}", tokens["demo_gv_ho_tro"], 200);
        await ExpectAsync(http, HttpMethod.Get, $"/api/lecturer/classes/{classId}", tokens["demo_gv_ngoai_pham_vi"], 404);
        await ExpectAsync(http, HttpMethod.Get, $"/api/student/classes/{classId}", tokens["demo_sv01"], 200);
        await ExpectAsync(http, HttpMethod.Get, $"/api/student/classes/{classId}", tokens["demo_sv07"], 404);
        await ExpectAsync(http, HttpMethod.Get, $"/api/student/classes/{classId}", tokens["demo_sv08"], 404);
        await ExpectAsync(http, HttpMethod.Get, $"/api/lecturer/classes/{classId}/topics", tokens["demo_gv_chinh"], 200);
        await ExpectAsync(http, HttpMethod.Get, "/api/topic-periods", tokens["demo_gv_chinh"], 410);
        Console.WriteLine("API_LOGIN_ALL_14=PASS");
        Console.WriteLine("API_CLASS_ACCESS_MAIN_GROUP_STUDENT_OUTSIDER=PASS");
        Console.WriteLine("API_TOPIC_DATA_VISIBLE_TO_LECTURER=PASS");
        Console.WriteLine("API_TOPIC_PERIOD_DISABLED_410=PASS");
        Console.WriteLine($"VERIFICATION_API=http://127.0.0.1:{verifyPort} (stopped after checks)");
    }
    finally
    {
        if (!verifyApi.HasExited) verifyApi.Kill(entireProcessTree: true);
        await verifyApi.WaitForExitAsync();
    }
}

static async Task<int> GetClassIdAsync(DbContextOptions<AppDbContext> options, string code)
{
    await using var db = new AppDbContext(options);
    return await db.TopicClasses.Where(c => c.Code == code).Select(c => c.Id).SingleAsync();
}

static async Task<string> LoginAsync(HttpClient http, string username)
{
    using var response = await http.PostAsJsonAsync("/api/auth/login", new { username, password = demoPassword });
    if (response.StatusCode != HttpStatusCode.OK)
        throw new InvalidOperationException($"Đăng nhập {username} thất bại: HTTP {(int)response.StatusCode}");
    using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    return json.RootElement.GetProperty("data").GetProperty("accessToken").GetString()
           ?? throw new InvalidOperationException($"Đăng nhập {username} không trả access token.");
}

static async Task ExpectAsync(HttpClient http, HttpMethod method, string path, string token, int expected)
{
    using var request = new HttpRequestMessage(method, path);
    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    using var response = await http.SendAsync(request);
    if ((int)response.StatusCode != expected)
        throw new InvalidOperationException($"{method} {path}: expected {expected}, got {(int)response.StatusCode}");
}

static Process StartApi(string project, int port)
{
    var start = new ProcessStartInfo("dotnet")
    {
        WorkingDirectory = Path.GetDirectoryName(project)!, UseShellExecute = false,
        RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true
    };
    foreach (var arg in new[] { "run", "--no-build", "--project", project, "--no-launch-profile" }) start.ArgumentList.Add(arg);
    start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
    start.Environment["ASPNETCORE_URLS"] = $"http://127.0.0.1:{port}";
    start.Environment["CDTN_CONNECTION_STRING_NAME"] = connectionKey;
    var process = Process.Start(start) ?? throw new InvalidOperationException("Không khởi động được API.");
    process.BeginOutputReadLine(); process.BeginErrorReadLine();
    return process;
}

static async Task WaitForApiAsync(HttpClient http, Process process)
{
    for (var i = 0; i < 120; i++)
    {
        if (process.HasExited) throw new InvalidOperationException("API test đã thoát trước khi sẵn sàng.");
        try
        {
            using var response = await http.GetAsync("/api/topic-periods");
            if ((int)response.StatusCode == 410) return;
        }
        catch (HttpRequestException) { }
        await Task.Delay(250);
    }
    throw new TimeoutException("API test không sẵn sàng.");
}

static int FreePort()
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
    listener.Stop();
    return port;
}

static async Task<object?> ScalarAsync(MySqlConnection connection, string sql)
{
    await using var command = connection.CreateCommand();
    command.CommandText = sql;
    return await command.ExecuteScalarAsync();
}
