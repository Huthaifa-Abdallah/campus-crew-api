using System.ComponentModel.DataAnnotations;

namespace CampusCrew.Models;

// TeamTask avoids a name collision with System.Threading.Tasks.Task in async actions.
public class TeamTask
{
    public int Id { get; set; }
    public int TeamId { get; set; }
    public Team Team { get; set; } = null!;
    [Required, MaxLength(150)] public string Title { get; set; } = "";
    [MaxLength(2000)] public string? Description { get; set; }
    public int? AssignedToStudentId { get; set; }
    public Student? AssignedToStudent { get; set; }
    public WorkStatus Status { get; set; } = WorkStatus.Todo;
    public DateTimeOffset? DueDate { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
