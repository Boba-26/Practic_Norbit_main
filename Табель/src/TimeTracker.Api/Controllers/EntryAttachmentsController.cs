using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TimeTracker.Api.Data;
using TimeTracker.Api.Services;

namespace TimeTracker.Api.Controllers;

/// <summary>Доступ к вложениям личных проводок.</summary>
[ApiController, Authorize, Route("api/v1/time-entries/{entryId:int}/attachments")]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class EntryAttachmentsController(TrackerDb db) : ControllerBase
{
    /// <summary>Получить имена и размеры вложений своей проводки.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(EntryAttachmentView[]), 200)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<EntryAttachmentView[]>> List(int entryId, CancellationToken ct)
    {
        var employeeId = EmployeeSession.GetEmployeeId(User);
        if (!await db.TimeEntries.AnyAsync(entry => entry.Id == entryId && entry.EmployeeId == employeeId
            && entry.Task.AssignedEmployeeId == employeeId, ct))
        {
            return NotFound();
        }

        return await OwnFiles(entryId, employeeId).OrderBy(file => file.Id)
            .Select(file => new EntryAttachmentView(file.Id, file.Name, file.Size)).ToArrayAsync(ct);
    }

    /// <summary>Скачать вложение своей проводки.</summary>
    [HttpGet("{id:int}")]
    [Produces("application/octet-stream")]
    [ProducesResponseType(200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> Download(int entryId, int id, CancellationToken ct)
    {
        var file = await OwnFiles(entryId, EmployeeSession.GetEmployeeId(User)).Where(item => item.Id == id)
            .Select(item => new { item.Name, item.Content }).SingleOrDefaultAsync(ct);
        if (file is null)
        {
            return NotFound();
        }
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(file.Content, "application/octet-stream", file.Name);
    }

    private IQueryable<EntryAttachment> OwnFiles(int entryId, int employeeId) => db.EntryAttachments.AsNoTracking()
        .Where(file => file.TimeEntryId == entryId && file.TimeEntry.EmployeeId == employeeId
            && file.TimeEntry.Task.AssignedEmployeeId == employeeId);
}
