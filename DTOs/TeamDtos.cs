using System.ComponentModel.DataAnnotations;
using CampusCrew.Models;

namespace CampusCrew.DTOs;

public sealed class CreateTeamDto
{
    [Required, Range(1, int.MaxValue)] public int ProjectId { get; init; }
}

public sealed class AddTeamMemberDto
{
    [Required, Range(1, int.MaxValue)] public int StudentId { get; init; }
}

public sealed record TeamResponseDto(int Id, int ProjectId, string ProjectTitle,
    int TeamSize, int MemberCount, DateTime CreatedAt);

public sealed record TeamMemberResponseDto(int TeamId, int StudentId, string FullName,
    TeamRole Role, DateTime JoinedAt);
