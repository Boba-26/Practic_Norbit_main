using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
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
    IHostEnvironment environment, IConfiguration configuration, TimeJournal journal,
    IDataProtectionProvider protection) : ControllerBase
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
        employee.ProtectedPassword = PasswordProtector(login).Protect(input.Password);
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
    [HttpGet]
    [ProducesResponseType(403)]
    public async Task<EmployeeDirectoryItem[]> List(CancellationToken ct)
    {
        var localDemo = EmployeeSession.IsLocalDemo(HttpContext, environment, configuration);
        return await db.Employees.AsNoTracking().Where(item => item.IsEnabled && (!item.IsDemo || localDemo))
            .OrderBy(item => item.Name)
            .Select(item => new EmployeeDirectoryItem(item.Id, item.Login, item.Name, item.Role, item.Avatar, item.IsEnabled))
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

    /// <summary>Удалить сотрудника из справочника и освободить его активные задачи, сохранив проводки.</summary>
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
            target.ProtectedPassword = null;
            target.PasswordHash = "";
            var active = db.Tasks.Where(task => task.AssignedEmployeeId == id && task.IsActive && !task.IsDeleted);
            var entries = await db.TimeEntries.Where(entry => entry.EmployeeId == id &&
                active.Select(task => task.Id).Contains(entry.TaskId)).ToListAsync(ct);
            var byTask = entries.ToLookup(entry => entry.TaskId);
            foreach (var task in await active.ToListAsync(ct))
            {
                TaskHistory.Archive(task, id, byTask[task.Id].ToArray());
                task.AssignedEmployeeId = null;
                task.WorkflowState = TaskStates.Open;
                task.ReviewNote = null;
            }
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    /// <summary>Показать логин и выданный пароль действующего сотрудника.</summary>
    /// <remarks>Для старых аккаунтов, у которых сохранён только хеш, пароль отсутствует.</remarks>
    [HttpGet("{id:int}/credentials"), EnableRateLimiting("credentials")]
    [ProducesResponseType(typeof(EmployeeLoginDetails), 200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    [ProducesResponseType(429)]
    public async Task<ActionResult<EmployeeLoginDetails>> Credentials(int id, CancellationToken ct)
    {
        var actorRole = await GetActorRole(ct);
        if (actorRole is not (EmployeeRoles.Administrator or EmployeeRoles.Owner))
        {
            return Forbid();
        }

        var localDemo = EmployeeSession.IsLocalDemo(HttpContext, environment, configuration);
        var target = await db.Employees.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id && item.IsEnabled && (!item.IsDemo || localDemo), ct);
        if (target is null)
        {
            return NotFound();
        }
        if (target.Role == EmployeeRoles.Owner
            || (target.Role == EmployeeRoles.Administrator && actorRole != EmployeeRoles.Owner))
        {
            return Forbid();
        }

        string? password = null;
        if (target.ProtectedPassword is { } protectedPassword)
        {
            try
            {
                password = PasswordProtector(target.Login).Unprotect(protectedPassword);
            }
            catch (CryptographicException)
            {
                return Problem(statusCode: 409, title: "Сохранённый пароль недоступен с текущими ключами сервера.");
            }
        }
        else if (target.IsDemo && !target.HasCustomPassword)
        {
            var demoPassword = DatabaseBootstrap.DemoEmployeePassword;
            if (hasher.VerifyHashedPassword(target, target.PasswordHash, demoPassword) != PasswordVerificationResult.Failed)
            {
                password = demoPassword;
            }
        }

        return new EmployeeLoginDetails(target.Login, password);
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

    private IDataProtector PasswordProtector(string login) =>
        protection.CreateProtector("TimeTracker.EmployeeIssuedPassword.v1", login);
}
