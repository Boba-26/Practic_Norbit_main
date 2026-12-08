using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TimeTracker.Api.Data;

namespace TimeTracker.Api.Controllers;

/// <summary>Управление справочником проектов.</summary>
[ApiController, Authorize, Route("api/v1/projects")]
[Produces("application/json")]
public sealed class ProjectsController(TrackerDb db) : ControllerBase
{
    /// <summary>Получить список проектов.</summary>
    [HttpGet]
    public async Task<ProjectView[]> List(CancellationToken ct) =>
        await db.Projects.AsNoTracking().OrderBy(entity => entity.Code).ThenBy(entity => entity.Id)
            .Select(ProjectView.Select).ToArrayAsync(ct);

    /// <summary>Получить карточку проекта.</summary>
    /// <response code="404">Запись не найдена.</response>
    [HttpGet("{id:int}")]
    [ProducesResponseType(404)]
    public async Task<ActionResult<ProjectView>> Get(int id, CancellationToken ct)
    {
        var entity = await FindView(id, ct);
        return entity is null ? NotFound() : entity;
    }

    /// <summary>Создать запись в справочнике проектов.</summary>
    /// <response code="201">Запись создана.</response>
    /// <response code="409">Проект с таким кодом уже существует.</response>
    [HttpPost]
    [Authorize(Roles = EmployeeRoles.Administrators)]
    [ProducesResponseType(403)]
    [ProducesResponseType(typeof(ProjectView), 201)]
    [ProducesResponseType(400)]
    [ProducesResponseType(409)]
    public async Task<ActionResult<ProjectView>> Create(ProjectInput input, CancellationToken ct)
    {
        var entity = new Project { Name = input.Name.Trim(), Code = input.Code.ToUpperInvariant(), IsActive = input.IsActive!.Value };
        db.Projects.Add(entity);
        if (!await Save(ct))
        {
            return Problem(statusCode: 409, title: "Проект с таким кодом уже существует.");
        }

        return CreatedAtAction(nameof(Get), new { id = entity.Id }, await FindView(entity.Id, ct));
    }

    /// <summary>Изменить карточку проекта.</summary>
    /// <response code="404">Запись не найдена.</response>
    /// <response code="409">Проект с таким кодом уже существует.</response>
    [HttpPut("{id:int}")]
    [Authorize(Roles = EmployeeRoles.Administrators)]
    [ProducesResponseType(403)]
    [ProducesResponseType(typeof(ProjectView), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public async Task<ActionResult<ProjectView>> Update(int id, ProjectInput input, CancellationToken ct)
    {
        var entity = await db.Projects.FindAsync([id], ct);
        if (entity is null)
        {
            return NotFound();
        }

        entity.Name = input.Name.Trim();
        entity.Code = input.Code.ToUpperInvariant();
        entity.IsActive = input.IsActive!.Value;
        if (!await Save(ct))
        {
            return Problem(statusCode: 409, title: "Проект с таким кодом уже существует.");
        }

        return (await FindView(id, ct))!;
    }

    /// <summary>Удалить запись справочника без связанных записей.</summary>
    /// <response code="409">Проект используется в задачах. Удалите или перенесите связанные задачи.</response>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = EmployeeRoles.Administrators)]
    [ProducesResponseType(403)]
    [ProducesResponseType(204)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var entity = await db.Projects.FindAsync([id], ct);
        if (entity is null)
        {
            return NotFound();
        }

        if (await db.Tasks.AnyAsync(task => task.ProjectId == id, ct))
        {
            return Problem(statusCode: 409, title: "Проект используется в задачах. Удалите или перенесите связанные задачи.");
        }

        db.Projects.Remove(entity);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            return Problem(statusCode: 409, title: "Проект используется в задачах. Удалите или перенесите связанные задачи.");
        }

        return NoContent();
    }

    private Task<ProjectView?> FindView(int id, CancellationToken ct) =>
        db.Projects.AsNoTracking().Where(entity => entity.Id == id).Select(ProjectView.Select).SingleOrDefaultAsync(ct);

    private async Task<bool> Save(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 })
        {
            return false;
        }
    }
}
