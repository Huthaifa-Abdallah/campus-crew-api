using System.ComponentModel.DataAnnotations;
using CampusCrew.Models;

namespace CampusCrew.DTOs;

public sealed class UpdateProjectStatusDto
{
    [Required, EnumDataType(typeof(ProjectStatus))] public ProjectStatus? Status { get; init; }
}

public sealed class UpdateProjectSkillsDto
{
    [Required] public List<ProjectSkillInputDto> Skills { get; init; } = null!;
}

public sealed class ProjectSkillInputDto
{
    [Required, Range(1, int.MaxValue)] public int SkillId { get; init; }
    [Required, EnumDataType(typeof(SkillCategory))] public SkillCategory? SkillCategory { get; init; }
}

public sealed record ProjectSkillDto(int SkillId, string Name, SkillCategory SkillCategory);

public sealed class ProjectQueryDto
{
    [MaxLength(200)] public string? Search { get; init; }
    [EnumDataType(typeof(ProjectStatus))] public ProjectStatus? Status { get; init; }
    [Range(1, int.MaxValue)] public int? SkillId { get; init; }
    [Range(1, int.MaxValue)] public int Page { get; init; } = 1;
    [Range(1, 100)] public int PageSize { get; init; } = 20;
}
