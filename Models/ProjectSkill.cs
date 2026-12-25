namespace CampusCrew.Models;

public class ProjectSkill
{
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public int SkillId { get; set; }
    public Skill Skill { get; set; } = null!;
    public SkillCategory SkillCategory { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
