using System.Data;
using CampusCrew.DTOs;
using CampusCrew.Models;
using CampusCrew.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusCrew.Controllers;

[ApiController]
[Route("api/teams")]
public class TeamsController(CampusCrewDbContext db) : ControllerBase
{
    // Project the count in SQL instead of loading every member to render a list of teams.
    private static IQueryable<TeamResponseDto> Summaries(IQueryable<Team> teams) =>
        teams.AsNoTracking().OrderBy(t => t.Id).Select(t =>
            new TeamResponseDto(t.Id, t.ProjectId, t.Project.Title, t.Project.TeamSize, t.Members.Count, t.CreatedAt));

    [HttpGet]
    public async Task<ActionResult<IEnumerable<TeamResponseDto>>> GetAll(CancellationToken ct) =>
        Ok(await Summaries(db.Teams).ToListAsync(ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TeamResponseDto>> GetById(int id, CancellationToken ct)
    {
        var team = await Summaries(db.Teams.Where(t => t.Id == id)).SingleOrDefaultAsync(ct);
        return team is null ? NotFound() : Ok(team);
    }

    [HttpGet("{id:int}/members")]
    public async Task<ActionResult<IEnumerable<TeamMemberResponseDto>>> GetMembers(int id, CancellationToken ct)
    {
        if (!await db.Teams.AnyAsync(t => t.Id == id, ct)) return NotFound();
        return Ok(await db.TeamMembers.Where(m => m.TeamId == id).OrderBy(m => m.JoinedAt)
            .Select(m => new TeamMemberResponseDto(m.TeamId, m.StudentId, m.Student.FullName,
                m.Role, m.JoinedAt)).ToListAsync(ct));
    }

    [HttpPost]
    [ProducesResponseType<TeamResponseDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TeamResponseDto>> Create(CreateTeamDto input, CancellationToken ct)
    {
        // Publishing already creates a team. This endpoint restores one after explicit deletion.
        var project = await db.Projects.Include(p => p.Team).SingleOrDefaultAsync(p => p.Id == input.ProjectId, ct);
        if (project is null)
            return Problem(statusCode: 404, detail: "Project not found.");
        if (project.Team is not null)
            return Problem(statusCode: 409, detail: "This project already has a team.");

        var team = Team.WithOwner(project.OwnerId);
        project.Team = team;
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(GetById), new { team.Id },
            new TeamResponseDto(team.Id, project.Id, project.Title, project.TeamSize, 1, team.CreatedAt));
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var team = await db.Teams.FindAsync([id], ct);
        if (team is null) return NotFound();
        db.Teams.Remove(team);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("{id:int}/members")]
    [ProducesResponseType<TeamMemberResponseDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TeamMemberResponseDto>> AddMember(int id, AddTeamMemberDto input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var team = await db.LockTeamAsync(id, ct);
        if (team is null) return NotFound();
        var student = await db.Students.FindAsync([input.StudentId], ct);
        if (student is null)
            return Problem(statusCode: 404, detail: "Student not found.");
        if (team.EnrollmentConflict(student.Id) is { } reason)
            return Problem(statusCode: 409, detail: reason);

        // A direct addition must not leave a pending application behind.
        if (await db.TeamRequests.AnyAsync(r => r.TeamId == id && r.StudentId == student.Id &&
            r.Status == RequestStatus.Pending, ct))
            return Problem(statusCode: 409, detail: "Review the pending request before directly adding this student.");

        var member = new TeamMember { TeamId = id, StudentId = student.Id };
        db.TeamMembers.Add(member);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return CreatedAtAction(nameof(GetMembers), new { id },
            new TeamMemberResponseDto(id, student.Id, student.FullName, member.Role, member.JoinedAt));
    }

    [HttpDelete("{id:int}/members/{studentId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveMember(int id, int studentId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var team = await db.LockTeamAsync(id, ct);
        var member = team?.Members.SingleOrDefault(m => m.StudentId == studentId);
        if (member is null) return NotFound();
        if (member.Role == TeamRole.Owner)
            return Problem(statusCode: 409, detail: "The project owner must stay on the team.");

        // ExecuteUpdate runs immediately. The transaction also rolls it back if removal fails.
        var now = DateTime.UtcNow;
        await db.Tasks.Where(t => t.TeamId == id && t.AssignedToStudentId == studentId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(t => t.AssignedToStudentId, (int?)null)
                .SetProperty(t => t.UpdatedAt, now), ct);
        db.TeamMembers.Remove(member);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }
}
