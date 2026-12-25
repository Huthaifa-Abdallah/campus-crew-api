using System.Data;
using CampusCrew.DTOs;
using CampusCrew.Models;
using CampusCrew.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusCrew.Controllers;

[ApiController]
[Route("api/team-requests")]
public class TeamRequestsController(CampusCrewDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<TeamRequestResponseDto>>> GetAll(CancellationToken ct) =>
        Ok(await ListAsync(db.TeamRequests, ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TeamRequestResponseDto>> GetById(int id, CancellationToken ct)
    {
        var request = await db.TeamRequests.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct);
        return request is null ? NotFound() : Ok(ToDto(request));
    }

    [HttpGet("/api/students/{studentId:int}/team-requests")]
    public async Task<ActionResult<IEnumerable<TeamRequestResponseDto>>> ForStudent(int studentId, CancellationToken ct)
    {
        if (!await db.Students.AnyAsync(s => s.Id == studentId, ct)) return NotFound();
        return Ok(await ListAsync(db.TeamRequests.Where(r => r.StudentId == studentId), ct));
    }

    [HttpGet("/api/teams/{teamId:int}/requests")]
    public async Task<ActionResult<IEnumerable<TeamRequestResponseDto>>> ForTeam(int teamId, CancellationToken ct)
    {
        if (!await db.Teams.AnyAsync(t => t.Id == teamId, ct)) return NotFound();
        return Ok(await ListAsync(db.TeamRequests.Where(r => r.TeamId == teamId), ct));
    }

    [HttpPost("/api/teams/{teamId:int}/requests")]
    [ProducesResponseType<TeamRequestResponseDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TeamRequestResponseDto>> Create(
        int teamId, CreateTeamRequestDto input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var team = await db.LockTeamAsync(teamId, ct);
        if (team is null) return NotFound();
        if (!await db.Students.AnyAsync(s => s.Id == input.StudentId, ct))
            return Problem(statusCode: 404, detail: "Student not found.");
        if (team.EnrollmentConflict(input.StudentId) is { } reason)
            return Problem(statusCode: 409, detail: reason);
        if (await db.TeamRequests.AnyAsync(r => r.TeamId == teamId && r.StudentId == input.StudentId &&
            r.Status != RequestStatus.Rejected, ct))
            return Problem(statusCode: 409, detail: "This student already has a pending or accepted application.");

        var request = new TeamRequest { TeamId = teamId, StudentId = input.StudentId, Message = input.Message?.Trim() };
        db.TeamRequests.Add(request);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return CreatedAtAction(nameof(GetById), new { request.Id }, ToDto(request));
    }

    // Development only. A future authenticated owner check belongs before review.
    [HttpPut("{id:int}/accept")]
    public Task<ActionResult<TeamRequestResponseDto>> Accept(int id, CancellationToken ct) =>
        Review(id, RequestStatus.Accepted, ct);

    [HttpPut("{id:int}/reject")]
    public Task<ActionResult<TeamRequestResponseDto>> Reject(int id, CancellationToken ct) =>
        Review(id, RequestStatus.Rejected, ct);

    private async Task<ActionResult<TeamRequestResponseDto>> Review(
        int id, RequestStatus decision, CancellationToken ct)
    {
        // Resolve the team first so all enrollment operations take locks in the same order.
        var teamId = await db.TeamRequests.Where(r => r.Id == id).Select(r => (int?)r.TeamId).SingleOrDefaultAsync(ct);
        if (teamId is null) return NotFound();

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var team = await db.LockTeamAsync(teamId.Value, ct);
        if (team is null) return NotFound();

        // Re-read after waiting for the lock. Another review may have just finished.
        var request = await db.TeamRequests.FindAsync([id], ct);
        if (request is null) return NotFound();
        if (request.Status != RequestStatus.Pending)
            return Problem(statusCode: 409, detail: "This request has already been reviewed.");

        if (decision == RequestStatus.Accepted)
        {
            if (team.EnrollmentConflict(request.StudentId) is { } reason)
                return Problem(statusCode: 409, detail: reason);
            db.TeamMembers.Add(new TeamMember { TeamId = team.Id, StudentId = request.StudentId });
        }

        // Either both the decision and the membership persist, or neither does.
        request.Status = decision;
        request.ReviewedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(ToDto(request));
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var request = await db.TeamRequests.FindAsync([id], ct);
        if (request is null) return NotFound();
        if (request.Status == RequestStatus.Accepted &&
            await db.TeamMembers.AnyAsync(m => m.TeamId == request.TeamId && m.StudentId == request.StudentId, ct))
            return Problem(statusCode: 409, detail: "Remove the member before deleting their accepted application.");

        db.TeamRequests.Remove(request);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static async Task<IEnumerable<TeamRequestResponseDto>> ListAsync(IQueryable<TeamRequest> query, CancellationToken ct)
    {
        var requests = await query.AsNoTracking().OrderByDescending(r => r.Id).ToListAsync(ct);
        return requests.Select(ToDto);
    }

    private static TeamRequestResponseDto ToDto(TeamRequest r) =>
        new(r.Id, r.TeamId, r.StudentId, r.Message, r.Status, r.CreatedAt, r.ReviewedAt);
}
