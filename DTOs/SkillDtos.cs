using System.ComponentModel.DataAnnotations;

namespace CampusCrew.DTOs;

public sealed class CreateSkillDto
{
    [Required, MaxLength(80)] public string Name { get; init; } = "";
    [MaxLength(500)] public string? Description { get; init; }
}

public sealed class UpdateSkillDto
{
    [Required, MaxLength(80)] public string Name { get; init; } = "";
    [MaxLength(500)] public string? Description { get; init; }
}

public sealed record SkillResponseDto(int Id, string Name, string? Description, DateTime CreatedAt);
