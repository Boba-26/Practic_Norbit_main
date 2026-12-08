using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TimeTracker.Api.Data;

namespace TimeTracker.Api.Controllers;

/// <summary>Материалы исполнителя для проверки отправленной задачи.</summary>
[ApiController, Authorize(Roles = EmployeeRoles.Administrators), Route("api/v1/tasks/{taskId:int}/review")]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class TaskReviewController(TrackerDb db) : ControllerBase
{
    /// <summary>Прочитать описания проводок и получить список приложенных файлов.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(TaskReviewEntry[]), 200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<TaskReviewEntry[]>> Read(int taskId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await db.Tasks.AnyAsync(task => task.Id == taskId && task.IsActive &&
            task.WorkflowState == TaskStates.Submitted && task.AssignedEmployeeId != null, ct))
        {
            return NotFound();
        }

        var result = await ReviewEntries(taskId).OrderByDescending(entry => entry.Date).ThenByDescending(entry => entry.Id)
            .Select(entry => new TaskReviewEntry(entry.Id, entry.Date, entry.Hours, entry.Description,
                entry.Attachments.OrderBy(file => file.Id)
                    .Select(file => new EntryAttachmentView(file.Id, file.Name, file.Size)).ToArray()))
            .ToArrayAsync(ct);
        await transaction.CommitAsync(ct);
        return result;
    }

    /// <summary>Скачать файл из проводки исполнителя задачи, ожидающей проверки.</summary>
    [HttpGet("entries/{entryId:int}/attachments/{id:int}")]
    [Produces("application/octet-stream")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> Download(int taskId, int entryId, int id, CancellationToken ct)
    {
        var file = await ReviewEntries(taskId).Where(entry => entry.Id == entryId)
            .SelectMany(entry => entry.Attachments).Where(item => item.Id == id)
            .Select(item => new { item.Name, item.Content }).SingleOrDefaultAsync(ct);
        if (file is null) return NotFound();

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(file.Content, "application/octet-stream", file.Name);
    }

    private IQueryable<TimeEntry> ReviewEntries(int taskId) =>
        db.TimeEntries.AsNoTracking().Where(entry => entry.TaskId == taskId && entry.Task.IsActive
            && entry.Task.WorkflowState == TaskStates.Submitted && entry.Task.AssignedEmployeeId == entry.EmployeeId);
}
