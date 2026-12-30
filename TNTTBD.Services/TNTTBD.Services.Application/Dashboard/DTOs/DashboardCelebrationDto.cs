using TNTTBD.Services.Domain.ValueObjects;

namespace TNTTBD.Services.Application.Dashboard.DTOs;

public class DashboardCelebrationDto
{
    public Guid MemberId { get; set; }
    public CelebrationMemberType MemberType { get; set; }
    public FullName FullName { get; set; } = null!;
    public CelebrationType CelebrationType { get; set; }
    public string? SaintName { get; set; }
    public DateOnly Date { get; set; }
    public bool IsToday { get; set; }
    public bool IsSelf { get; set; }
    public string? ClassName { get; set; }
}