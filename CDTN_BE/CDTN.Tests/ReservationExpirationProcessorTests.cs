using CDTN.BLL.Reservations;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.Tests;

public sealed class ReservationExpirationProcessorTests
{
    [Fact]
    public async Task Reminder_uses_24_hours_or_half_duration_is_idempotent_and_repeats_after_extension()
    {
        await using var db = TestHelpers.NewDb();
        var clock = new FakeClock(new DateTime(2026, 11, 13, 8, 0, 0, DateTimeKind.Utc));
        var admin = TestHelpers.AddUser(db, "reminder-admin", "abc12345", UserRole.Admin);
        var lecturer = TestHelpers.AddUser(db, "reminder-lecturer", "abc12345", UserRole.Lecturer);
        db.Lecturers.Add(new Lecturer { UserId = lecturer.Id, LecturerCode = "REM-L" });
        var s1 = AddStudent(db, "reminder-s1"); var s2 = AddStudent(db, "reminder-s2");
        var cls = new TopicClass { Code = "REM-C", Name = "Reminder", Semester = "1", AcademicYear = "2026",
            Status = ClassStatus.Open, CreatedById = admin.Id, MainLecturerId = lecturer.Id, MinGroupSize = 1, MaxGroupSize = 3 };
        db.TopicClasses.Add(cls); await db.SaveChangesAsync();
        foreach (var id in new[] { s1, s2 }) db.ClassStudents.Add(new ClassStudent
            { ClassId = cls.Id, StudentId = id, AddedById = admin.Id, AddedAt = clock.UtcNow });
        var lg = new LecturerGroup { ClassId = cls.Id, Name = "REM-LG", CreatedById = lecturer.Id };
        db.LecturerGroups.Add(lg); await db.SaveChangesAsync();
        var topic = NewTopic(cls.Id, lg.Id, lecturer.Id, "REM-T"); db.Topics.Add(topic);
        var group = new StudentGroup { ClassId = cls.Id, Name = "REM-G", LeaderStudentId = s1 };
        db.StudentGroups.Add(group); await db.SaveChangesAsync();
        db.StudentGroupMembers.AddRange(
            new StudentGroupMember { GroupId = group.Id, ClassId = cls.Id, StudentId = s1, JoinedAt = clock.UtcNow },
            new StudentGroupMember { GroupId = group.Id, ClassId = cls.Id, StudentId = s2, JoinedAt = clock.UtcNow });
        var request = NewRequest(cls.Id, group.Id, lg.Id, topic.Id, s1); db.TopicRequests.Add(request); await db.SaveChangesAsync();
        var assignment = NewAssignment(cls.Id, topic.Id, group.Id, request.Id, lecturer.Id, clock.UtcNow);
        assignment.ReservationExpiresAt = clock.UtcNow.AddHours(48); db.TopicAssignments.Add(assignment); await db.SaveChangesAsync();
        var processor = new ReservationExpirationProcessor(db, clock);

        Assert.Equal(0, await processor.ProcessReminderBatchAsync());
        clock.UtcNow = assignment.ReservationExpiresAt.Value.AddHours(-24);
        Assert.Equal(1, await processor.ProcessReminderBatchAsync());
        Assert.Equal(2, await db.Notifications.CountAsync(n => n.Type == "TOPIC_RESERVATION_EXPIRING"));
        Assert.Equal(0, await processor.ProcessReminderBatchAsync());

        assignment = await db.TopicAssignments.FindAsync(assignment.Id) ?? throw new InvalidOperationException();
        assignment.ReservationExpiresAt = clock.UtcNow.AddHours(12); await db.SaveChangesAsync();
        // Tá»•ng thá»i lÆ°á»£ng má»›i váº«n >24h tá»« AssignedAt, nĂªn cá»­a sá»• lĂ  24h vĂ  nháº¯c láº¡i ngay cho deadline má»›i.
        Assert.Equal(1, await processor.ProcessReminderBatchAsync());
        Assert.Equal(4, await db.Notifications.CountAsync(n => n.Type == "TOPIC_RESERVATION_EXPIRING"));
    }

    [Fact]
    public async Task Short_reservation_reminds_at_half_duration_and_skips_ineligible_assignments()
    {
        await using var db = TestHelpers.NewDb();
        var clock = new FakeClock(new DateTime(2026, 11, 13, 8, 0, 0, DateTimeKind.Utc));
        var admin = TestHelpers.AddUser(db, "short-admin", "abc12345", UserRole.Admin);
        var lecturer = TestHelpers.AddUser(db, "short-lecturer", "abc12345", UserRole.Lecturer);
        db.Lecturers.Add(new Lecturer { UserId = lecturer.Id, LecturerCode = "SHORT-L" });
        var student = AddStudent(db, "short-s1");
        var cls = new TopicClass { Code = "SHORT-C", Name = "Short", Semester = "1", AcademicYear = "2026",
            Status = ClassStatus.Open, CreatedById = admin.Id, MainLecturerId = lecturer.Id, MinGroupSize = 1, MaxGroupSize = 2 };
        db.TopicClasses.Add(cls); await db.SaveChangesAsync();
        db.ClassStudents.Add(new ClassStudent { ClassId = cls.Id, StudentId = student, AddedById = admin.Id, AddedAt = clock.UtcNow });
        var lg = new LecturerGroup { ClassId = cls.Id, Name = "SHORT-LG", CreatedById = lecturer.Id }; db.LecturerGroups.Add(lg); await db.SaveChangesAsync();
        var topic = NewTopic(cls.Id, lg.Id, lecturer.Id, "SHORT-T"); db.Topics.Add(topic);
        var group = new StudentGroup { ClassId = cls.Id, Name = "SHORT-G", LeaderStudentId = student }; db.StudentGroups.Add(group); await db.SaveChangesAsync();
        db.StudentGroupMembers.Add(new StudentGroupMember { GroupId = group.Id, ClassId = cls.Id, StudentId = student, JoinedAt = clock.UtcNow });
        var request = NewRequest(cls.Id, group.Id, lg.Id, topic.Id, student); db.TopicRequests.Add(request); await db.SaveChangesAsync();
        var assignment = NewAssignment(cls.Id, topic.Id, group.Id, request.Id, lecturer.Id, clock.UtcNow);
        assignment.ReservationExpiresAt = clock.UtcNow.AddHours(10); db.TopicAssignments.Add(assignment); await db.SaveChangesAsync();
        var processor = new ReservationExpirationProcessor(db, clock);

        clock.UtcNow = assignment.AssignedAt.AddHours(4).AddMinutes(59);
        Assert.Equal(0, await processor.ProcessReminderBatchAsync());
        clock.UtcNow = assignment.AssignedAt.AddHours(5);
        Assert.Equal(1, await processor.ProcessReminderBatchAsync());
        assignment = await db.TopicAssignments.FindAsync(assignment.Id) ?? throw new InvalidOperationException();
        assignment.ReservationRemindedForExpiresAt = null; assignment.ProgressStatus = ProgressStatus.InProgress; await db.SaveChangesAsync();
        Assert.Equal(0, await processor.ProcessReminderBatchAsync());
        assignment.ProgressStatus = ProgressStatus.NotStarted;
        var storedClass = await db.TopicClasses.FindAsync(cls.Id) ?? throw new InvalidOperationException();
        storedClass.Status = ClassStatus.Locked; await db.SaveChangesAsync();
        Assert.Equal(0, await processor.ProcessReminderBatchAsync());
        storedClass.Status = ClassStatus.Open; assignment.ReservationExpiresAt = null; await db.SaveChangesAsync();
        Assert.Equal(0, await processor.ProcessReminderBatchAsync());
    }

    [Fact]
    public async Task Exact_deadline_releases_full_group_once_and_legacy_assignment_is_untouched()
    {
        await using var db = TestHelpers.NewDb();
        var clock = new FakeClock(new DateTime(2026, 11, 12, 8, 0, 0, DateTimeKind.Utc));
        var admin = TestHelpers.AddUser(db, "expiry-admin", "abc12345", UserRole.Admin);
        var lecturer = TestHelpers.AddUser(db, "expiry-lecturer", "abc12345", UserRole.Lecturer);
        db.Lecturers.Add(new Lecturer { UserId = lecturer.Id, LecturerCode = "EXP-L" });
        var s1 = AddStudent(db, "expiry-s1"); var s2 = AddStudent(db, "expiry-s2");
        var cls = new TopicClass { Code = "EXP-C", Name = "Expiry", Semester = "1", AcademicYear = "2026",
            Status = ClassStatus.Open, CreatedById = admin.Id, MainLecturerId = lecturer.Id, MinGroupSize = 2, MaxGroupSize = 3 };
        db.TopicClasses.Add(cls); await db.SaveChangesAsync();
        foreach (var id in new[] { s1, s2 }) db.ClassStudents.Add(new ClassStudent
            { ClassId = cls.Id, StudentId = id, AddedById = admin.Id, AddedAt = clock.UtcNow });
        var lg = new LecturerGroup { ClassId = cls.Id, Name = "EXP-LG", CreatedById = lecturer.Id };
        db.LecturerGroups.Add(lg); await db.SaveChangesAsync();
        var topic1 = NewTopic(cls.Id, lg.Id, lecturer.Id, "EXP-T1");
        var topic2 = NewTopic(cls.Id, lg.Id, lecturer.Id, "EXP-T2");
        db.Topics.AddRange(topic1, topic2);
        var g1 = new StudentGroup { ClassId = cls.Id, Name = "EXP-G1", LeaderStudentId = s1 };
        var g2 = new StudentGroup { ClassId = cls.Id, Name = "EXP-G2", LeaderStudentId = s2 };
        db.StudentGroups.AddRange(g1, g2); await db.SaveChangesAsync();
        db.StudentGroupMembers.AddRange(
            new StudentGroupMember { GroupId = g1.Id, ClassId = cls.Id, StudentId = s1, JoinedAt = clock.UtcNow },
            new StudentGroupMember { GroupId = g1.Id, ClassId = cls.Id, StudentId = s2, JoinedAt = clock.UtcNow });
        var r1 = NewRequest(cls.Id, g1.Id, lg.Id, topic1.Id, s1);
        var r2 = NewRequest(cls.Id, g2.Id, lg.Id, topic2.Id, s2);
        db.TopicRequests.AddRange(r1, r2); await db.SaveChangesAsync();
        var due = NewAssignment(cls.Id, topic1.Id, g1.Id, r1.Id, lecturer.Id, clock.UtcNow);
        due.ReservationExpiresAt = clock.UtcNow;
        var legacy = NewAssignment(cls.Id, topic2.Id, g2.Id, r2.Id, lecturer.Id, clock.UtcNow);
        db.TopicAssignments.AddRange(due, legacy); await db.SaveChangesAsync();

        var processor = new ReservationExpirationProcessor(db, clock);
        Assert.Equal(0, await processor.ProcessReminderBatchAsync());
        Assert.Empty(db.Notifications.Where(n => n.Type == "TOPIC_RESERVATION_EXPIRING"));
        Assert.Equal(1, await processor.ProcessDueBatchAsync());
        Assert.NotNull((await db.TopicAssignments.FindAsync(due.Id))!.UnassignedAt);
        Assert.Null((await db.TopicAssignments.FindAsync(legacy.Id))!.UnassignedAt);
        Assert.Equal(StudentGroupStatus.Disbanded, (await db.StudentGroups.FindAsync(g1.Id))!.Status);
        Assert.Equal(2, await db.StudentGroupMembers.CountAsync(m => m.GroupId == g1.Id && m.LeftAt != null));
        Assert.Single(db.AuditLogs.Where(a => a.Action == "TOPIC_RESERVATION_EXPIRED"));
        Assert.Equal(2, db.Notifications.Count(n => n.Type == "TOPIC_RESERVATION_EXPIRED"));
        Assert.Equal(0, await processor.ProcessDueBatchAsync());
        Assert.Single(db.AuditLogs.Where(a => a.Action == "TOPIC_RESERVATION_EXPIRED"));
    }

    private static int AddStudent(AppDbContext db, string username)
    {
        var user = TestHelpers.AddUser(db, username, "abc12345", UserRole.Student);
        db.Students.Add(new Student { UserId = user.Id, StudentCode = username.ToUpperInvariant() }); db.SaveChanges();
        return user.Id;
    }
    private static Topic NewTopic(int c, int lg, int l, string code) => new()
    { ClassId = c, LecturerGroupId = lg, Code = code, Title = code, Description = "d", Objective = "o",
        SupervisorLecturerId = l, MaxMember = 3, Status = TopicStatus.Published,
        RegistrationStatus = TopicRegistrationStatus.Open, CreatedById = l };
    private static TopicRequest NewRequest(int c, int g, int lg, int t, int s) => new()
    { ClassId = c, StudentGroupId = g, LecturerGroupId = lg, TopicId = t, Type = RequestType.Register,
        SubmittedById = s, Status = RequestStatus.Approved };
    private static TopicAssignment NewAssignment(int c, int t, int g, int r, int l, DateTime now) => new()
    { ClassId = c, TopicId = t, StudentGroupId = g, RequestId = r, AssignedById = l,
        AssignedAt = now, ProgressStatus = ProgressStatus.NotStarted };
}
