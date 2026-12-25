using System.ComponentModel.DataAnnotations;

namespace CampusCrew.DTOs;

public sealed class CreateStudentDto
{
    [Required, MaxLength(100)] public string FullName { get; init; } = "";
    [Required, EmailAddress, MaxLength(254)] public string Email { get; init; } = "";
    [MaxLength(150)] public string? University { get; init; }
    [MaxLength(100)] public string? Major { get; init; }
    [MaxLength(1000)] public string? Bio { get; init; }
}

public sealed class UpdateStudentDto
{
    [Required, MaxLength(100)] public string FullName { get; init; } = "";
    [Required, EmailAddress, MaxLength(254)] public string Email { get; init; } = "";
    [MaxLength(150)] public string? University { get; init; }
    [MaxLength(100)] public string? Major { get; init; }
    [MaxLength(1000)] public string? Bio { get; init; }
}

public sealed record StudentResponseDto(int Id, string FullName, string Email, string? University,
    string? Major, string? Bio, DateTime CreatedAt, DateTime? UpdatedAt);

public sealed class UpdateStudentSkillsDto
{
    // Missing skills is a bad request. An explicit empty array clears the list.
    [Required] public List<StudentSkillInputDto> Skills { get; init; } = null!;
}

public sealed class StudentSkillInputDto
{
    [Required, Range(1, int.MaxValue)] public int SkillId { get; init; }
    [MaxLength(50)] public string? ProficiencyLevel { get; init; }
}

public sealed record StudentSkillDto(int SkillId, string Name, string? ProficiencyLevel);
