using System.ComponentModel.DataAnnotations;
using CampusCrew.Models;

namespace CampusCrew.DTOs;

public sealed class CreateTeamRequestDto
{
    [Required, Range(1, int.MaxValue)] public int StudentId { get; init; }
    [MaxLength(1000)] public string? Message { get; init; }
}

public sealed record TeamRequestResponseDto(int Id, int TeamId, int StudentId, string? Message,
    RequestStatus Status, DateTime CreatedAt, DateTime? ReviewedAt);
