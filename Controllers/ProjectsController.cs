using CampusCrew.DTOs;
using CampusCrew.Models;
using CampusCrew.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusCrew.Controllers
{
    // [ApiController] enables API-specific behavior such as automatic binding and validation responses.
    // [controller] in the route is replaced with the controller name without the "Controller" suffix.
    [ApiController]
    [Route("api/[controller]")]
    public class ProjectsController : ControllerBase
    {
        // The database context is injected by ASP.NET Core (registered in Program.cs).
        private readonly CampusCrewDbContext _context;

        public ProjectsController(CampusCrewDbContext context)
        {
            _context = context;
        }

        // GET /api/projects: read all projects and return only the fields intended for API clients.
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ProjectResponseDto>>> GetAll()
        {
            var projects = await _context.Projects
                // This is a read-only query, so EF Core does not need to track each result for later updates.
                .AsNoTracking()
                // Project the database entities into response DTOs instead of exposing the entity directly.
                .Select(project => new ProjectResponseDto(
                    project.Id,
                    project.Title,
                    project.Description,
                    project.TeamSize,
                    project.Status,
                    project.CreatedAt))
                // Execute the database query asynchronously and collect the results into a list.
                .ToListAsync();

            return Ok(projects); // HTTP 200 with the list in the response body.
        }

        // GET /api/projects/42: find one project by its integer ID.
        [HttpGet("{id:int}")]
        public async Task<ActionResult<ProjectResponseDto>> GetById(int id)
        {
            var project = await _context.Projects
                .AsNoTracking()
                // Keep only the row whose primary key matches the route parameter.
                .Where(project => project.Id == id)
                // Shape the result before it leaves the database query.
                .Select(project => new ProjectResponseDto(
                    project.Id,
                    project.Title,
                    project.Description,
                    project.TeamSize,
                    project.Status,
                    project.CreatedAt))
                // Return null when there is no matching row rather than throwing an exception.
                .FirstOrDefaultAsync();

            if (project is null)
            {
                return NotFound(); // HTTP 404 tells the client that this ID does not exist.
            }

            return Ok(project); // HTTP 200 with the matching project.
        }

        // POST /api/projects: accept client input, validate it, save a new entity, then return its public shape.
        [HttpPost]
        public async Task<ActionResult<ProjectResponseDto>> CreateProject(CreateProjectDTO request)
        {
            // Convert the incoming DTO (client-facing shape) into the entity EF Core stores in the database.
            var project = new Project
            {
                Title = request.ProjectName,
                Description = request.ProjectDescription.Trim(),
                TeamSize = request.TeamSize,
                CreatedAt = DateTime.UtcNow, // Store timestamps in UTC to avoid local-time ambiguity.
                Status = "OPEN",
                OwnerId = 1 // Temporary practice value; a real app would use the signed-in user's ID.
            };

            _context.Projects.Add(project);
            await _context.SaveChangesAsync();

            // SaveChanges populates generated values such as the new database ID.
            var response = ToResponseDto(project);
            // HTTP 201 means a resource was created; the Location header points to its GET endpoint.
            return CreatedAtAction(nameof(GetById), new { id = project.Id }, response);
        }

        [HttpPut("{id:int}")]
        public async Task<ActionResult<ProjectResponseDto>> UpdateProject(
            int id, UpdateProjectDto request, CancellationToken cancellationToken)
        {
            // FindAsync loads a tracked entity. SaveChanges detects edits without calling Update.
            var project = await _context.Projects.FindAsync([id], cancellationToken);
            if (project is null)
            {
                return NotFound();
            }

            // Explicit assignments protect server-managed fields even if extra JSON keys arrive.
            project.Title = request.Title;
            project.Description = request.Description.Trim();
            project.TeamSize = request.TeamSize;
            project.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);
            return Ok(ToResponseDto(project));
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteProject(int id, CancellationToken cancellationToken)
        {
            var project = await _context.Projects.FindAsync([id], cancellationToken);
            if (project is null)
            {
                return NotFound();
            }

            // Remove marks the tracked row as Deleted. The SQL runs when we save.
            _context.Projects.Remove(project);
            await _context.SaveChangesAsync(cancellationToken);
            return NoContent();
        }

        // Both write actions return the same public fields as the read queries.
        private static ProjectResponseDto ToResponseDto(Project project)
        {
            return new ProjectResponseDto(
                project.Id,
                project.Title,
                project.Description,
                project.TeamSize,
                project.Status,
                project.CreatedAt);
        }
    }
}

