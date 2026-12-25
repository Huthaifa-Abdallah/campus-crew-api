using System.ComponentModel.DataAnnotations;

namespace CampusCrew.DTOs;

// Only client-editable fields belong here. The server controls ownership and timestamps.
public sealed class UpdateProjectDto
{
    private string _title = string.Empty;

    // Normalize before validation so padding cannot satisfy the minimum length.
    [Required, StringLength(100, MinimumLength = 3)]
    public string Title
    {
        get => _title;
        init => _title = value?.Trim() ?? string.Empty;
    }

    [Required, StringLength(2000)]
    public string Description { get; init; } = string.Empty;

    [Required, Range(2, 10)]
    public int TeamSize { get; init; }

    [Url, MaxLength(2048)] public string? PictureUrl { get; init; }
}
