using System.IO.Compression;
using System.Security.Cryptography;
using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CDTN.BLL.Reports;

public sealed class ReportOptions
{
    public const string Section = "Reports";
    public string StorageRoot { get; set; } = Path.Combine(AppContext.BaseDirectory, "report-storage");
    public long MaxFileSizeBytes { get; set; } = 20 * 1024 * 1024;
}

public sealed record ReportReviewDto(int Id, int ReportVersionId, int ReviewerId, string ReviewerName,
    ReportReviewResult Result, string Comment, DateTime ReviewedAt);

public sealed record ReportVersionDto(int Id, int Version, int UploaderId, DateTime UploadedAt,
    string OriginalFileName, long FileSize, string ContentType, string Sha256,
    IReadOnlyList<ReportReviewDto> Reviews);

public sealed record ReportDto(int Id, int ClassId, int StudentGroupId, ReportVersionDto? LatestVersion,
    IReadOnlyList<ReportVersionDto> Versions);

public sealed record ReportFileResult(Stream Content, string ContentType, string DownloadName, bool Inline);

public interface IReportService
{
    Task<ReportDto> UploadAsync(int classId, int groupId, Stream content, string fileName, string contentType, long length, CancellationToken ct = default);
    Task<ReportDto> GetAsync(int classId, int groupId, CancellationToken ct = default);
    Task<IReadOnlyList<ReportVersionDto>> ListVersionsAsync(int classId, int groupId, CancellationToken ct = default);
    Task<ReportFileResult> OpenFileAsync(int classId, int groupId, int versionId, bool preview, CancellationToken ct = default);
    Task<ReportReviewDto> ReviewAsync(int classId, int groupId, int versionId, ReportReviewRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<ReportReviewDto>> ListReviewsAsync(int classId, int groupId, CancellationToken ct = default);
}

public sealed record ReportReviewRequest(ReportReviewResult Result, string Comment);

public sealed record StoredReportFile(string RelativePath, string StoredFileName, long Length, string Sha256);

public interface IReportFileStorage
{
    Task<StoredReportFile> SaveAsync(Stream content, string extension, CancellationToken ct = default);
    Task<Stream> OpenReadAsync(string relativePath, CancellationToken ct = default);
    Task DeleteAsync(string relativePath, CancellationToken ct = default);
}

public sealed class LocalReportFileStorage(IOptions<ReportOptions> options) : IReportFileStorage
{
    private readonly string root = Path.GetFullPath(options.Value.StorageRoot);

    public async Task<StoredReportFile> SaveAsync(Stream content, string extension, CancellationToken ct = default)
    {
        Directory.CreateDirectory(root);
        var stored = $"{Guid.NewGuid():N}{extension}";
        var relative = Path.Combine(DateTime.UtcNow.ToString("yyyy"), DateTime.UtcNow.ToString("MM"), stored);
        var full = GetSafePath(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await using var output = new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[81920];
        long length = 0;
        int read;
        while ((read = await content.ReadAsync(buffer, ct)) > 0)
        {
            await output.WriteAsync(buffer.AsMemory(0, read), ct);
            hash.AppendData(buffer, 0, read);
            length += read;
        }
        return new(relative.Replace(Path.DirectorySeparatorChar, '/'), stored, length,
            Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant());
    }

    public Task<Stream> OpenReadAsync(string relativePath, CancellationToken ct = default)
    {
        var full = GetSafePath(relativePath);
        if (!File.Exists(full)) throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm th?y t?p báo cáo.");
        Stream stream = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true);
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string relativePath, CancellationToken ct = default)
    {
        var full = GetSafePath(relativePath);
        if (File.Exists(full)) File.Delete(full);
        return Task.CompletedTask;
    }

    private string GetSafePath(string relativePath)
    {
        var full = Path.GetFullPath(Path.Combine(root, relativePath));
        if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw AppException.BadRequest(ErrorCodes.ValidationFailed, "???ng d?n t?p không h?p l?.");
        return full;
    }
}

public sealed class ReportService(
    AppDbContext db,
    ICurrentUser user,
    IReportFileStorage storage,
    IOptions<ReportOptions> options,
    TimeProvider clock) : IReportService
{
    private static readonly HashSet<string> Extensions = [".pdf", ".doc", ".docx"];
    private static readonly Dictionary<string, string> ContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
    };

    public async Task<ReportDto> UploadAsync(int classId, int groupId, Stream content, string fileName,
        string contentType, long length, CancellationToken ct = default)
    {
        await RequireStudentLeaderAsync(classId, groupId, ct);
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        ValidateFileName(fileName, extension, contentType, length);
        if (length > options.Value.MaxFileSizeBytes)
            throw AppException.BadRequest(ErrorCodes.ValidationFailed, "T?p v??t quá dung l??ng cho phép.");
        var bytes = await ReadForValidationAsync(content, length, ct);
        ValidateSignature(extension, contentType, bytes);

        var report = await db.Reports.Include(x => x.Versions).SingleOrDefaultAsync(x => x.ClassId == classId && x.StudentGroupId == groupId, ct);
        var latest = report?.Versions.OrderByDescending(x => x.Version).FirstOrDefault();

        report ??= new Report { ClassId = classId, StudentGroupId = groupId };
        if (report.Id == 0) db.Reports.Add(report);
        var stored = await storage.SaveAsync(new MemoryStream(bytes, writable: false), extension, ct);
        var version = new ReportVersion
        {
            Report = report, Version = (latest?.Version ?? 0) + 1, UploaderId = user.UserId,
            UploadedAt = clock.GetUtcNow().UtcDateTime, OriginalFileName = Path.GetFileName(fileName),
            StoredFileName = stored.StoredFileName, StoragePath = stored.RelativePath, FileSize = stored.Length,
            ContentType = ContentTypes[extension], Sha256 = stored.Sha256
        };
        db.ReportVersions.Add(version);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            await storage.DeleteAsync(stored.RelativePath, CancellationToken.None);
            throw;
        }
        await NotifyUploadAsync(classId, groupId, version, ct);
        return await GetAsync(classId, groupId, ct);
    }

    public async Task<ReportDto> GetAsync(int classId, int groupId, CancellationToken ct = default)
    {
        await RequireStudentOrLecturerAccessAsync(classId, groupId, ct);
        var report = await LoadReportAsync(classId, groupId, ct);
        return ToDto(report);
    }

    public async Task<IReadOnlyList<ReportVersionDto>> ListVersionsAsync(int classId, int groupId, CancellationToken ct = default)
    {
        await RequireStudentOrLecturerAccessAsync(classId, groupId, ct);
        var report = await LoadReportAsync(classId, groupId, ct);
        return report?.Versions.OrderByDescending(x => x.Version).Select(ToDto).ToArray() ?? [];
    }

    public async Task<ReportFileResult> OpenFileAsync(int classId, int groupId, int versionId, bool preview, CancellationToken ct = default)
    {
        await RequireStudentOrLecturerAccessAsync(classId, groupId, ct);
        var version = await FindVersionAsync(classId, groupId, versionId, ct);
        if (preview && version.ContentType != "application/pdf")
            throw AppException.BadRequest(ErrorCodes.InvalidState, "Xem tr?c ti?p hi?n ch? h? tr? PDF; hãy t?i t?p Word ?? xem.");
        return new(await storage.OpenReadAsync(version.StoragePath, ct), version.ContentType,
            version.OriginalFileName, preview);
    }

    public async Task<ReportReviewDto> ReviewAsync(int classId, int groupId, int versionId,
        ReportReviewRequest request, CancellationToken ct = default)
    {
        await RequireLecturerAccessAsync(classId, groupId, ct);
        if (string.IsNullOrWhiteSpace(request.Comment))
            throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Nh?n xét là b?t bu?c.");
        var version = await FindVersionAsync(classId, groupId, versionId, ct);
        var review = new ReportReview
        {
            ReportVersionId = version.Id, ReviewerId = user.UserId, Result = request.Result,
            Comment = request.Comment.Trim(), ReviewedAt = clock.GetUtcNow().UtcDateTime
        };
        db.ReportReviews.Add(review);
        await db.SaveChangesAsync(ct);
        await db.Entry(review).Reference(x => x.Reviewer).LoadAsync(ct);
        await NotifyReviewAsync(classId, groupId, version, review, ct);
        return ToDto(review);
    }

    public async Task<IReadOnlyList<ReportReviewDto>> ListReviewsAsync(int classId, int groupId, CancellationToken ct = default)
    {
        await RequireStudentOrLecturerAccessAsync(classId, groupId, ct);
        var report = await LoadReportAsync(classId, groupId, ct);
        return report?.Versions.SelectMany(x => x.Reviews).OrderByDescending(x => x.ReviewedAt).ThenByDescending(x => x.Id).Select(ToDto).ToArray() ?? [];
    }

    private async Task<Report?> LoadReportAsync(int classId, int groupId, CancellationToken ct) => await db.Reports
        .AsNoTracking().Include(x => x.Versions.OrderByDescending(v => v.Version)).ThenInclude(v => v.Reviews).ThenInclude(r => r.Reviewer)
        .SingleOrDefaultAsync(x => x.ClassId == classId && x.StudentGroupId == groupId, ct);

    private async Task<ReportVersion> FindVersionAsync(int classId, int groupId, int versionId, CancellationToken ct) => await db.ReportVersions
        .Include(x => x.Reviews).ThenInclude(x => x.Reviewer)
        .SingleOrDefaultAsync(x => x.Id == versionId && x.Report.ClassId == classId && x.Report.StudentGroupId == groupId, ct)
        ?? throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm th?y phiên b?n báo cáo.");

    private async Task RequireStudentMemberAsync(int classId, int groupId, CancellationToken ct)
    {
        if (!await db.StudentGroups.AnyAsync(g => g.Id == groupId && g.ClassId == classId && g.Status == StudentGroupStatus.Active &&
            (g.LeaderStudentId == user.UserId || g.Members.Any(m => m.StudentId == user.UserId && m.LeftAt == null)), ct))
            throw AppException.Forbidden(ErrorCodes.Forbidden, "B?n không thu?c nhóm này.");
    }

    private async Task RequireStudentLeaderAsync(int classId, int groupId, CancellationToken ct)
    {
        if (!await db.StudentGroups.AnyAsync(g => g.Id == groupId && g.ClassId == classId && g.Status == StudentGroupStatus.Active &&
            g.LeaderStudentId == user.UserId, ct))
            throw AppException.Forbidden(ErrorCodes.Forbidden, "Ch? tr??ng nhóm ???c n?p báo cáo.");
    }

    private async Task RequireStudentOrLecturerAccessAsync(int classId, int groupId, CancellationToken ct)
    {
        if (user.Role == UserRole.Student) { await RequireStudentMemberAsync(classId, groupId, ct); return; }
        if (user.Role == UserRole.Lecturer) { await RequireLecturerAccessAsync(classId, groupId, ct); return; }
        throw AppException.Forbidden(ErrorCodes.Forbidden, "B?n không có quy?n xem báo cáo.");
    }

    private async Task RequireLecturerAccessAsync(int classId, int groupId, CancellationToken ct)
    {
        var allowed = await db.TopicAssignments.AnyAsync(a => a.ClassId == classId && a.StudentGroupId == groupId && a.UnassignedAt == null &&
            (a.Topic.SupervisorLecturerId == user.UserId || a.Topic.LecturerGroup.Members.Any(m => m.LecturerId == user.UserId)), ct);
        if (!allowed) throw AppException.Forbidden(ErrorCodes.Forbidden, "B?n không ???c phân công h??ng d?n nhóm này.");
    }

    private static void ValidateFileName(string fileName, string extension, string contentType, long length)
    {
        if (string.IsNullOrWhiteSpace(fileName) || fileName != Path.GetFileName(fileName) || fileName.Contains(".."))
            throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Tên t?p không h?p l?.");
        if (!Extensions.Contains(extension) || !ContentTypes.TryGetValue(extension, out var expected) || !string.Equals(expected, contentType, StringComparison.OrdinalIgnoreCase))
            throw AppException.BadRequest(ErrorCodes.ValidationFailed, "??nh d?ng t?p không ???c h? tr?.");
        if (length <= 0) throw AppException.BadRequest(ErrorCodes.ValidationFailed, "T?p không ???c r?ng.");
    }

    private void ValidateSignature(string extension, string contentType, byte[] bytes)
    {
        var valid = extension == ".pdf" ? bytes.AsSpan().StartsWith("%PDF-"u8) :
            extension == ".doc" ? bytes.Length >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 }) :
            IsDocx(bytes);
        if (!valid) throw AppException.BadRequest(ErrorCodes.ValidationFailed, "N?i dung t?p không kh?p ??nh d?ng.");
        if (bytes.LongLength > options.Value.MaxFileSizeBytes)
            throw AppException.BadRequest(ErrorCodes.ValidationFailed, "T?p v??t quá dung l??ng cho phép.");
    }

    private static bool IsDocx(byte[] bytes)
    {
        if (bytes.Length < 4 || !bytes.AsSpan(0, 4).SequenceEqual("PK\x03\x04"u8)) return false;
        try
        {
            using var archive = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read, leaveOpen: false);
            return archive.GetEntry("[Content_Types].xml") is not null && archive.GetEntry("word/document.xml") is not null;
        }
        catch (InvalidDataException) { return false; }
    }

    private static async Task<byte[]> ReadForValidationAsync(Stream content, long length, CancellationToken ct)
    {
        if (length <= 0 || length > int.MaxValue) throw AppException.BadRequest(ErrorCodes.ValidationFailed, "Dung l??ng t?p không h?p l?.");
        using var memory = new MemoryStream();
        await content.CopyToAsync(memory, ct);
        return memory.ToArray();
    }

    private static ReportDto ToDto(Report? report) => report is null ? new(0, 0, 0, null, []) :
        new(report.Id, report.ClassId, report.StudentGroupId, report.Versions.OrderByDescending(x => x.Version).Select(ToDto).FirstOrDefault(),
            report.Versions.OrderByDescending(x => x.Version).Select(ToDto).ToArray());

    private static ReportVersionDto ToDto(ReportVersion version) => new(version.Id, version.Version, version.UploaderId, version.UploadedAt,
        version.OriginalFileName, version.FileSize, version.ContentType, version.Sha256, version.Reviews.OrderByDescending(x => x.ReviewedAt).ThenByDescending(x => x.Id).Select(ToDto).ToArray());

    private static ReportReviewDto ToDto(ReportReview review) => new(review.Id, review.ReportVersionId, review.ReviewerId,
        review.Reviewer?.FullName ?? "", review.Result, review.Comment, review.ReviewedAt);

    private async Task NotifyUploadAsync(int classId, int groupId, ReportVersion version, CancellationToken ct)
    {
        var group = await db.StudentGroups.AsNoTracking().Where(g => g.Id == groupId && g.ClassId == classId)
            .Select(g => new { g.Name }).SingleOrDefaultAsync(ct);
        if (group is null) return;
        var lecturers = await db.TopicAssignments.AsNoTracking()
            .Where(a => a.StudentGroupId == groupId && a.UnassignedAt == null)
            .SelectMany(a => db.Users.Where(u => u.Id == a.Topic.SupervisorLecturerId && u.IsActive).Select(u => u.Id)
                .Concat(db.LecturerGroupMembers.Where(m => m.GroupId == a.Topic.LecturerGroupId)
                    .Where(m => m.Lecturer.User.IsActive).Select(m => m.LecturerId)))
            .Distinct().ToListAsync(ct);
        var link = $"/lecturer/classes/{classId}?tab=student-groups&groupId={groupId}&managementTab=report&reportVersionId={version.Id}";
        await AddNotificationsSafelyAsync(lecturers, "REPORT_VERSION_SUBMITTED", "Có báo cáo chuyên ?? m?i",
            $"Nhóm \"{group.Name}\" ?ã n?p \"{version.OriginalFileName}\" phiên b?n V{version.Version} lúc {version.UploadedAt:dd/MM/yyyy HH:mm}.", link, version.UploadedAt, ct);
    }

    private async Task NotifyReviewAsync(int classId, int groupId, ReportVersion version, ReportReview review, CancellationToken ct)
    {
        var group = await db.StudentGroups.AsNoTracking().Where(g => g.Id == groupId && g.ClassId == classId)
            .Select(g => new { g.Name }).SingleOrDefaultAsync(ct);
        if (group is null) return;
        var students = await db.StudentGroups.Where(g => g.Id == groupId)
            .SelectMany(g => db.StudentGroupMembers.Where(m => m.GroupId == g.Id && m.LeftAt == null && m.ClassStudent.RemovedAt == null)
                .Select(m => m.StudentId).Concat(new[] { g.LeaderStudentId }))
            .Distinct().ToListAsync(ct);
        var result = review.Result == ReportReviewResult.Pass ? "??t" : "Ch?a ??t";
        var type = review.Result == ReportReviewResult.Pass ? "REPORT_REVIEW_PASS" : "REPORT_REVIEW_NOT_PASS";
        var link = $"/student/classes/{classId}/my-group?tab=report&reportVersionId={version.Id}&reviewId={review.Id}";
        await AddNotificationsSafelyAsync(students, type, $"Báo cáo V{version.Version}: {result}",
            $"Gi?ng viên ?ã ?ánh giá báo cáo \"{version.OriginalFileName}\" c?a nhóm \"{group.Name}\": {result}. Nh?n xét: {review.Comment}", link, review.ReviewedAt, ct);
    }

    private async Task AddNotificationsSafelyAsync(IEnumerable<int> userIds, string type, string title, string content,
        string link, DateTime createdAt, CancellationToken ct)
    {
        try
        {
            var ids = userIds.Distinct().ToArray();
            var existing = await db.Notifications.Where(n => ids.Contains(n.UserId) && n.Type == type && n.Link == link)
                .Select(n => n.UserId).ToListAsync(ct);
            foreach (var userId in ids.Except(existing))
                db.Notifications.Add(new Notification { UserId = userId, Type = type, Title = title, Content = content, Link = link, CreatedAt = createdAt });
            if (ids.Except(existing).Any()) await db.SaveChangesAsync(ct);
        }
        catch (Exception) { foreach (var entry in db.ChangeTracker.Entries<Notification>().Where(e => e.State == EntityState.Added)) entry.State = EntityState.Detached; }
    }
}
