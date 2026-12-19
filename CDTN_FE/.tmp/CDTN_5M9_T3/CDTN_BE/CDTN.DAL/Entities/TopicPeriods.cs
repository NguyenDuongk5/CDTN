using CDTN.DAL.Enums;

namespace CDTN.DAL.Entities;

public class TopicPeriod : ITimestamped
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public int OwnerId { get; set; }
    public bool IsPublic { get; set; }
    public int? FacultyId { get; set; }
    public int MaxMember { get; set; }
    public TopicPeriodStatus Status { get; set; } = TopicPeriodStatus.Open;
    public bool AllowProposal { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public User Owner { get; set; } = null!;
    public Faculty? Faculty { get; set; }
    public ICollection<PeriodMember> Members { get; set; } = new List<PeriodMember>();
}

public class PeriodMember
{
    public int Id { get; set; }
    public int PeriodId { get; set; }
    public int UserId { get; set; }
    public PeriodMemberRole MemberRole { get; set; }
    public PeriodMemberStatus Status { get; set; } = PeriodMemberStatus.Joined;
    public DateTime JoinDate { get; set; }
    public DateTime? LeaveDate { get; set; }

    public TopicPeriod Period { get; set; } = null!;
    public User User { get; set; } = null!;
}
