namespace CampusCrew.Models;

public class Team
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<TeamMember> Members { get; } = new List<TeamMember>();
    public ICollection<TeamRequest> Requests { get; } = new List<TeamRequest>();
    public ICollection<TeamTask> Tasks { get; } = new List<TeamTask>();

    // Call after loading Project and Members under the team's transaction lock.
    public string? EnrollmentConflict(int studentId)
    {
        if (Project.Status is ProjectStatus.Completed or ProjectStatus.Cancelled)
            return "This project is closed.";
        if (Project.OwnerId == studentId || Members.Any(m => m.StudentId == studentId))
            return "The student already belongs to this team.";
        if (Members.Count >= Project.TeamSize)
            return "The team is full.";
        return null;
    }

    // Publishing a project and rebuilding a deleted team follow the same ownership rule.
    public static Team WithOwner(int ownerId) => new()
    {
        Members = { new TeamMember { StudentId = ownerId, Role = TeamRole.Owner } }
    };
}
