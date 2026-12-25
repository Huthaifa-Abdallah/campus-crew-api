using System.ComponentModel.DataAnnotations;

namespace CampusCrew.Models;

public class StudentSkill
{
    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public int SkillId { get; set; }
    public Skill Skill { get; set; } = null!;
    [MaxLength(50)] public string? ProficiencyLevel { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
