using System.ComponentModel.DataAnnotations;
using CampusCrew.Models;

namespace CampusCrew.DTOs;

public sealed class CreateTaskDto
{
    [Required, MaxLength(150)] public string Title { get; init; } = "";
    [MaxLength(2000)] public string? Description { get; init; }
    [Range(1, int.MaxValue)] public int? AssignedToStudentId { get; init; }
    public DateTimeOffset? DueDate { get; init; }
}

public sealed class UpdateTaskDto
{
    [Required, MaxLength(150)] public string Title { get; init; } = "";
    [MaxLength(2000)] public string? Description { get; init; }
    public DateTimeOffset? DueDate { get; init; }
}

public sealed class UpdateTaskStatusDto
{
    [Required, EnumDataType(typeof(WorkStatus))] public WorkStatus? Status { get; init; }
}

public sealed class AssignTaskDto
{
    // Explicit null clears the assignment. Missing the property is a malformed request.
    [Range(1, int.MaxValue)] public required int? AssignedToStudentId { get; init; }
}

public sealed record TaskResponseDto(int Id, int TeamId, string Title, string? Description,
    int? AssignedToStudentId, WorkStatus Status, DateTimeOffset? DueDate, DateTime CreatedAt, DateTime? UpdatedAt);
