using Microsoft.EntityFrameworkCore;

namespace TimeTracker.Api.Data;

public sealed class TrackerDb(DbContextOptions<TrackerDb> options) : DbContext(options)
{
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<WorkTask> Tasks => Set<WorkTask>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<EmployeeSessionRecord> EmployeeSessions => Set<EmployeeSessionRecord>();
    public DbSet<TimeEntry> TimeEntries => Set<TimeEntry>();
    public DbSet<EntryAttachment> EntryAttachments => Set<EntryAttachment>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Project>().HasIndex(project => project.Code).IsUnique().HasFilter("IsDeleted = 0");
        model.Entity<Employee>().HasIndex(employee => employee.Login).IsUnique().HasFilter("IsEnabled = 1");
        model.Entity<EmployeeSessionRecord>().HasKey(session => session.TokenHash);
        model.Entity<EmployeeSessionRecord>().HasOne(session => session.Employee).WithMany()
            .HasForeignKey(session => session.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<EmployeeSessionRecord>().HasIndex(session => session.ExpiresAtUnix);
        model.Entity<WorkTask>().HasOne(task => task.Project).WithMany()
            .HasForeignKey(task => task.ProjectId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<WorkTask>().HasOne(task => task.AssignedEmployee).WithMany()
            .HasForeignKey(task => task.AssignedEmployeeId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<TimeEntry>().HasOne(entry => entry.Task).WithMany()
            .HasForeignKey(entry => entry.TaskId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<TimeEntry>().HasOne<Employee>().WithMany()
            .HasForeignKey(entry => entry.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<TimeEntry>().HasIndex(entry => new { entry.EmployeeId, entry.Date });
        model.Entity<EntryAttachment>().HasOne(attachment => attachment.TimeEntry).WithMany(entry => entry.Attachments)
            .HasForeignKey(attachment => attachment.TimeEntryId).OnDelete(DeleteBehavior.Cascade);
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
    public bool IsDeleted { get; set; }
}

public sealed class WorkTask
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public bool IsActive { get; set; }
    public bool IsDeleted { get; set; }
    public int? AssignedEmployeeId { get; set; }
    public Employee? AssignedEmployee { get; set; }
    public string WorkflowState { get; set; } = TaskStates.Open;
    public string? ReviewNote { get; set; }
}

public static class TaskStates
{
    public const string Open = "open";
    public const string Submitted = "submitted";
    public const string Accepted = "accepted";
}

public static class EmployeeRoles
{
    public const string Employee = "employee";
    public const string Administrator = "administrator";
    public const string Owner = "owner";
    public const string Administrators = Administrator + "," + Owner;
}

public sealed class Employee
{
    public int Id { get; set; }
    public required string Login { get; set; }
    public required string Name { get; set; }
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = EmployeeRoles.Employee;
    public bool IsDemo { get; set; }
    public bool IsEnabled { get; set; } = true;
    public string Avatar { get; set; } = "initials";
    public bool ExpandedDemoSeeded { get; set; }
    public bool FreeDemoTasksSeeded { get; set; }
    public bool DemoJournalChecked { get; set; }
}

public sealed class EmployeeSessionRecord
{
    public required string TokenHash { get; init; }
    public int EmployeeId { get; init; }
    public Employee Employee { get; init; } = null!;
    public long ExpiresAtUnix { get; init; }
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
    public ICollection<EntryAttachment> Attachments { get; } = new List<EntryAttachment>();
}

public sealed class EntryAttachment
{
    public int Id { get; set; }
    public int TimeEntryId { get; set; }
    public TimeEntry TimeEntry { get; set; } = null!;
    public required string Name { get; set; }
    public int Size { get; set; }
    public required byte[] Content { get; set; }
}
