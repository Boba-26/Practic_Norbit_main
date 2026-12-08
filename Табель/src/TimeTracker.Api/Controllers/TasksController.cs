using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TimeTracker.Api.Data;
using TimeTracker.Api.Services;

namespace TimeTracker.Api.Controllers;

/// <summary>Управление справочником задач.</summary>
[ApiController, Authorize, Route("api/v1/tasks")]
[Produces("application/json")]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class TasksController(TrackerDb db) : ControllerBase
{
    /// <summary>Получить список задач.</summary>
    [HttpGet]
    public async Task<TaskView[]> List(CancellationToken ct) =>
        await db.Tasks.AsNoTracking().OrderBy(entity => entity.Name).ThenBy(entity => entity.Id)
            .Select(TaskView.ForViewer(ReviewViewerId())).ToArrayAsync(ct);

    /// <summary>Получить карточку задачи.</summary>
    /// <response code="404">Запись не найдена.</response>
    [HttpGet("{id:int}")]
    [ProducesResponseType(404)]
    public async Task<ActionResult<TaskView>> Get(int id, CancellationToken ct)
    {
        var entity = await FindView(id, ct);
        return entity is null ? NotFound() : entity;
    }

    /// <summary>Создать запись в справочнике задач.</summary>
    /// <response code="201">Запись создана.</response>
    /// <response code="409">Выбранный проект был удалён.</response>
    [HttpPost]
    [Authorize(Roles = EmployeeRoles.Administrators)]
    [ProducesResponseType(403)]
    [ProducesResponseType(typeof(TaskView), 201)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public async Task<ActionResult<TaskView>> Create(TaskInput input, CancellationToken ct)
    {
        if (!await db.Projects.AnyAsync(project => project.Id == input.ProjectId, ct))
        {
            return Problem(statusCode: 404, title: "Проект не найден.");
        }

        if (!await AssigneeIsAvailable(input.AssignedEmployeeId, ct))
        {
            return Problem(statusCode: 404, title: "Исполнитель не найден.");
        }

        var entity = new WorkTask
        {
            Name = input.Name.Trim(), ProjectId = input.ProjectId, IsActive = input.IsActive!.Value,
            AssignedEmployeeId = input.AssignedEmployeeId
        };
        db.Tasks.Add(entity);
        if (!await Save(ct))
        {
            return Problem(statusCode: 409, title: "Выбранный проект был удалён.");
        }

        return CreatedAtAction(nameof(Get), new { id = entity.Id }, await FindView(entity.Id, ct));
    }

    /// <summary>Изменить карточку задачи.</summary>
    /// <response code="404">Запись не найдена.</response>
    /// <response code="409">Выбранный проект был удалён.</response>
    [HttpPut("{id:int}")]
    [Authorize(Roles = EmployeeRoles.Administrators)]
    [ProducesResponseType(403)]
    [ProducesResponseType(typeof(TaskView), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public async Task<ActionResult<TaskView>> Update(int id, TaskInput input, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var entity = await db.Tasks.FindAsync([id], ct);
        if (entity is null)
        {
            return NotFound();
        }

        if (!await db.Projects.AnyAsync(project => project.Id == input.ProjectId, ct))
        {
            return Problem(statusCode: 404, title: "Проект не найден.");
        }

        if (entity.AssignedEmployeeId != input.AssignedEmployeeId
            && !await AssigneeIsAvailable(input.AssignedEmployeeId, ct))
        {
            return Problem(statusCode: 404, title: "Исполнитель не найден.");
        }

        if (entity.AssignedEmployeeId != input.AssignedEmployeeId ||
            (input.IsActive == true && entity.WorkflowState == TaskStates.Accepted))
        {
            entity.WorkflowState = TaskStates.Open;
            entity.ReviewNote = null;
        }
        if (entity.AssignedEmployeeId != input.AssignedEmployeeId)
        {
            await ArchivePreviousEntries(entity, ct);
        }
        entity.AssignedEmployeeId = input.AssignedEmployeeId;
        entity.Name = input.Name.Trim();
        entity.ProjectId = input.ProjectId;
        entity.IsActive = input.IsActive!.Value;
        if (!await Save(ct))
        {
            return Problem(statusCode: 409, title: "Выбранный проект был удалён.");
        }

        var result = (await FindView(id, ct))!;
        await transaction.CommitAsync(ct);
        return result;
    }

    /// <summary>Назначить или снять исполнителя активной задачи.</summary>
    [HttpPut("{id:int}/assignment"), Authorize(Roles = EmployeeRoles.Administrators)]
    [ProducesResponseType(typeof(TaskView), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public async Task<ActionResult<TaskView>> Assign(int id, TaskAssignmentInput input, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var task = await db.Tasks.FindAsync([id], ct);
        if (task is null || !await AssigneeIsAvailable(input.AssignedEmployeeId, ct))
        {
            return Problem(statusCode: 404, title: "Задача или исполнитель не найдены.");
        }
        if (!task.IsActive)
        {
            return Problem(statusCode: 409, title: "Исполнителя можно назначить только на активную задачу.");
        }
        if (task.AssignedEmployeeId != input.AssignedEmployeeId)
        {
            await ArchivePreviousEntries(task, ct);
            task.AssignedEmployeeId = input.AssignedEmployeeId;
            task.WorkflowState = TaskStates.Open;
            task.ReviewNote = null;
            await db.SaveChangesAsync(ct);
        }
        var result = (await FindView(id, ct))!;
        await transaction.CommitAsync(ct);
        return result;
    }

    /// <summary>Взять свободную активную задачу в работу.</summary>
    [HttpPut("{id:int}/claim")]
    [ProducesResponseType(typeof(TaskView), 200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public async Task<ActionResult<TaskView>> Claim(int id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var task = await db.Tasks.FindAsync([id], ct);
        if (task is null)
        {
            return NotFound();
        }
        var employeeId = EmployeeSession.GetEmployeeId(User);
        if (!task.IsActive || task.WorkflowState != TaskStates.Open ||
            (task.AssignedEmployeeId is { } assigneeId && assigneeId != employeeId))
        {
            return Problem(statusCode: 409, title: "Задача больше не свободна.");
        }
        task.AssignedEmployeeId = employeeId;
        await db.SaveChangesAsync(ct);
        var result = (await FindView(id, ct))!;
        await transaction.CommitAsync(ct);
        return result;
    }

    /// <summary>Передать свою активную задачу на приёмку.</summary>
    [HttpPut("{id:int}/submission")]
    [ProducesResponseType(typeof(TaskView), 200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public async Task<ActionResult<TaskView>> Submit(int id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var task = await db.Tasks.FindAsync([id], ct);
        if (task is null)
        {
            return NotFound();
        }
        if (task.AssignedEmployeeId != EmployeeSession.GetEmployeeId(User))
        {
            return Forbid();
        }
        if (!task.IsActive || task.WorkflowState != TaskStates.Open)
        {
            return Problem(statusCode: 409, title: "На приёмку можно передать только активную задачу в работе.");
        }

        task.WorkflowState = TaskStates.Submitted;
        await db.SaveChangesAsync(ct);
        var result = (await FindView(id, ct))!;
        await transaction.CommitAsync(ct);
        return result;
    }

    /// <summary>Принять задачу и убрать её из списка активных.</summary>
    [HttpPut("{id:int}/acceptance"), Authorize(Roles = EmployeeRoles.Administrators)]
    [ProducesResponseType(typeof(TaskView), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public Task<ActionResult<TaskView>> Accept(int id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] TaskReviewInput? input, CancellationToken ct) =>
        Review(id, accepted: true, note: input?.ReviewNote, ct);

    /// <summary>Вернуть задачу исполнителю на доработку с необязательным комментарием.</summary>
    [HttpPut("{id:int}/rejection"), Authorize(Roles = EmployeeRoles.Administrators)]
    [ProducesResponseType(typeof(TaskView), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public Task<ActionResult<TaskView>> Reject(int id, TaskReviewInput input, CancellationToken ct) =>
        Review(id, accepted: false, note: input.ReviewNote, ct);

    private async Task<ActionResult<TaskView>> Review(int id, bool accepted, string? note, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var task = await db.Tasks.FindAsync([id], ct);
        if (task is null)
        {
            return NotFound();
        }
        if (!task.IsActive || task.WorkflowState != TaskStates.Submitted)
        {
            return Problem(statusCode: 409, title: "Сначала исполнитель должен передать задачу на приёмку.");
        }

        task.WorkflowState = accepted ? TaskStates.Accepted : TaskStates.Open;
        task.IsActive = !accepted;
        task.ReviewNote = string.IsNullOrWhiteSpace(note)
            ? accepted ? null : "Задача возвращена на доработку."
            : note.Trim();
        await db.SaveChangesAsync(ct);
        var result = (await FindView(id, ct))!;
        await transaction.CommitAsync(ct);
        return result;
    }

    /// <summary>Удалить запись справочника без связанных записей.</summary>
    /// <response code="409">Задача используется в проводках. Её можно сделать неактивной.</response>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = EmployeeRoles.Administrators)]
    [ProducesResponseType(403)]
    [ProducesResponseType(204)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var entity = await db.Tasks.FindAsync([id], ct);
        if (entity is null)
        {
            return NotFound();
        }

        if (await db.TimeEntries.AnyAsync(entry => entry.TaskId == id, ct))
        {
            return Problem(statusCode: 409, title: "Задача используется в проводках. Её можно сделать неактивной.");
        }

        db.Tasks.Remove(entity);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            return Problem(statusCode: 409, title: "Задача используется в проводках. Её можно сделать неактивной.");
        }

        return NoContent();
    }

    private Task<TaskView?> FindView(int id, CancellationToken ct) =>
        db.Tasks.AsNoTracking().Where(entity => entity.Id == id).Select(TaskView.ForViewer(ReviewViewerId()))
            .SingleOrDefaultAsync(ct);

    private int? ReviewViewerId() =>
        User.IsInRole(EmployeeRoles.Owner) || User.IsInRole(EmployeeRoles.Administrator)
            ? null : EmployeeSession.GetEmployeeId(User);

    private async Task ArchivePreviousEntries(WorkTask task, CancellationToken ct)
    {
        if (task.AssignedEmployeeId is not { } previousId) return;
        var entries = await db.TimeEntries.Where(entry => entry.TaskId == task.Id && entry.EmployeeId == previousId)
            .ToListAsync(ct);
        if (entries.Count == 0) return;

        var archive = new WorkTask
        {
            Name = task.Name, ProjectId = task.ProjectId, IsActive = false, AssignedEmployeeId = previousId,
        };
        foreach (var entry in entries) entry.Task = archive;
    }

    private Task<bool> AssigneeIsAvailable(int? id, CancellationToken ct) =>
        id is null ? Task.FromResult(true) : db.Employees.AnyAsync(item => item.Id == id && item.IsEnabled, ct);

    private async Task<bool> Save(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteExtendedErrorCode: 787 })
        {
            return false;
        }
    }
}
