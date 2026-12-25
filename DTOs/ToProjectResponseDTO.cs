using CampusCrew.Models;

namespace CampusCrew.DTOs;

public static class DTOExtension
{
    // The controller includes Team before mapping, since a deleted team has no ID to return.
    public static ProjectResponseDto ToProjectResponseDto(this Project p) =>
        new(p.Id, p.Title, p.Description, p.TeamSize, p.Status, p.CreatedAt,
            p.OwnerId, p.Team?.Id, p.PictureUrl, p.UpdatedAt);
}
