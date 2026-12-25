using System.Data;
using CampusCrew.DTOs;
using CampusCrew.Models;
using CampusCrew.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusCrew.Controllers;

[ApiController]
[Route("api/students")]
public class StudentsController(CampusCrewDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<StudentResponseDto>>> GetAll(CancellationToken ct)
    {
        var students = await db.Students.AsNoTracking().OrderBy(s => s.Id).ToListAsync(ct);
        return Ok(students.Select(ToDto));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<StudentResponseDto>> GetById(int id, CancellationToken ct)
    {
        var student = await db.Students.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, ct);
        return student is null ? NotFound() : Ok(ToDto(student));
    }

    [HttpPost]
    [ProducesResponseType<StudentResponseDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<StudentResponseDto>> Create(CreateStudentDto input, CancellationToken ct)
    {
        var email = input.Email.Trim();
        if (await db.Students.AnyAsync(s => s.Email == email, ct))
            return Problem(statusCode: 409, detail: "This email is already in use.");

        var student = new Student
        {
            FullName = input.FullName.Trim(),
            Email = email,
            University = input.University?.Trim(),
            Major = input.Major?.Trim(),
            Bio = input.Bio?.Trim()
        };
        db.Students.Add(student);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(GetById), new { student.Id }, ToDto(student));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<StudentResponseDto>> Update(int id, UpdateStudentDto input, CancellationToken ct)
    {
        var student = await db.Students.FindAsync([id], ct);
        if (student is null) return NotFound();

        var email = input.Email.Trim();
        if (await db.Students.AnyAsync(s => s.Id != id && s.Email == email, ct))
            return Problem(statusCode: 409, detail: "This email is already in use.");

        student.FullName = input.FullName.Trim();
        student.Email = email;
        student.University = input.University?.Trim();
        student.Major = input.Major?.Trim();
        student.Bio = input.Bio?.Trim();
        student.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return Ok(ToDto(student));
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var student = await db.Students.FindAsync([id], ct);
        if (student is null) return NotFound();

        if (await db.Students.AnyAsync(s => s.Id == id &&
            (s.OwnedProjects.Any() || s.Memberships.Any() || s.Requests.Any()), ct))
            return Problem(statusCode: 409, detail: "The student still owns projects, belongs to a team or has request history.");

        db.Students.Remove(student);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("{id:int}/skills")]
    public async Task<ActionResult<IEnumerable<StudentSkillDto>>> GetSkills(int id, CancellationToken ct)
    {
        if (!await db.Students.AnyAsync(s => s.Id == id, ct)) return NotFound();
        return Ok(await db.StudentSkills.Where(x => x.StudentId == id).OrderBy(x => x.Skill.Name)
            .Select(x => new StudentSkillDto(x.SkillId, x.Skill.Name, x.ProficiencyLevel)).ToListAsync(ct));
    }

    [HttpPut("{id:int}/skills")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ReplaceSkills(int id, UpdateStudentSkillsDto input, CancellationToken ct)
    {
        if (input.Skills.Any(x => x is null))
            return Problem(statusCode: 400, detail: "Skills cannot contain null.");
        var ids = input.Skills.Select(x => x.SkillId).ToHashSet();
        if (ids.Count != input.Skills.Count)
            return Problem(statusCode: 400, detail: "Each skill must appear once.");

        // Serialize whole-list replacements so two simultaneous PUTs cannot merge their lists.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var student = await db.Students.Include(s => s.Skills).SingleOrDefaultAsync(s => s.Id == id, ct);
        if (student is null) return NotFound();
        if (await db.Skills.CountAsync(s => ids.Contains(s.Id), ct) != ids.Count)
            return Problem(statusCode: 400, detail: "One or more skill IDs do not exist.");

        // Update tracked links in place to preserve the original association date.
        var current = student.Skills.ToDictionary(x => x.SkillId);
        db.StudentSkills.RemoveRange(student.Skills.Where(x => !ids.Contains(x.SkillId)).ToList());
        foreach (var item in input.Skills)
        {
            if (!current.TryGetValue(item.SkillId, out var link))
            {
                link = new StudentSkill { SkillId = item.SkillId };
                student.Skills.Add(link);
            }
            link.ProficiencyLevel = item.ProficiencyLevel?.Trim();
        }

        student.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    private static StudentResponseDto ToDto(Student s) =>
        new(s.Id, s.FullName, s.Email, s.University, s.Major, s.Bio, s.CreatedAt, s.UpdatedAt);
}
