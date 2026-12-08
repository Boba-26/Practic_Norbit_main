using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TimeTracker.Api.Data;

namespace TimeTracker.Api.Controllers;

/// <summary>Управление справочником задач.</summary>
[ApiController, Authorize, Route("api/v1/tasks")]
[Produces("application/json")]
public sealed class TasksController(TrackerDb db) : ControllerBase
{
    /// <summary>Получить список задач.</summary>
    [HttpGet]
    public async Task<TaskView[]> List(CancellationToken ct) =>
        await db.Tasks.AsNoTracking().OrderBy(entity => entity.Name).ThenBy(entity => entity.Id)
            .Select(TaskView.Select).ToArrayAsync(ct);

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

        var entity = new WorkTask { Name = input.Name.Trim(), ProjectId = input.ProjectId, IsActive = input.IsActive!.Value };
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
    [ProducesResponseType(typeof(TaskView), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public async Task<ActionResult<TaskView>> Update(int id, TaskInput input, CancellationToken ct)
    {
        var entity = await db.Tasks.FindAsync([id], ct);
        if (entity is null)
        {
            return NotFound();
        }

        if (!await db.Projects.AnyAsync(project => project.Id == input.ProjectId, ct))
        {
            return Problem(statusCode: 404, title: "Проект не найден.");
        }

        entity.Name = input.Name.Trim();
        entity.ProjectId = input.ProjectId;
        entity.IsActive = input.IsActive!.Value;
        if (!await Save(ct))
        {
            return Problem(statusCode: 409, title: "Выбранный проект был удалён.");
        }

        return (await FindView(id, ct))!;
    }

    /// <summary>Удалить запись справочника без связанных записей.</summary>
    /// <response code="409">Задача используется в проводках. Её можно сделать неактивной.</response>
    [HttpDelete("{id:int}")]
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
        db.Tasks.AsNoTracking().Where(entity => entity.Id == id).Select(TaskView.Select).SingleOrDefaultAsync(ct);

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
