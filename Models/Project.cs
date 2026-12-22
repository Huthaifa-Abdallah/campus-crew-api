using System.ComponentModel.DataAnnotations;

namespace CampusCrew.Models;

// EF Core treats this class as a database entity and maps its properties to columns in the Projects table.
public class Project
{
    [Required]
    public int Id { get; set; } // Primary key; the database normally generates this value.

    [StringLength(100)] // Limit the stored title length.
    [Required]
    public string Title { get; set; } = string.Empty;

    [StringLength(2000)] // Limit the stored description length.
    public string Description { get; set; } = string.Empty;

    // Range validates input when model validation runs. It does not create a SQL constraint.
    [Range(2, 10)]
    public int TeamSize { get; set; } = 4;

    [Required]
    public int OwnerId { get; set; } // Identifies who owns the project; creation currently assigns a temporary fixed ID.

    [Required]
    public string Status { get; set; } = "Open"; // Current lifecycle state, such as open for new members.

    [Required]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow; // UTC creation time.

    public DateTime? UpdatedAt { get; set; } // Nullable because a project may not have been edited yet.

}

