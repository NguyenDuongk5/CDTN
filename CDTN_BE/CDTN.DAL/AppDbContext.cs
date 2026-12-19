using CDTN.DAL.Conventions;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CDTN.DAL;

/// <summary>
/// Ghi chú tương thích MySQL 8.0.41:
/// - "Unique có điều kiện" được thay bằng STORED generated column (NULL khi không thỏa điều kiện) + UNIQUE,
///   vì MySQL cho phép nhiều NULL trong unique index.
/// - CHECK constraint không tham chiếu cột khóa ngoại (MySQL cấm cột CHECK dùng trong referential action).
/// - Mọi khóa ngoại dùng ON DELETE RESTRICT: không xóa cứng dữ liệu đã có lịch sử.
/// - Khóa ngoại kép (vd: (topic_id, class_id)) đảm bảo dữ liệu con luôn cùng lớp với dữ liệu cha.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    // Phân biệt dấu tiếng Việt, không phân biệt hoa thường: "Bàn" == "bàn" nhưng "bàn" != "bán".
    public const string AccentSensitiveCollation = "utf8mb4_0900_as_ci";

    public DbSet<User> Users => Set<User>();
    public DbSet<Faculty> Faculties => Set<Faculty>();
    public DbSet<TopicPeriod> TopicPeriods => Set<TopicPeriod>();
    public DbSet<PeriodMember> PeriodMembers => Set<PeriodMember>();
    public DbSet<Lecturer> Lecturers => Set<Lecturer>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<TopicClass> TopicClasses => Set<TopicClass>();
    public DbSet<ClassStudent> ClassStudents => Set<ClassStudent>();
    public DbSet<LecturerGroup> LecturerGroups => Set<LecturerGroup>();
    public DbSet<LecturerGroupMember> LecturerGroupMembers => Set<LecturerGroupMember>();
    public DbSet<Topic> Topics => Set<Topic>();
    public DbSet<StudentGroup> StudentGroups => Set<StudentGroup>();
    public DbSet<StudentGroupMember> StudentGroupMembers => Set<StudentGroupMember>();
    public DbSet<StudentGroupInvitation> StudentGroupInvitations => Set<StudentGroupInvitation>();
    public DbSet<TopicRequest> TopicRequests => Set<TopicRequest>();
    public DbSet<TopicAssignment> TopicAssignments => Set<TopicAssignment>();
    public DbSet<ProgressUpdate> ProgressUpdates => Set<ProgressUpdate>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<ReportVersion> ReportVersions => Set<ReportVersion>();
    public DbSet<ReportReview> ReportReviews => Set<ReportReview>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        b.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>().HavePrecision(6);
        b.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>().HavePrecision(6);

        MapEnum<UserRole>(b);
        MapEnum<TopicPeriodStatus>(b);
        MapEnum<PeriodMemberRole>(b);
        MapEnum<PeriodMemberStatus>(b);
        MapEnum<ClassStatus>(b);
        MapEnum<ApprovalPolicy>(b);
        MapEnum<LecturerGroupRole>(b);
        MapEnum<TopicDifficulty>(b);
        MapEnum<TopicSource>(b);
        MapEnum<TopicStatus>(b);
        MapEnum<TopicRegistrationStatus>(b);
        MapEnum<StudentGroupStatus>(b);
        MapEnum<MemberLeaveReason>(b);
        MapEnum<InvitationStatus>(b);
        MapEnum<RequestType>(b);
        MapEnum<RequestStatus>(b);
        MapEnum<RequestClosedReason>(b);
        MapEnum<ProgressStatus>(b);
    }

    private static void MapEnum<TEnum>(ModelConfigurationBuilder b) where TEnum : struct, Enum
    {
        b.Properties<TEnum>().HaveConversion<UpperSnakeEnumConverter<TEnum>>().HaveMaxLength(30);
        b.Properties<TEnum?>().HaveConversion<UpperSnakeEnumConverter<TEnum>>().HaveMaxLength(30);
    }

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.HasCharSet("utf8mb4").UseCollation("utf8mb4_0900_ai_ci");

        ConfigureAccounts(mb);
        ConfigureFaculties(mb);
        ConfigureTopicPeriods(mb);
        ConfigureClasses(mb);
        ConfigureLecturerGroups(mb);
        ConfigureTopics(mb);
        ConfigureStudentGroups(mb);
        ConfigureRequests(mb);
        ConfigureReports(mb);
        ConfigureSystem(mb);

        // Không cho phép xóa dây chuyền ở bất kỳ quan hệ nào.
        foreach (var fk in mb.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;
    }

    private static void ConfigureReports(ModelBuilder mb)
    {
        mb.Entity<Report>(e =>
        {
            e.HasIndex(x => x.StudentGroupId).IsUnique();
            e.HasOne(x => x.Class).WithMany().HasForeignKey(x => x.ClassId);
            e.HasOne(x => x.StudentGroup).WithMany().HasForeignKey(x => new { x.StudentGroupId, x.ClassId })
                .HasPrincipalKey(x => new { x.Id, x.ClassId });
        });

        mb.Entity<ReportVersion>(e =>
        {
            e.Property(x => x.OriginalFileName).HasMaxLength(255);
            e.Property(x => x.StoredFileName).HasMaxLength(255);
            e.Property(x => x.StoragePath).HasMaxLength(500);
            e.Property(x => x.ContentType).HasMaxLength(150);
            e.Property(x => x.Sha256).HasMaxLength(64).IsFixedLength();
            e.HasIndex(x => new { x.ReportId, x.Version }).IsUnique();
            e.HasIndex(x => new { x.ReportId, x.UploadedAt });
            e.HasOne(x => x.Report).WithMany(r => r.Versions).HasForeignKey(x => x.ReportId);
            e.HasOne(x => x.Uploader).WithMany().HasForeignKey(x => x.UploaderId);
        });

        mb.Entity<ReportReview>(e =>
        {
            e.Property(x => x.Comment).HasMaxLength(4000);
            e.HasIndex(x => new { x.ReportVersionId, x.ReviewedAt });
            e.HasOne(x => x.ReportVersion).WithMany(v => v.Reviews).HasForeignKey(x => x.ReportVersionId);
            e.HasOne(x => x.Reviewer).WithMany().HasForeignKey(x => x.ReviewerId);
        });
    }

    private static void ConfigureAccounts(ModelBuilder mb)
    {
        mb.Entity<User>(e =>
        {
            e.Property(x => x.Username).HasMaxLength(50);
            e.Property(x => x.PasswordHash).HasMaxLength(100);
            e.Property(x => x.FullName).HasMaxLength(150);
            e.Property(x => x.Email).HasMaxLength(150);
            e.Property(x => x.Phone).HasMaxLength(20);
            e.HasIndex(x => x.Username).IsUnique();
            e.HasIndex(x => x.Email).IsUnique();
            e.HasIndex(x => x.Role);
            e.HasIndex(x => x.FacultyId);
            e.HasOne(x => x.Faculty).WithMany(f => f.Users).HasForeignKey(x => x.FacultyId);
        });

        mb.Entity<Lecturer>(e =>
        {
            e.HasKey(x => x.UserId);
            e.Property(x => x.UserId).ValueGeneratedNever();
            e.Property(x => x.LecturerCode).HasMaxLength(30);
            e.Property(x => x.Department).HasMaxLength(150);
            e.Property(x => x.AcademicTitle).HasMaxLength(50);
            e.HasIndex(x => x.LecturerCode).IsUnique();
            e.HasOne(x => x.User).WithOne(u => u.Lecturer).HasForeignKey<Lecturer>(x => x.UserId);
        });

        mb.Entity<Student>(e =>
        {
            e.HasKey(x => x.UserId);
            e.Property(x => x.UserId).ValueGeneratedNever();
            e.Property(x => x.StudentCode).HasMaxLength(30);
            e.Property(x => x.AdministrativeClass).HasMaxLength(50);
            e.Property(x => x.Major).HasMaxLength(150);
            e.Property(x => x.Cohort).HasMaxLength(20);
            e.HasIndex(x => x.StudentCode).IsUnique();
            e.HasOne(x => x.User).WithOne(u => u.Student).HasForeignKey<Student>(x => x.UserId);
        });

        mb.Entity<RefreshToken>(e =>
        {
            e.Property(x => x.TokenHash).HasMaxLength(64).IsFixedLength();
            e.Property(x => x.ReplacedByTokenHash).HasMaxLength(64).IsFixedLength();
            e.Property(x => x.CreatedByIp).HasMaxLength(45);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasOne(x => x.User).WithMany(u => u.RefreshTokens).HasForeignKey(x => x.UserId);
        });
    }

    private static void ConfigureFaculties(ModelBuilder mb)
    {
        mb.Entity<Faculty>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(30).UseCollation(AccentSensitiveCollation);
            e.Property(x => x.Name).HasMaxLength(150).UseCollation(AccentSensitiveCollation);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.Name).IsUnique();
        });
    }

    private static void ConfigureTopicPeriods(ModelBuilder mb)
    {
        mb.Entity<TopicPeriod>(e =>
        {
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_topic_periods_max_member", "`max_member` >= 1");
                t.HasCheckConstraint("ck_topic_periods_dates", "`end_date` > `start_date`");
            });
            e.Property(x => x.Name).HasMaxLength(200).UseCollation(AccentSensitiveCollation);
            e.Property(x => x.Description).HasColumnType("text");
            e.HasIndex(x => new { x.Status, x.EndDate });
            e.HasIndex(x => x.OwnerId);
            e.HasIndex(x => x.FacultyId);
            e.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId);
            e.HasOne(x => x.Faculty).WithMany().HasForeignKey(x => x.FacultyId);
        });

        mb.Entity<PeriodMember>(e =>
        {
            e.HasIndex(x => new { x.PeriodId, x.UserId }).IsUnique();
            e.HasIndex(x => new { x.UserId, x.Status });
            e.HasOne(x => x.Period).WithMany(p => p.Members).HasForeignKey(x => x.PeriodId);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId);
        });
    }

    private static void ConfigureClasses(ModelBuilder mb)
    {
        mb.Entity<TopicClass>(e =>
        {
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_topic_classes_min_group_size", "`min_group_size` >= 1");
                t.HasCheckConstraint("ck_topic_classes_max_group_size", "`max_group_size` >= `min_group_size`");
                t.HasCheckConstraint("ck_topic_classes_registration_period",
                    "`registration_start` IS NULL OR `registration_end` IS NULL OR `registration_end` > `registration_start`");
                t.HasCheckConstraint("ck_topic_classes_reservation_duration",
                    "`reservation_duration_hours` IS NULL OR (`reservation_duration_hours` >= 1 AND `reservation_duration_hours` <= 2160)");
            });
            e.Property(x => x.Code).HasMaxLength(30);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Semester).HasMaxLength(20);
            e.Property(x => x.AcademicYear).HasMaxLength(20);
            e.Property(x => x.Description).HasColumnType("text");
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.FacultyId);
            e.HasOne(x => x.Faculty).WithMany().HasForeignKey(x => x.FacultyId);
            e.HasOne(x => x.MainLecturer).WithMany().HasForeignKey(x => x.MainLecturerId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedById);
        });

        mb.Entity<ClassStudent>(e =>
        {
            e.HasKey(x => new { x.ClassId, x.StudentId });
            e.HasIndex(x => x.StudentId);
            e.HasOne(x => x.Class).WithMany(c => c.Students).HasForeignKey(x => x.ClassId);
            e.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.AddedById);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.RemovedById);
        });
    }

    private static void ConfigureLecturerGroups(ModelBuilder mb)
    {
        mb.Entity<LecturerGroup>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(150).UseCollation(AccentSensitiveCollation);
            e.Property(x => x.Description).HasColumnType("text");
            e.HasAlternateKey(x => new { x.Id, x.ClassId });
            e.HasIndex(x => new { x.ClassId, x.Name }).IsUnique();
            e.HasOne(x => x.Class).WithMany(c => c.LecturerGroups).HasForeignKey(x => x.ClassId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedById);
        });

        mb.Entity<LecturerGroupMember>(e =>
        {
            e.HasKey(x => new { x.GroupId, x.LecturerId });
            e.Property(x => x.LeaderKey)
                .HasComputedColumnSql("IF(`role` = 'LEADER', `group_id`, NULL)", stored: true);
            e.HasIndex(x => x.LeaderKey).IsUnique();
            e.HasIndex(x => x.LecturerId);
            e.HasOne(x => x.Group).WithMany(g => g.Members).HasForeignKey(x => x.GroupId);
            e.HasOne(x => x.Lecturer).WithMany().HasForeignKey(x => x.LecturerId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.AssignedById);
        });
    }

    private static void ConfigureTopics(ModelBuilder mb)
    {
        mb.Entity<Topic>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(50).UseCollation(AccentSensitiveCollation);
            e.Property(x => x.Title).HasMaxLength(300).UseCollation(AccentSensitiveCollation);
            e.Property(x => x.Description).HasColumnType("text");
            e.Property(x => x.Objective).HasColumnType("text");
            e.Property(x => x.Requirements).HasColumnType("text");
            e.Property(x => x.ExpectedOutput).HasColumnType("text");
            e.Property(x => x.Technologies).HasMaxLength(500);
            e.Property(x => x.Field).HasMaxLength(150);
            // Khóa thay thế làm đích cho khóa ngoại kép từ topic_assignments và topic_requests.
            e.HasAlternateKey(x => new { x.Id, x.ClassId });
            e.HasAlternateKey(x => new { x.Id, x.LecturerGroupId, x.ClassId });
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => new { x.LecturerGroupId, x.Title }).IsUnique();
            e.HasIndex(x => new { x.ClassId, x.Status });
            e.HasOne(x => x.LecturerGroup).WithMany(g => g.Topics)
                .HasForeignKey(x => new { x.LecturerGroupId, x.ClassId })
                .HasPrincipalKey(g => new { g.Id, g.ClassId });
            e.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedById);
            e.HasOne(x => x.SupervisorLecturer).WithMany().HasForeignKey(x => x.SupervisorLecturerId);
        });
    }

    private static void ConfigureStudentGroups(ModelBuilder mb)
    {
        mb.Entity<StudentGroup>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(150).UseCollation(AccentSensitiveCollation);
            // Tên nhóm chỉ cần duy nhất giữa các nhóm còn hoạt động trong lớp.
            e.Property<string?>("ActiveNameKey")
                .HasMaxLength(150).UseCollation(AccentSensitiveCollation)
                .HasComputedColumnSql("IF(`status` = 'ACTIVE', `name`, NULL)", stored: true);
            e.HasAlternateKey(x => new { x.Id, x.ClassId });
            e.HasIndex("ClassId", "ActiveNameKey").IsUnique();
            e.HasOne(x => x.Class).WithMany().HasForeignKey(x => x.ClassId);
            e.HasOne(x => x.Leader).WithMany().HasForeignKey(x => x.LeaderStudentId);
            // Trưởng nhóm phải là sinh viên thuộc lớp.
            e.HasOne<ClassStudent>().WithMany()
                .HasForeignKey(x => new { x.ClassId, x.LeaderStudentId })
                .HasPrincipalKey(cs => new { cs.ClassId, cs.StudentId });
        });

        mb.Entity<StudentGroupMember>(e =>
        {
            e.Property(x => x.ActiveStudentKey)
                .HasComputedColumnSql("IF(`left_at` IS NULL, `student_id`, NULL)", stored: true);
            e.HasIndex(x => new { x.ClassId, x.ActiveStudentKey }).IsUnique();
            e.HasIndex(x => new { x.GroupId, x.LeftAt });
            e.HasOne(x => x.Group).WithMany(g => g.Members)
                .HasForeignKey(x => new { x.GroupId, x.ClassId })
                .HasPrincipalKey(g => new { g.Id, g.ClassId });
            e.HasOne(x => x.ClassStudent).WithMany()
                .HasForeignKey(x => new { x.ClassId, x.StudentId })
                .HasPrincipalKey(cs => new { cs.ClassId, cs.StudentId });
        });

        mb.Entity<StudentGroupInvitation>(e =>
        {
            e.Property(x => x.PendingKey)
                .HasComputedColumnSql("IF(`status` = 'PENDING', `invited_student_id`, NULL)", stored: true);
            e.HasIndex(x => new { x.GroupId, x.PendingKey }).IsUnique();
            e.HasIndex(x => new { x.InvitedStudentId, x.Status });
            e.HasOne(x => x.Group).WithMany()
                .HasForeignKey(x => new { x.GroupId, x.ClassId })
                .HasPrincipalKey(g => new { g.Id, g.ClassId });
            e.HasOne(x => x.InvitedClassStudent).WithMany()
                .HasForeignKey(x => new { x.ClassId, x.InvitedStudentId })
                .HasPrincipalKey(cs => new { cs.ClassId, cs.StudentId });
            e.HasOne(x => x.InvitedBy).WithMany().HasForeignKey(x => x.InvitedById);
        });
    }

    private static void ConfigureRequests(ModelBuilder mb)
    {
        mb.Entity<TopicRequest>(e =>
        {
            // Chỉ kiểm tra cột không phải khóa ngoại. Ràng buộc REGISTER phải có topic_id kiểm tra ở BLL.
            e.ToTable(t => t.HasCheckConstraint("ck_topic_requests_proposal_title",
                "`type` <> 'PROPOSAL' OR `proposed_title` IS NOT NULL"));
            e.Property(x => x.ProposedTitle).HasMaxLength(300);
            e.Property(x => x.ProposedDescription).HasColumnType("text");
            e.Property(x => x.ProposedObjective).HasColumnType("text");
            e.Property(x => x.ProposedTechnologies).HasMaxLength(500);
            e.Property(x => x.ProposedField).HasMaxLength(150);
            e.Property(x => x.StudentNote).HasMaxLength(1000);
            e.Property(x => x.ReviewNote).HasMaxLength(1000);
            e.Property(x => x.PendingKey)
                .HasComputedColumnSql("IF(`status` = 'PENDING', `student_group_id`, NULL)", stored: true);
            e.HasIndex(x => x.PendingKey).IsUnique();
            e.HasIndex(x => new { x.LecturerGroupId, x.Status });
            e.HasIndex(x => new { x.TopicId, x.Status });
            e.HasOne(x => x.StudentGroup).WithMany(g => g.Requests)
                .HasForeignKey(x => new { x.StudentGroupId, x.ClassId })
                .HasPrincipalKey(g => new { g.Id, g.ClassId })
                .IsRequired(false);
            e.HasOne(x => x.LecturerGroup).WithMany()
                .HasForeignKey(x => new { x.LecturerGroupId, x.ClassId })
                .HasPrincipalKey(g => new { g.Id, g.ClassId });
            // Chủ đề được đăng ký phải thuộc đúng nhóm GV và đúng lớp của yêu cầu.
            e.HasOne(x => x.Topic).WithMany()
                .HasForeignKey(x => new { x.TopicId, x.LecturerGroupId, x.ClassId })
                .HasPrincipalKey(t => new { t.Id, t.LecturerGroupId, t.ClassId })
                .IsRequired(false);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.SubmittedById);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.ReviewedById);
        });

        mb.Entity<TopicAssignment>(e =>
        {
            e.ToTable(t => t.HasCheckConstraint("ck_topic_assignments_unassign_reason",
                "`unassigned_at` IS NULL OR `unassign_reason` IS NOT NULL"));
            e.Property(x => x.UnassignReason).HasMaxLength(1000);
            e.Property(x => x.ActiveTopicKey)
                .HasComputedColumnSql("IF(`unassigned_at` IS NULL, `topic_id`, NULL)", stored: true);
            e.Property(x => x.ActiveGroupKey)
                .HasComputedColumnSql("IF(`unassigned_at` IS NULL, `student_group_id`, NULL)", stored: true);
            e.HasIndex(x => x.ActiveTopicKey).IsUnique();
            e.HasIndex(x => x.ActiveGroupKey).IsUnique();
            e.HasIndex(x => x.RequestId).IsUnique();
            e.HasIndex(x => new { x.ReservationExpiresAt, x.UnassignedAt, x.ProgressStatus });
            e.HasIndex(x => new { x.ReservationExpiresAt, x.ReservationRemindedForExpiresAt, x.UnassignedAt, x.ProgressStatus });

            e.HasOne(x => x.Topic).WithMany(t => t.Assignments)
                .HasForeignKey(x => new { x.TopicId, x.ClassId })
                .HasPrincipalKey(t => new { t.Id, t.ClassId });
            e.HasOne(x => x.StudentGroup).WithMany(g => g.Assignments)
                .HasForeignKey(x => new { x.StudentGroupId, x.ClassId })
                .HasPrincipalKey(g => new { g.Id, g.ClassId });
            // Yêu cầu dẫn đến phân công phải là của chính nhóm này.
            e.HasOne(x => x.Request).WithMany()
                .HasForeignKey(x => x.RequestId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.AssignedById);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UnassignedById);
        });

        mb.Entity<ProgressUpdate>(e =>
        {
            e.Property(x => x.Content).HasColumnType("text");
            e.HasIndex(x => new { x.AssignmentId, x.CreatedAt });
            e.HasOne(x => x.Assignment).WithMany(a => a.ProgressUpdates).HasForeignKey(x => x.AssignmentId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedById);
        });
    }

    private static void ConfigureSystem(ModelBuilder mb)
    {
        mb.Entity<Notification>(e =>
        {
            e.Property(x => x.Type).HasMaxLength(50);
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Content).HasMaxLength(2000);
            e.Property(x => x.Link).HasMaxLength(300);
            e.HasIndex(x => new { x.UserId, x.IsRead, x.CreatedAt });
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId);
        });

        mb.Entity<AuditLog>(e =>
        {
            e.Property(x => x.Action).HasMaxLength(100);
            e.Property(x => x.EntityType).HasMaxLength(100);
            e.Property(x => x.EntityId).HasMaxLength(50);
            e.Property(x => x.Details).HasColumnType("json");
            e.HasIndex(x => new { x.EntityType, x.EntityId });
            e.HasIndex(x => x.CreatedAt);
            e.HasOne(x => x.ActorUser).WithMany().HasForeignKey(x => x.ActorUserId);
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyTimestamps();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        ApplyTimestamps();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
    }

    private void ApplyTimestamps()
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<ITimestamped>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.UpdatedAt = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
            }
        }
    }
}

/// <summary>Lưu DATETIME(6) theo UTC; khi đọc ra đánh dấu Kind = Utc để JSON trả về có hậu tố "Z".</summary>
public class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
    v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
