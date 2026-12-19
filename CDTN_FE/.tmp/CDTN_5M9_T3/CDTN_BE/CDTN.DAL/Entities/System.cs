namespace CDTN.DAL.Entities;

public class Notification
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Type { get; set; } = null!;
    public string Title { get; set; } = null!;
    public string Content { get; set; } = null!;
    public string? Link { get; set; }
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }
    public DateTime CreatedAt { get; set; }

    public User User { get; set; } = null!;
}

/// <summary>Nhật ký thao tác quan trọng (vd: đổi GV phụ trách chính, gỡ SV khỏi lớp). Chỉ thêm, không sửa/xóa.</summary>
public class AuditLog
{
    public long Id { get; set; }
    public int? ActorUserId { get; set; }
    public string Action { get; set; } = null!;
    public string EntityType { get; set; } = null!;
    public string EntityId { get; set; } = null!;
    public string? Details { get; set; }
    public DateTime CreatedAt { get; set; }

    public User? ActorUser { get; set; }
}
