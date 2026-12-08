using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TimeTracker.Api.Data;
using TimeTracker.Api.Services;

namespace TimeTracker.Api.Controllers;

/// <summary>Управление аккаунтами сотрудников и просмотр их итогов.</summary>
[ApiController, Authorize(Roles = EmployeeRoles.Administrators), Route("api/v1/employees")]
[Produces("application/json")]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class EmployeesController(TrackerDb db, IPasswordHasher<Employee> hasher,
    IHostEnvironment environment, IConfiguration configuration, TimeJournal journal) : ControllerBase
{
    /// <summary>Создать аккаунт сотрудника с уникальным логином.</summary>
    /// <response code="409">Логин уже занят.</response>
    [HttpPost, EnableRateLimiting("credentials")]
    [ProducesResponseType(typeof(EmployeeView), 201)]
    [ProducesResponseType(400)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    [ProducesResponseType(429)]
    public async Task<ActionResult<EmployeeView>> Create(CreateEmployeeInput input, CancellationToken ct)
    {
        var login = input.Login.ToLowerInvariant();
        var employee = new Employee { Login = login, Name = login };
        if (employee.Login == "admin")
        {
            return Problem(statusCode: 409, title: "Этот логин зарезервирован.");
        }
        employee.PasswordHash = hasher.HashPassword(employee, input.Password);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await GetActorRole(ct) is not (EmployeeRoles.Administrator or EmployeeRoles.Owner))
        {
            return Forbid();
        }
        db.Employees.Add(employee);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 })
        {
            return Problem(statusCode: 409, title: "Логин уже занят.");
        }

        await transaction.CommitAsync(ct);
        return StatusCode(201, EmployeeView.From(employee));
    }

    /// <summary>Получить список сотрудников для назначения задач и управления правами.</summary>
    /// <remarks>В локальном учебном режиме включает заданные пароли демонстрационных сотрудников.</remarks>
    [HttpGet]
    [ProducesResponseType(403)]
    public async Task<EmployeeDirectoryItem[]> List(CancellationToken ct)
    {
        var showDemoPasswords = EmployeeSession.IsLocalDemo(HttpContext, environment, configuration);
        return await db.Employees.AsNoTracking().OrderBy(item => item.Name)
            .Select(item => new EmployeeDirectoryItem(item.Id, item.Login, item.Name, item.Role, item.Avatar, item.IsEnabled,
                showDemoPasswords && item.IsEnabled && item.IsDemo && !item.HasCustomPassword
                    && (item.Login == "anna" || item.Login == "ivan" || item.Login == "maria")
                    ? DatabaseBootstrap.DemoEmployeePassword : null))
            .ToArrayAsync(ct);
    }

    /// <summary>Выдать права администратора. Отозвать их может главный администратор.</summary>
    /// <response code="409">Роль главного администратора защищена.</response>
    [HttpPut("{id:int}/administrator")]
    [ProducesResponseType(typeof(EmployeeView), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public async Task<ActionResult<EmployeeView>> ChangeAdministrator(int id, AdministratorInput input, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var actorRole = await GetActorRole(ct);
        var grant = input.IsAdministrator!.Value;
        if (actorRole != EmployeeRoles.Owner && (actorRole != EmployeeRoles.Administrator || !grant))
        {
            return Forbid();
        }

        var target = await db.Employees.FindAsync([id], ct);
        if (target is null)
        {
            return NotFound();
        }
        if (target.Role == EmployeeRoles.Owner)
        {
            return Problem(statusCode: 409, title: "Роль главного администратора изменить нельзя.");
        }
        if (!target.IsEnabled)
        {
            return Problem(statusCode: 409, title: "Нельзя менять роль отключённого сотрудника.");
        }

        target.Role = grant ? EmployeeRoles.Administrator : EmployeeRoles.Employee;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return EmployeeView.From(target);
    }

    /// <summary>Отозвать доступ и сессии сотрудника, сохранив его записи.</summary>
    /// <response code="409">Собственный аккаунт и аккаунт владельца защищены.</response>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(204)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public async Task<IActionResult> Deactivate(int id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var actorRole = await GetActorRole(ct);
        if (actorRole is not (EmployeeRoles.Administrator or EmployeeRoles.Owner))
        {
            return Forbid();
        }

        var target = await db.Employees.FindAsync([id], ct);
        if (target is null)
        {
            return NotFound();
        }
        if (target.Role == EmployeeRoles.Owner || id == EmployeeSession.GetEmployeeId(User))
        {
            return Problem(statusCode: 409, title: "Этот аккаунт нельзя отключить.");
        }
        if (target.Role == EmployeeRoles.Administrator && actorRole != EmployeeRoles.Owner)
        {
            return Forbid();
        }
        if (target.IsEnabled)
        {
            // Смена ключа делает выданные ранее cookie недействительными независимо от срока их действия.
            target.IsEnabled = false;
            target.SessionKey = Guid.NewGuid().ToString("N");
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    /// <summary>Назначить новый пароль сотруднику и завершить его прежние сессии.</summary>
    [HttpPut("{id:int}/password"), EnableRateLimiting("credentials")]
    [ProducesResponseType(204)]
    [ProducesResponseType(400)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    [ProducesResponseType(429)]
    public async Task<IActionResult> SetPassword(int id, SetEmployeePasswordInput input, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var actorRole = await GetActorRole(ct);
        if (actorRole is not (EmployeeRoles.Administrator or EmployeeRoles.Owner))
        {
            return Forbid();
        }

        var target = await db.Employees.FindAsync([id], ct);
        if (target is null)
        {
            return NotFound();
        }
        if (!target.IsEnabled || target.Role == EmployeeRoles.Owner || id == EmployeeSession.GetEmployeeId(User))
        {
            return Problem(statusCode: 409, title: "Нельзя назначить пароль этому аккаунту.");
        }
        if (target.Role == EmployeeRoles.Administrator && actorRole != EmployeeRoles.Owner)
        {
            return Forbid();
        }

        target.PasswordHash = hasher.HashPassword(target, input.Password);
        target.SessionKey = Guid.NewGuid().ToString("N");
        target.HasCustomPassword = true;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    /// <summary>Получить дневную активность сотрудника за 12 недель.</summary>
    /// <param name="id">Идентификатор сотрудника.</param>
    /// <param name="date">Опорная дата, в формате yyyy-MM-dd.</param>
    /// <param name="ct">Токен отмены.</param>
    [HttpGet("{id:int}/activity")]
    [ProducesResponseType(typeof(EmployeeActivity), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<EmployeeActivity>> Activity(int id, string? date, CancellationToken ct)
    {
        if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end))
        {
            return Problem(statusCode: 400, title: "Укажите дату в формате ГГГГ-ММ-ДД.");
        }
        if (!await db.Employees.AnyAsync(employee => employee.Id == id, ct))
        {
            return NotFound();
        }

        var result = await journal.ActivityAsync(id, end, ct);
        return result is null ? Problem(statusCode: 400, title: "Диапазон календаря выходит за допустимые даты.") : result;
    }

    private Task<string?> GetActorRole(CancellationToken ct)
    {
        var actorId = EmployeeSession.GetEmployeeId(User);
        return db.Employees.Where(employee => employee.Id == actorId && employee.IsEnabled)
            .Select(employee => employee.Role).SingleOrDefaultAsync(ct);
    }
}
