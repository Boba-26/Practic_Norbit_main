using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using TimeTracker.Api.Data;

namespace TimeTracker.Api;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class SingleLineAttribute() : ValidationAttribute("Введите текст в одну строку.")
{
    public override bool IsValid(object? value) =>
        value is not string text || text.IndexOfAny(['\r', '\n', '\u0085', '\u2028', '\u2029']) < 0;
}

public sealed record ProjectInput(
    [Required, StringLength(160), SingleLine] string Name,
    [Required, RegularExpression("[A-Za-z0-9][A-Za-z0-9_-]{0,31}")] string Code,
    [Required] bool? IsActive);

public sealed record TaskInput(
    [Required, StringLength(160), SingleLine] string Name,
    [Range(1, int.MaxValue)] int ProjectId,
    [Required] bool? IsActive,
    [Range(1, int.MaxValue)] int? AssignedEmployeeId = null);

public sealed record AdministratorInput([Required] bool? IsAdministrator);
public sealed record TaskAssignmentInput([Range(1, int.MaxValue)] int? AssignedEmployeeId);
public sealed record TaskReviewInput([StringLength(500)] string? ReviewNote);

public sealed record EntryInput(
    [Required] DateOnly? Date,
    [Range(typeof(decimal), "0.0000000000000000000000000001", "24", ParseLimitsInInvariantCulture = true,
        ErrorMessage = "Количество часов должно быть больше нуля и не превышать 24.")] decimal Hours,
    [Required, StringLength(500), SingleLine] string Description,
    [Range(1, int.MaxValue)] int TaskId);

public sealed record CreateEmployeeInput(
    [Required, RegularExpression("[A-Za-z0-9][A-Za-z0-9_.-]{2,31}")] string Login,
    [Required, StringLength(128, MinimumLength = 10)] string Password);

public sealed record ProfileInput(
    [Required, StringLength(100), SingleLine] string Name,
    [Required, RegularExpression("initials|star|moon|leaf|wave|mountain")] string Avatar);

public sealed record SignInInput(
    [Required, StringLength(32)] string Login,
    [Required, StringLength(128)] string Password);

public sealed record EmployeeView(int Id, string Login, string Name, string Role, string Avatar)
{
    public static EmployeeView From(Employee employee) =>
        new(employee.Id, employee.Login, employee.Name, employee.Role, employee.Avatar);
}
/// <summary>Строка справочника действующих сотрудников.</summary>
public sealed record EmployeeDirectoryItem(int Id, string Login, string Name, string Role, string Avatar, bool IsEnabled);

/// <summary>Данные для входа в аккаунт сотрудника.</summary>
public sealed record EmployeeLoginDetails(string Login, string? Password);

public sealed record ProjectView(int Id, string Name, string Code, bool IsActive)
{
    public static readonly Expression<Func<Project, ProjectView>> Select =
        project => new(project.Id, project.Name, project.Code, project.IsActive);
}

public sealed record TaskView(int Id, string Name, int ProjectId, string ProjectName, bool IsActive,
    int? AssignedEmployeeId, string? AssignedEmployeeName, string WorkflowState, string? ReviewNote)
{
    public static readonly Expression<Func<WorkTask, TaskView>> Select = ForViewer(null);

    public static Expression<Func<WorkTask, TaskView>> ForViewer(int? employeeId) =>
        task => new(task.Id, task.Name, task.ProjectId, task.Project.Name, task.IsActive,
            task.AssignedEmployeeId, task.AssignedEmployee == null ? null : task.AssignedEmployee.Name,
            task.WorkflowState, employeeId == null || task.AssignedEmployeeId == employeeId ? task.ReviewNote : null);
}

public sealed record EntryView(int Id, DateOnly Date, decimal Hours, string Description,
    int TaskId, string TaskName, bool TaskIsActive, int ProjectId, string ProjectName, int AttachmentCount,
    string ProjectCode, bool TaskIsDeleted)
{
    public static readonly Expression<Func<TimeEntry, EntryView>> Select = entry => new(
        entry.Id, entry.Date, entry.Hours, entry.Description,
        entry.TaskId, entry.Task.Name, entry.Task.IsActive, entry.Task.ProjectId, entry.Task.Project.Name,
        entry.Attachments.Count, entry.Task.Project.Code, entry.Task.IsDeleted);
}

public sealed record EntryAttachmentView(int Id, string Name, int Size);
public sealed record TaskReviewEntry(int Id, DateOnly Date, decimal Hours, string Description,
    IReadOnlyList<EntryAttachmentView> Attachments);

public sealed record DaySummary(DateOnly Date, decimal Hours, decimal TargetHours, string Status);

/// <summary>Итоги семи календарных дней личного журнала, с понедельника по воскресенье.</summary>
public sealed record WeekSummary(DateOnly Start, DateOnly End, IReadOnlyList<DaySummary> Days);

/// <summary>Сводка дневных списаний без описаний отдельных проводок.</summary>
public sealed record EmployeeActivity(DateOnly Start, DateOnly End, decimal TotalHours, int ActiveDays,
    IReadOnlyList<DaySummary> Days);

public sealed record EntryPage(IReadOnlyList<EntryView> Items, int Page, int PageSize,
    int TotalCount, decimal TotalHours, DaySummary? Day);
