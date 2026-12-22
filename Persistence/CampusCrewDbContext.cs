using CampusCrew.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusCrew.Persistence
{
    // DbContext is EF Core's unit of work: it tracks entity changes and translates LINQ into database queries.
    public class CampusCrewDbContext : DbContext
    {
        // ASP.NET Core supplies the configured options (including the SQL Server connection) through dependency injection.
        public CampusCrewDbContext(DbContextOptions<CampusCrewDbContext> options)
            : base(options)
        {
        }

        // Represents the Projects table and lets the app query, add, update, or delete Project rows.
        public DbSet<Project> Projects => Set<Project>();
    }
}
