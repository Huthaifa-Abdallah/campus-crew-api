using System.ComponentModel.DataAnnotations;

namespace CampusCrew.DTOs;

// Only client-editable fields belong here. OwnerId is a development input and proves no identity.
public sealed class CreateProjectDTO
{
    private string _title = string.Empty;

    // Normalize before validation so padding cannot satisfy the minimum length.
    [Required, StringLength(100, MinimumLength = 3)]
    public string ProjectName
    {
        get => _title;
        init => _title = value?.Trim() ?? string.Empty;
    }

    [Required, StringLength(2000)]
    public string ProjectDescription { get; init; } = string.Empty;

    [Required, Range(2, 10)]
    public int TeamSize { get; init; }

    // The original POST used owner 1. Existing clients may omit the ID if that profile exists.
    [Range(1, int.MaxValue)] public int OwnerId { get; init; } = 1;

    [Url, MaxLength(2048)] public string? PictureUrl { get; init; }
}
