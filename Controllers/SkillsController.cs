using CampusCrew.DTOs;
using CampusCrew.Models;
using CampusCrew.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusCrew.Controllers;

[ApiController]
[Route("api/skills")]
public class SkillsController(CampusCrewDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<SkillResponseDto>>> GetAll(CancellationToken ct)
    {
        var skills = await db.Skills.AsNoTracking().OrderBy(s => s.Name).ToListAsync(ct);
        return Ok(skills.Select(ToDto));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<SkillResponseDto>> GetById(int id, CancellationToken ct)
    {
        var skill = await db.Skills.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, ct);
        return skill is null ? NotFound() : Ok(ToDto(skill));
    }

    [HttpPost]
    [ProducesResponseType<SkillResponseDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<SkillResponseDto>> Create(CreateSkillDto input, CancellationToken ct)
    {
        var name = input.Name.Trim();
        if (await db.Skills.AnyAsync(s => s.Name == name, ct))
            return Problem(statusCode: 409, detail: "A skill with this name already exists.");

        var skill = new Skill { Name = name, Description = input.Description?.Trim() };
        db.Skills.Add(skill);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(GetById), new { skill.Id }, ToDto(skill));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<SkillResponseDto>> Update(int id, UpdateSkillDto input, CancellationToken ct)
    {
        var skill = await db.Skills.FindAsync([id], ct);
        if (skill is null) return NotFound();

        var name = input.Name.Trim();
        if (await db.Skills.AnyAsync(s => s.Id != id && s.Name == name, ct))
            return Problem(statusCode: 409, detail: "A skill with this name already exists.");

        skill.Name = name;
        skill.Description = input.Description?.Trim();
        await db.SaveChangesAsync(ct);
        return Ok(ToDto(skill));
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var skill = await db.Skills.FindAsync([id], ct);
        if (skill is null) return NotFound();
        if (await db.Skills.AnyAsync(s => s.Id == id && (s.Students.Any() || s.Projects.Any()), ct))
            return Problem(statusCode: 409, detail: "Remove this skill from students and projects first.");

        db.Skills.Remove(skill);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static SkillResponseDto ToDto(Skill s) => new(s.Id, s.Name, s.Description, s.CreatedAt);
}
