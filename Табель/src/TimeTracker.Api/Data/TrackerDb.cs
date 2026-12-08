using Microsoft.EntityFrameworkCore;

namespace TimeTracker.Api.Data;

public sealed class TrackerDb(DbContextOptions<TrackerDb> options) : DbContext(options)
{
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<WorkTask> Tasks => Set<WorkTask>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<TimeEntry> TimeEntries => Set<TimeEntry>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Project>().HasIndex(project => project.Code).IsUnique();
        model.Entity<Employee>().HasIndex(employee => employee.Login).IsUnique();
        model.Entity<WorkTask>().HasOne(task => task.Project).WithMany()
            .HasForeignKey(task => task.ProjectId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<TimeEntry>().HasOne(entry => entry.Task).WithMany()
            .HasForeignKey(entry => entry.TaskId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<TimeEntry>().HasOne<Employee>().WithMany()
            .HasForeignKey(entry => entry.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<TimeEntry>().HasIndex(entry => new { entry.EmployeeId, entry.Date });
        model.Entity<TimeEntry>().Property(entry => entry.Hours).HasColumnType("TEXT");
        model.Entity<TimeEntry>().ToTable(table =>
            table.HasCheckConstraint("CK_TimeEntries_Hours", "CAST(Hours AS REAL) > 0 AND CAST(Hours AS REAL) <= 24"));
    }
}

public sealed class Project
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Code { get; set; }
    public bool IsActive { get; set; }
}

public sealed class WorkTask
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public bool IsActive { get; set; }
}

public sealed class Employee
{
    public int Id { get; set; }
    public required string Login { get; set; }
    public required string Name { get; set; }
    public string PasswordHash { get; set; } = "";
}

public sealed class TimeEntry
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public int TaskId { get; set; }
    public WorkTask Task { get; set; } = null!;
    public DateOnly Date { get; set; }

    // Провайдер SQLite сохраняет decimal в TEXT без преобразования в двоичную дробь.
    public decimal Hours { get; set; }
    public required string Description { get; set; }
}
