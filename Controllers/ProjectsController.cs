using System.Data;
using CampusCrew.DTOs;
using CampusCrew.Models;
using CampusCrew.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace CampusCrew.Controllers;

[ApiController]
[Route("api/projects")]
public class ProjectsController(CampusCrewDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResultDto<ProjectResponseDto>>> GetAll(
        [FromQuery] ProjectQueryDto filter, CancellationToken ct)
    {
        var offset = (long)(filter.Page - 1) * filter.PageSize;
        if (offset > int.MaxValue)
            return Problem(statusCode: 400, detail: "Page is too large.");

        // Keep this as IQueryable so SQL Server filters and pages before returning any rows.
        var query = db.Projects.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(p => p.Title.Contains(term) || p.Description.Contains(term));
        }
        if (filter.Status is { } status) query = query.Where(p => p.Status == status);
        if (filter.SkillId is { } skillId) query = query.Where(p => p.Skills.Any(s => s.SkillId == skillId));

        var count = await query.CountAsync(ct);
        var projects = await query.Include(p => p.Team).OrderByDescending(p => p.Id)
            .Skip((int)offset).Take(filter.PageSize).ToListAsync(ct);
        var items = projects.Select(p => p.ToProjectResponseDto()).ToList();
        return Ok(new PagedResultDto<ProjectResponseDto>(items, filter.Page, filter.PageSize, count));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProjectResponseDto>> GetById(int id, CancellationToken ct)
    {
        var project = await db.Projects.AsNoTracking().Include(p => p.Team)
            .SingleOrDefaultAsync(p => p.Id == id, ct);
        return project is null ? NotFound() : Ok(project.ToProjectResponseDto());
    }

    [HttpPost]
    [ProducesResponseType<ProjectResponseDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ProjectResponseDto>> CreateProject(CreateProjectDTO input, CancellationToken ct)
    {
        if (!await db.Students.AnyAsync(s => s.Id == input.OwnerId, ct))
            return Problem(statusCode: 400, detail: "Select an existing student as owner.");

        var project = new Project
        {
            Title = input.ProjectName,
            Description = input.ProjectDescription.Trim(),
            TeamSize = input.TeamSize,
            OwnerId = input.OwnerId,
            PictureUrl = input.PictureUrl?.Trim(),
            Team = Team.WithOwner(input.OwnerId)
        };

        // EF inserts all three related rows atomically and propagates the generated IDs.
        db.Projects.Add(project);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(GetById), new { project.Id }, project.ToProjectResponseDto());
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ProjectResponseDto>> UpdateProject(int id, UpdateProjectDto input, CancellationToken ct)
    {
        // Keep membership stable between counting seats and saving a smaller capacity.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var project = await db.Projects.Include(p => p.Team).SingleOrDefaultAsync(p => p.Id == id, ct);
        if (project is null) return NotFound();
        if (project.Team is { } team && await db.TeamMembers.CountAsync(m => m.TeamId == team.Id, ct) > input.TeamSize)
            return Problem(statusCode: 409, detail: "Team size cannot be smaller than the current membership.");

        // The tracked entity retains its original owner, status and creation time.
        project.Title = input.Title;
        project.Description = input.Description.Trim();
        project.TeamSize = input.TeamSize;
        project.PictureUrl = input.PictureUrl?.Trim();
        project.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(project.ToProjectResponseDto());
    }

    [HttpPut("{id:int}/status")]
    public async Task<ActionResult<ProjectResponseDto>> UpdateStatus(int id, UpdateProjectStatusDto input, CancellationToken ct)
    {
        var project = await db.Projects.Include(p => p.Team).SingleOrDefaultAsync(p => p.Id == id, ct);
        if (project is null) return NotFound();
        project.Status = input.Status!.Value;
        project.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return Ok(project.ToProjectResponseDto());
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteProject(int id, CancellationToken ct)
    {
        var project = await db.Projects.FindAsync([id], ct);
        if (project is null) return NotFound();
        // SQL cascades only to this project's links, team, memberships, requests and tasks.
        db.Projects.Remove(project);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("{id:int}/skills")]
    public async Task<ActionResult<IEnumerable<ProjectSkillDto>>> GetSkills(int id, CancellationToken ct)
    {
        if (!await db.Projects.AnyAsync(p => p.Id == id, ct)) return NotFound();
        return Ok(await db.ProjectSkills.Where(x => x.ProjectId == id).OrderBy(x => x.Skill.Name)
            .Select(x => new ProjectSkillDto(x.SkillId, x.Skill.Name, x.SkillCategory)).ToListAsync(ct));
    }

    [HttpPut("{id:int}/skills")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ReplaceSkills(int id, UpdateProjectSkillsDto input, CancellationToken ct)
    {
        if (input.Skills.Any(x => x is null))
            return Problem(statusCode: 400, detail: "Skills cannot contain null.");
        var ids = input.Skills.Select(x => x.SkillId).ToHashSet();
        if (ids.Count != input.Skills.Count)
            return Problem(statusCode: 400, detail: "Choose one category per skill.");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var project = await db.Projects.Include(p => p.Skills).SingleOrDefaultAsync(p => p.Id == id, ct);
        if (project is null) return NotFound();
        if (await db.Skills.CountAsync(s => ids.Contains(s.Id), ct) != ids.Count)
            return Problem(statusCode: 400, detail: "One or more skill IDs do not exist.");

        var current = project.Skills.ToDictionary(x => x.SkillId);
        db.ProjectSkills.RemoveRange(project.Skills.Where(x => !ids.Contains(x.SkillId)).ToList());
        foreach (var item in input.Skills)
        {
            if (!current.TryGetValue(item.SkillId, out var link))
            {
                link = new ProjectSkill { SkillId = item.SkillId };
                project.Skills.Add(link);
            }
            link.SkillCategory = item.SkillCategory!.Value;
        }
        project.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }
}
