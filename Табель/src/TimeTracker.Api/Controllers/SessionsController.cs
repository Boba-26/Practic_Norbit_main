using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TimeTracker.Api.Data;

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
        if (employee is null || hasher.VerifyHashedPassword(employee, employee.PasswordHash, input.Password)
            == PasswordVerificationResult.Failed)
        {
            return Problem(statusCode: 401, title: "Неверный логин или пароль.");
        }

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, employee.Id.ToString()), new Claim(ClaimTypes.Name, employee.Name)],
            CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identity));
        return new EmployeeView(employee.Id, employee.Login, employee.Name);
    }

    /// <summary>Получить профиль текущего сотрудника.</summary>
    [HttpGet("current")]
    [ProducesResponseType(typeof(EmployeeView), 200)]
    [ProducesResponseType(401)]
    public async Task<ActionResult<EmployeeView>> Current(CancellationToken ct)
    {
        var employee = await db.Employees.FindAsync([int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!)], ct);
        return employee is null ? Unauthorized() : new EmployeeView(employee.Id, employee.Login, employee.Name);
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
