using TimeTracker.Api.Data;

namespace TimeTracker.Api.Services;

/// <summary>Оставляет ранее списанное время в личном журнале прежнего исполнителя.</summary>
internal static class TaskHistory
{
    internal static void Archive(WorkTask original, int employeeId, IReadOnlyCollection<TimeEntry> entries)
    {
        if (entries.Count == 0) return;

        var archive = new WorkTask
        {
            Name = original.Name, ProjectId = original.ProjectId, IsActive = false, AssignedEmployeeId = employeeId,
        };
        foreach (var entry in entries) entry.Task = archive;
    }
}
