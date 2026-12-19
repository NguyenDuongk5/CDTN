namespace CDTN.DAL.Entities;

/// <summary>Khoa quản lý giảng viên và sinh viên.</summary>
public class Faculty : ITimestamped
{
    public int Id { get; set; }
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public ICollection<User> Users { get; set; } = new List<User>();
}
