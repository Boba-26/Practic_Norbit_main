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
        await CatalogProjects.AsNoTracking().OrderBy(entity => entity.Code).ThenBy(entity => entity.Id)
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
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var entity = await CatalogProjects.SingleOrDefaultAsync(project => project.Id == id, ct);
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

        var result = (await FindView(id, ct))!;
        await transaction.CommitAsync(ct);
        return result;
    }

    /// <summary>Удалить проект и его задачи из справочников, сохранив проводки.</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = EmployeeRoles.Administrators)]
    [ProducesResponseType(403)]
    [ProducesResponseType(204)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var count = await CatalogProjects.Where(project => project.Id == id).ExecuteUpdateAsync(setters => setters
            .SetProperty(project => project.IsDeleted, true).SetProperty(project => project.IsActive, false), ct);
        if (count == 0)
        {
            return NotFound();
        }

        await db.Tasks.Where(task => task.ProjectId == id && !task.IsDeleted).ExecuteUpdateAsync(setters => setters
            .SetProperty(task => task.IsDeleted, true).SetProperty(task => task.IsActive, false), ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    private IQueryable<Project> CatalogProjects => db.Projects.Where(project => !project.IsDeleted);

    private Task<ProjectView?> FindView(int id, CancellationToken ct) =>
        CatalogProjects.AsNoTracking().Where(entity => entity.Id == id).Select(ProjectView.Select).SingleOrDefaultAsync(ct);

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
