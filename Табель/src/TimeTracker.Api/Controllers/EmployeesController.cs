using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TimeTracker.Api.Data;
using TimeTracker.Api.Services;

namespace TimeTracker.Api.Controllers;

/// <summary>Регистрация сотрудников.</summary>
[ApiController, Route("api/v1/employees")]
[Produces("application/json")]
public sealed class EmployeesController(TrackerDb db, IPasswordHasher<Employee> hasher) : ControllerBase
{
    /// <summary>Зарегистрировать сотрудника с уникальным логином.</summary>
    /// <response code="409">Логин уже занят.</response>
    [HttpPost, EnableRateLimiting("credentials")]
    [ProducesResponseType(typeof(EmployeeView), 201)]
    [ProducesResponseType(400)]
    [ProducesResponseType(409)]
    [ProducesResponseType(429)]
    public async Task<ActionResult<EmployeeView>> Create(RegisterInput input, CancellationToken ct)
    {
        var employee = new Employee { Login = input.Login.ToLowerInvariant(), Name = input.Name.Trim() };
        if (employee.Login == "admin")
        {
            return Problem(statusCode: 409, title: "Этот логин зарезервирован.");
        }
        employee.PasswordHash = hasher.HashPassword(employee, input.Password);
        db.Employees.Add(employee);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 })
        {
            return Problem(statusCode: 409, title: "Логин уже занят.");
        }

        return StatusCode(201, EmployeeView.From(employee));
    }

    /// <summary>Получить список сотрудников для назначения задач и управления правами.</summary>
    [HttpGet, Authorize(Roles = EmployeeRoles.Administrators)]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    [ProducesResponseType(403)]
    public async Task<EmployeeView[]> List(CancellationToken ct) =>
        await db.Employees.AsNoTracking().OrderBy(item => item.Name).Select(EmployeeView.Select).ToArrayAsync(ct);

    /// <summary>Выдать права администратора. Отозвать их может главный администратор.</summary>
    /// <response code="409">Роль главного администратора защищена.</response>
    [HttpPut("{id:int}/administrator"), Authorize(Roles = EmployeeRoles.Administrators)]
    [ProducesResponseType(typeof(EmployeeView), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public async Task<ActionResult<EmployeeView>> ChangeAdministrator(int id, AdministratorInput input, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var actorId = EmployeeSession.GetEmployeeId(User);
        var actorRole = await db.Employees.Where(employee => employee.Id == actorId)
            .Select(employee => employee.Role).SingleOrDefaultAsync(ct);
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

        target.Role = grant ? EmployeeRoles.Administrator : EmployeeRoles.Employee;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return EmployeeView.From(target);
    }
}
