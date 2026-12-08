using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TimeTracker.Api.Data;
using TimeTracker.Api.Services;

namespace TimeTracker.Api.Controllers;

/// <summary>Вход, выход и получение текущего сотрудника.</summary>
[ApiController, Authorize, Route("api/v1/sessions")]
[Produces("application/json")]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class SessionsController(TrackerDb db, IPasswordHasher<Employee> hasher) : ControllerBase
{
    /// <summary>Войти и получить cookie сессии.</summary>
    [HttpPost, AllowAnonymous, EnableRateLimiting("credentials")]
    [ProducesResponseType(typeof(EmployeeView), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(429)]
    public async Task<ActionResult<EmployeeView>> Create(SignInInput input, CancellationToken ct)
    {
        var login = input.Login.ToLowerInvariant();
        var employee = await db.Employees.SingleOrDefaultAsync(item => item.Login == login, ct);
        if (employee is null || !HttpContext.RequestServices.GetRequiredService<EmployeeSession>().CanSignIn(employee, HttpContext)
            || hasher.VerifyHashedPassword(employee, employee.PasswordHash, input.Password)
            == PasswordVerificationResult.Failed)
        {
            return Problem(statusCode: 401, title: "Неверный логин или пароль.");
        }

        await HttpContext.SignInAsync(EmployeeSession.CreatePrincipal(employee));
        return EmployeeView.From(employee);
    }

    /// <summary>Получить профиль текущего сотрудника.</summary>
    [HttpGet("current")]
    [ProducesResponseType(typeof(EmployeeView), 200)]
    [ProducesResponseType(401)]
    public async Task<ActionResult<EmployeeView>> Current(CancellationToken ct)
    {
        var employee = await db.Employees.FindAsync([EmployeeSession.GetEmployeeId(User)], ct);
        return employee is null ? Unauthorized() : EmployeeView.From(employee);
    }

    /// <summary>Завершить текущую сессию.</summary>
    [HttpDelete("current")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Delete()
    {
        await HttpContext.SignOutAsync();
        return NoContent();
    }
}
