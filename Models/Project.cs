using System.ComponentModel.DataAnnotations;

namespace CampusCrew.Models;

public class Project
{
    public int Id { get; set; }
    [Required, StringLength(100, MinimumLength = 3)] public string Title { get; set; } = "";
    [Required, StringLength(2000)] public string Description { get; set; } = "";
    [Range(2, 10)] public int TeamSize { get; set; } = 4;
    public int OwnerId { get; set; }
    public Student Owner { get; set; } = null!;
    public ProjectStatus Status { get; set; } = ProjectStatus.Open;
    [MaxLength(2048)] public string? PictureUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public Team? Team { get; set; }
    public ICollection<ProjectSkill> Skills { get; } = new List<ProjectSkill>();
}
