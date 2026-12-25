using System.ComponentModel.DataAnnotations;

namespace CampusCrew.Models;

public class Skill
{
    public int Id { get; set; }
    [Required, MaxLength(80)] public string Name { get; set; } = "";
    [MaxLength(500)] public string? Description { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<StudentSkill> Students { get; } = new List<StudentSkill>();
    public ICollection<ProjectSkill> Projects { get; } = new List<ProjectSkill>();
}
