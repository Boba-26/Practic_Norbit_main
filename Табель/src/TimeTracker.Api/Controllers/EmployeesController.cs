using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TimeTracker.Api.Data;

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

        return StatusCode(201, new EmployeeView(employee.Id, employee.Login, employee.Name));
    }
}
