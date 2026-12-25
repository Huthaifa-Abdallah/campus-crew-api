using CampusCrew.DTOs;
using CampusCrew.Models;
using CampusCrew.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusCrew.Controllers;

[ApiController]
[Route("api/tasks")]
public class TasksController(CampusCrewDbContext db) : ControllerBase
{
    [HttpGet("/api/teams/{teamId:int}/tasks")]
    public async Task<ActionResult<IEnumerable<TaskResponseDto>>> ForTeam(int teamId, CancellationToken ct)
    {
        if (!await db.Teams.AnyAsync(t => t.Id == teamId, ct)) return NotFound();
        var tasks = await db.Tasks.AsNoTracking().Where(t => t.TeamId == teamId).OrderBy(t => t.Id).ToListAsync(ct);
        return Ok(tasks.Select(ToDto));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TaskResponseDto>> GetById(int id, CancellationToken ct)
    {
        var task = await db.Tasks.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id, ct);
        return task is null ? NotFound() : Ok(ToDto(task));
    }

    [HttpPost("/api/teams/{teamId:int}/tasks")]
    [ProducesResponseType<TaskResponseDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TaskResponseDto>> Create(int teamId, CreateTaskDto input, CancellationToken ct)
    {
        if (!await db.Teams.AnyAsync(t => t.Id == teamId, ct))
            return Problem(statusCode: 404, detail: "Team not found.");
        if (input.AssignedToStudentId is int studentId && !await IsMember(teamId, studentId, ct))
            return Problem(statusCode: 400, detail: "The assignee must belong to this team.");

        var task = new TeamTask
        {
            TeamId = teamId,
            Title = input.Title.Trim(),
            Description = input.Description?.Trim(),
            AssignedToStudentId = input.AssignedToStudentId,
            DueDate = input.DueDate?.ToUniversalTime()
        };
        db.Tasks.Add(task);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(GetById), new { task.Id }, ToDto(task));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<TaskResponseDto>> Update(int id, UpdateTaskDto input, CancellationToken ct)
    {
        var task = await db.Tasks.FindAsync([id], ct);
        if (task is null) return NotFound();

        // Editing task text must not undo another member's progress or assignment.
        task.Title = input.Title.Trim();
        task.Description = input.Description?.Trim();
        task.DueDate = input.DueDate?.ToUniversalTime();
        return await SaveEdit(task, ct);
    }

    [HttpPut("{id:int}/status")]
    public async Task<ActionResult<TaskResponseDto>> UpdateStatus(int id, UpdateTaskStatusDto input, CancellationToken ct)
    {
        var task = await db.Tasks.FindAsync([id], ct);
        if (task is null) return NotFound();
        task.Status = input.Status!.Value;
        return await SaveEdit(task, ct);
    }

    [HttpPut("{id:int}/assignee")]
    public async Task<ActionResult<TaskResponseDto>> Assign(int id, AssignTaskDto input, CancellationToken ct)
    {
        var task = await db.Tasks.FindAsync([id], ct);
        if (task is null) return NotFound();
        if (input.AssignedToStudentId is int studentId && !await IsMember(task.TeamId, studentId, ct))
            return Problem(statusCode: 400, detail: "The assignee must belong to this team.");

        task.AssignedToStudentId = input.AssignedToStudentId;
        return await SaveEdit(task, ct);
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var task = await db.Tasks.FindAsync([id], ct);
        if (task is null) return NotFound();
        db.Tasks.Remove(task);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    // The check gives a useful 400. The composite foreign key also covers concurrent removals.
    private Task<bool> IsMember(int teamId, int studentId, CancellationToken ct) =>
        db.TeamMembers.AnyAsync(m => m.TeamId == teamId && m.StudentId == studentId, ct);

    private async Task<ActionResult<TaskResponseDto>> SaveEdit(TeamTask task, CancellationToken ct)
    {
        task.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return Ok(ToDto(task));
    }

    private static TaskResponseDto ToDto(TeamTask t) =>
        new(t.Id, t.TeamId, t.Title, t.Description, t.AssignedToStudentId,
            t.Status, t.DueDate, t.CreatedAt, t.UpdatedAt);
}
