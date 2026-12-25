using CampusCrew.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CampusCrew.Persistence;

public class CampusCrewDbContext(DbContextOptions<CampusCrewDbContext> options) : DbContext(options)
{
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Skill> Skills => Set<Skill>();
    public DbSet<StudentSkill> StudentSkills => Set<StudentSkill>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectSkill> ProjectSkills => Set<ProjectSkill>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<TeamRequest> TeamRequests => Set<TeamRequest>();
    public DbSet<TeamTask> Tasks => Set<TeamTask>();

    // Both enrollment paths take this SQL Server update lock BEFORE counting members.
    // A competing writer waits for the transaction to commit, then reads the new count.
    public async Task<Team?> LockTeamAsync(int teamId, CancellationToken ct)
    {
        if (Database.CurrentTransaction is null)
            throw new InvalidOperationException("Team locks require an explicit transaction.");

        var team = await Teams.FromSqlInterpolated(
            $"SELECT * FROM [Teams] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {teamId}")
            .SingleOrDefaultAsync(ct);
        if (team is null) return null;

        await Entry(team).Reference(t => t.Project).LoadAsync(ct);
        await Entry(team).Collection(t => t.Members).LoadAsync(ct);
        return team;
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        // Make uniqueness independent of the server's default case sensitivity.
        const string insensitive = "Latin1_General_100_CI_AS";
        model.Entity<Student>().Property(s => s.Email).UseCollation(insensitive);
        model.Entity<Student>().HasIndex(s => s.Email).IsUnique();
        model.Entity<Skill>().Property(s => s.Name).UseCollation(insensitive);
        model.Entity<Skill>().HasIndex(s => s.Name).IsUnique();

        var studentSkill = model.Entity<StudentSkill>();
        studentSkill.HasKey(x => new { x.StudentId, x.SkillId });
        studentSkill.HasOne(x => x.Student).WithMany(x => x.Skills)
            .HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Cascade);
        studentSkill.HasOne(x => x.Skill).WithMany(x => x.Students)
            .HasForeignKey(x => x.SkillId).OnDelete(DeleteBehavior.NoAction);

        var project = model.Entity<Project>();
        project.HasOne(x => x.Owner).WithMany(x => x.OwnedProjects)
            .HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.NoAction);
        // Existing rows use "OPEN". Store all project states in uppercase without rewriting them.
        project.Property(x => x.Status).HasMaxLength(20).HasConversion(
            value => value.ToString().ToUpperInvariant(),
            value => Enum.Parse<ProjectStatus>(value, true));
        project.HasIndex(x => new { x.Status, x.Id });
        project.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Projects_TeamSize", "[TeamSize] BETWEEN 2 AND 10");
            t.HasCheckConstraint("CK_Projects_Title", "LEN(LTRIM([Title])) >= 3");
            t.HasCheckConstraint("CK_Projects_Status", "[Status] IN ('OPEN','INPROGRESS','COMPLETED','CANCELLED')");
        });

        // Excluding category from the key prevents one skill from appearing in both categories.
        var projectSkill = model.Entity<ProjectSkill>();
        projectSkill.HasKey(x => new { x.ProjectId, x.SkillId });
        projectSkill.Property(x => x.SkillCategory).HasConversion<string>().HasMaxLength(20);
        projectSkill.ToTable(t => t.HasCheckConstraint("CK_ProjectSkills_Category",
            "[SkillCategory] IN ('Recommended','NiceToHave')"));
        projectSkill.HasOne(x => x.Project).WithMany(x => x.Skills)
            .HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
        projectSkill.HasOne(x => x.Skill).WithMany(x => x.Projects)
            .HasForeignKey(x => x.SkillId).OnDelete(DeleteBehavior.NoAction);

        var team = model.Entity<Team>();
        team.HasOne(x => x.Project).WithOne(x => x.Team)
            .HasForeignKey<Team>(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
        team.HasIndex(x => x.ProjectId).IsUnique();

        var member = model.Entity<TeamMember>();
        member.HasKey(x => new { x.TeamId, x.StudentId });
        member.Property(x => x.Role).HasConversion<string>().HasMaxLength(10);
        member.HasIndex(x => x.TeamId).IsUnique().HasFilter("[Role] = 'Owner'");
        member.ToTable(t => t.HasCheckConstraint("CK_TeamMembers_Role", "[Role] IN ('Owner','Member')"));
        member.HasOne(x => x.Team).WithMany(x => x.Members)
            .HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Cascade);
        member.HasOne(x => x.Student).WithMany(x => x.Memberships)
            .HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.NoAction);

        var request = model.Entity<TeamRequest>();
        request.Property(x => x.Status).HasConversion<string>().HasMaxLength(12).IsConcurrencyToken();
        // Rejections remain in history. A pending or accepted row reserves the pair.
        request.HasIndex(x => new { x.TeamId, x.StudentId }).IsUnique()
            .HasFilter("[Status] IN ('Pending','Accepted')");
        request.ToTable(t => t.HasCheckConstraint("CK_TeamRequests_Review",
            "([Status] = 'Pending' AND [ReviewedAt] IS NULL) OR " +
            "([Status] IN ('Accepted','Rejected') AND [ReviewedAt] IS NOT NULL)"));
        request.HasOne(x => x.Team).WithMany(x => x.Requests)
            .HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Cascade);
        request.HasOne(x => x.Student).WithMany(x => x.Requests)
            .HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.NoAction);

        var task = model.Entity<TeamTask>();
        task.Property(x => x.Status).HasConversion<string>().HasMaxLength(12);
        task.ToTable(t => t.HasCheckConstraint("CK_Tasks_Status", "[Status] IN ('Todo','InProgress','Completed')"));
        task.HasOne(x => x.Team).WithMany(x => x.Tasks)
            .HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Cascade);
        task.HasOne(x => x.AssignedToStudent).WithMany(x => x.AssignedTasks)
            .HasForeignKey(x => x.AssignedToStudentId).OnDelete(DeleteBehavior.NoAction);
        // A null assignee skips the composite FK. Otherwise the student must belong to THIS team.
        // NoAction leaves just one cascade path from Team to Tasks on SQL Server.
        task.HasOne<TeamMember>().WithMany().HasForeignKey(x => new { x.TeamId, x.AssignedToStudentId })
            .OnDelete(DeleteBehavior.NoAction);

        // SQL datetime2 discards DateTime.Kind. Restore UTC so JSON timestamps keep their Z suffix.
        var utc = new ValueConverter<DateTime, DateTime>(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        foreach (var property in model.Model.GetEntityTypes().SelectMany(e => e.GetProperties()))
        {
            if (property.ClrType == typeof(DateTime) || property.ClrType == typeof(DateTime?))
                property.SetValueConverter(utc);
        }
    }
}
