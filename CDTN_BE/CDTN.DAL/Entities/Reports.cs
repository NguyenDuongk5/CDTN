using CDTN.DAL.Enums;

namespace CDTN.DAL.Entities;

public class Report : ITimestamped
{
    public int Id { get; set; }
    public int ClassId { get; set; }
    public int StudentGroupId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public TopicClass Class { get; set; } = null!;
    public StudentGroup StudentGroup { get; set; } = null!;
    public ICollection<ReportVersion> Versions { get; set; } = new List<ReportVersion>();
}

public class ReportVersion : ITimestamped
{
    public int Id { get; set; }
    public int ReportId { get; set; }
    public int Version { get; set; }
    public int UploaderId { get; set; }
    public DateTime UploadedAt { get; set; }
    public string OriginalFileName { get; set; } = null!;
    public string StoredFileName { get; set; } = null!;
    public string StoragePath { get; set; } = null!;
    public long FileSize { get; set; }
    public string ContentType { get; set; } = null!;
    public string Sha256 { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Report Report { get; set; } = null!;
    public User Uploader { get; set; } = null!;
    public ICollection<ReportReview> Reviews { get; set; } = new List<ReportReview>();
}

public class ReportReview : ITimestamped
{
    public int Id { get; set; }
    public int ReportVersionId { get; set; }
    public int ReviewerId { get; set; }
    public ReportReviewResult Result { get; set; }
    public string Comment { get; set; } = null!;
    public DateTime ReviewedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public ReportVersion ReportVersion { get; set; } = null!;
    public User Reviewer { get; set; } = null!;
}
