namespace CampusCrew.DTOs;

// The response DTO is the public representation returned by the API.
// It intentionally omits internal fields such as OwnerId and UpdatedAt.
public sealed record ProjectResponseDto(
    int Id,
    string Title,
    string Description,
    int TeamSize,
    string Status,
    DateTime CreatedAt
    );
