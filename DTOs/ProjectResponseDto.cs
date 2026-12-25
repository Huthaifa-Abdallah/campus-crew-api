using CampusCrew.Models;

namespace CampusCrew.DTOs;

public sealed record ProjectResponseDto(int Id, string Title, string Description, int TeamSize,
    ProjectStatus Status, DateTime CreatedAt, int OwnerId, int? TeamId, string? PictureUrl, DateTime? UpdatedAt);
