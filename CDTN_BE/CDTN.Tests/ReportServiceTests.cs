using System.Text;
using CDTN.BLL.Common;
using CDTN.BLL.Reports;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.Extensions.Options;

namespace CDTN.Tests;

public sealed class ReportServiceTests
{
    [Fact(DisplayName = "REPORT-001 tr??ng nhóm upload PDF t?o phiên b?n V1")]
    public async Task Leader_upload_creates_first_version()
    {
        await using var db = TestHelpers.NewDb();
        db.StudentGroups.Add(new StudentGroup { Id = 10, ClassId = 3, Name = "G1", LeaderStudentId = 7 });
        await db.SaveChangesAsync();
        var storage = new MemoryReportStorage();
        var service = Create(db, storage, 7, UserRole.Student);

        var result = await service.UploadAsync(3, 10, new MemoryStream(Encoding.ASCII.GetBytes("%PDF-1.7\nbody")),
            "bao-cao.pdf", "application/pdf", 13);

        Assert.Equal(1, result.LatestVersion!.Version);
        Assert.Equal("bao-cao.pdf", result.LatestVersion.OriginalFileName);
        Assert.Single(result.Versions);
        Assert.Equal("test.pdf", storage.LastStoredFileName);
    }

    [Fact(DisplayName = "REPORT-002 file extension và magic bytes không kh?p b? t? ch?i")]
    public async Task Invalid_signature_is_rejected()
    {
        await using var db = TestHelpers.NewDb();
        db.StudentGroups.Add(new StudentGroup { Id = 10, ClassId = 3, Name = "G1", LeaderStudentId = 7 });
        await db.SaveChangesAsync();
        var service = Create(db, new MemoryReportStorage(), 7, UserRole.Student);

        var error = await Assert.ThrowsAsync<AppException>(() => service.UploadAsync(3, 10,
            new MemoryStream(Encoding.ASCII.GetBytes("not-a-pdf")), "bao-cao.pdf", "application/pdf", 10));

        Assert.Equal(400, error.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, error.Code);
    }

    [Fact(DisplayName = "REPORT-003 thành viên không ph?i tr??ng nhóm không ???c upload")]
    public async Task Non_leader_is_rejected()
    {
        await using var db = TestHelpers.NewDb();
        db.StudentGroups.Add(new StudentGroup { Id = 10, ClassId = 3, Name = "G1", LeaderStudentId = 7 });
        await db.SaveChangesAsync();
        var service = Create(db, new MemoryReportStorage(), 8, UserRole.Student);

        var error = await Assert.ThrowsAsync<AppException>(() => service.UploadAsync(3, 10,
            new MemoryStream(Encoding.ASCII.GetBytes("%PDF-1.7")), "bao-cao.pdf", "application/pdf", 8));

        Assert.Equal(403, error.StatusCode);
    }

    [Fact(DisplayName = "REPORT-004 thành viên th??ng không ???c upload dù ?ang ? trong nhóm")]
    public async Task Active_member_is_rejected()
    {
        await using var db = TestHelpers.NewDb();
        db.StudentGroups.Add(new StudentGroup
        {
            Id = 10, ClassId = 3, Name = "G1", LeaderStudentId = 7,
            Members = { new StudentGroupMember { ClassId = 3, GroupId = 10, StudentId = 8 } }
        });
        await db.SaveChangesAsync();
        var service = Create(db, new MemoryReportStorage(), 8, UserRole.Student);

        var error = await Assert.ThrowsAsync<AppException>(() => service.UploadAsync(3, 10,
            new MemoryStream(Encoding.ASCII.GetBytes("%PDF-1.7")), "bao-cao.pdf", "application/pdf", 8));

        Assert.Equal(403, error.StatusCode);
    }

    [Fact(DisplayName = "REPORT-005 phiên b?n ?ã PASS không khóa upload phiên b?n m?i")]
    public async Task Passed_latest_version_does_not_lock_upload()
    {
        await using var db = TestHelpers.NewDb();
        db.StudentGroups.Add(new StudentGroup { Id = 10, ClassId = 3, Name = "G1", LeaderStudentId = 7 });
        var report = new Report { Id = 1, ClassId = 3, StudentGroupId = 10 };
        var version = new ReportVersion { Id = 1, ReportId = 1, Report = report, Version = 1, UploaderId = 7,
            OriginalFileName = "old.pdf", StoredFileName = "old.pdf", StoragePath = "old.pdf", FileSize = 8,
            ContentType = "application/pdf", Sha256 = "hash" };
        report.Versions.Add(version);
        db.Reports.Add(report);
        db.ReportReviews.Add(new ReportReview { ReportVersionId = 1, ReportVersion = version, ReviewerId = 2,
            Result = ReportReviewResult.Pass, Comment = "??t" });
        await db.SaveChangesAsync();
        var service = Create(db, new MemoryReportStorage(), 7, UserRole.Student);

        var result = await service.UploadAsync(3, 10,
            new MemoryStream(Encoding.ASCII.GetBytes("%PDF-1.7")), "new.pdf", "application/pdf", 8);

        Assert.Equal(2, result.LatestVersion!.Version);
        Assert.Equal(2, result.Versions.Count);
    }

    [Fact(DisplayName = "REPORT-006 upload liên ti?p t?o l?ch s? phiên b?n t?ng d?n")]
    public async Task Repeated_uploads_create_immutable_versions()
    {
        await using var db = TestHelpers.NewDb();
        db.StudentGroups.Add(new StudentGroup { Id = 10, ClassId = 3, Name = "G1", LeaderStudentId = 7 });
        await db.SaveChangesAsync();
        var service = Create(db, new MemoryReportStorage(), 7, UserRole.Student);

        for (var i = 1; i <= 4; i++)
        {
            var result = await service.UploadAsync(3, 10,
                new MemoryStream(Encoding.ASCII.GetBytes("%PDF-1.7")), $"v{i}.pdf", "application/pdf", 8);
            Assert.Equal(i, result.LatestVersion!.Version);
            Assert.Equal(i, result.Versions.Count);
        }

        var report = await service.GetAsync(3, 10);
        Assert.Equal(new[] { 4, 3, 2, 1 }, report.Versions.Select(x => x.Version));
        Assert.Equal(new[] { "v4.pdf", "v3.pdf", "v2.pdf", "v1.pdf" }, report.Versions.Select(x => x.OriginalFileName));
    }

    private static ReportService Create(AppDbContext db, IReportFileStorage storage, int userId, UserRole role) =>
        new(db, new FakeCurrentUser(userId, role), storage,
            Options.Create(new ReportOptions { MaxFileSizeBytes = 1024 * 1024, StorageRoot = Path.Combine(Path.GetTempPath(), "cdtn-report-tests") }),
            new FakeClock(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)));

    private sealed class FakeCurrentUser(int userId, UserRole role) : ICurrentUser
    {
        public bool IsAuthenticated => true;
        public int UserId => userId;
        public UserRole Role => role;
    }

    private sealed class MemoryReportStorage : IReportFileStorage
    {
        public string LastStoredFileName { get; private set; } = "";
        public Task<StoredReportFile> SaveAsync(Stream content, string extension, CancellationToken ct = default)
        {
            LastStoredFileName = "test" + extension;
            return Task.FromResult(new StoredReportFile(LastStoredFileName, LastStoredFileName, content.Length, "hash"));
        }
        public Task<Stream> OpenReadAsync(string relativePath, CancellationToken ct = default) =>
            Task.FromResult<Stream>(new MemoryStream());
        public Task DeleteAsync(string relativePath, CancellationToken ct = default) => Task.CompletedTask;
    }
}
