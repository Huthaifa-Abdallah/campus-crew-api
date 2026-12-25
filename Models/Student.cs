using System.ComponentModel.DataAnnotations;

namespace CampusCrew.Models;

public class Student
{
    public int Id { get; set; }
    [Required, MaxLength(100)] public string FullName { get; set; } = "";
    [Required, MaxLength(254)] public string Email { get; set; } = "";
    [MaxLength(150)] public string? University { get; set; }
    [MaxLength(100)] public string? Major { get; set; }
    [MaxLength(1000)] public string? Bio { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public ICollection<Project> OwnedProjects { get; } = new List<Project>();
    public ICollection<StudentSkill> Skills { get; } = new List<StudentSkill>();
    public ICollection<TeamMember> Memberships { get; } = new List<TeamMember>();
    public ICollection<TeamRequest> Requests { get; } = new List<TeamRequest>();
    public ICollection<TeamTask> AssignedTasks { get; } = new List<TeamTask>();
}
