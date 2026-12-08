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
        var employee = await db.Employees.SingleOrDefaultAsync(item => item.Login == login && item.IsEnabled, ct);
        var sessions = HttpContext.RequestServices.GetRequiredService<EmployeeSession>();
        if (employee is null || !sessions.CanSignIn(employee, HttpContext))
        {
            return Problem(statusCode: 401, title: "Неверный логин или пароль.");
        }

        var verification = hasher.VerifyHashedPassword(employee, employee.PasswordHash, input.Password);
        if (verification == PasswordVerificationResult.Failed)
        {
            return Problem(statusCode: 401, title: "Неверный логин или пароль.");
        }
        var updatedHash = verification == PasswordVerificationResult.SuccessRehashNeeded
            ? hasher.HashPassword(employee, input.Password) : null;
        var token = EmployeeSession.CreateToken();
        var now = DateTimeOffset.UtcNow;
        var expires = now.Add(EmployeeSession.Lifetime);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Пока проверялся пароль, администратор мог закрыть доступ сотруднику.
        if (!await db.Employees.AnyAsync(item => item.Id == employee.Id && item.IsEnabled, ct))
        {
            return Problem(statusCode: 401, title: "Неверный логин или пароль.");
        }
        if (updatedHash is not null)
        {
            employee.PasswordHash = updatedHash;
        }
        var nowUnix = now.ToUnixTimeSeconds();
        await db.EmployeeSessions.Where(session => session.ExpiresAtUnix <= nowUnix).ExecuteDeleteAsync(ct);
        if (EmployeeSession.GetToken(User) is { } previousToken)
        {
            var previousHash = EmployeeSession.HashToken(previousToken);
            await db.EmployeeSessions.Where(session => session.TokenHash == previousHash).ExecuteDeleteAsync(ct);
        }
        db.EmployeeSessions.Add(new EmployeeSessionRecord
        {
            TokenHash = EmployeeSession.HashToken(token),
            EmployeeId = employee.Id,
            ExpiresAtUnix = expires.ToUnixTimeSeconds()
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        await HttpContext.SignInAsync(EmployeeSession.CreatePrincipal(employee, token),
            new AuthenticationProperties { IssuedUtc = now, ExpiresUtc = expires });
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

    /// <summary>Изменить имя и аватар сотрудника в его текущей сессии.</summary>
    [HttpPut("current/profile")]
    [ProducesResponseType(typeof(EmployeeView), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(401)]
    public async Task<ActionResult<EmployeeView>> UpdateProfile(ProfileInput input, CancellationToken ct)
    {
        var id = EmployeeSession.GetEmployeeId(User);
        var updated = await db.Employees.Where(employee => employee.Id == id && employee.IsEnabled)
            .ExecuteUpdateAsync(setters => setters.SetProperty(employee => employee.Name, input.Name.Trim())
                .SetProperty(employee => employee.Avatar, input.Avatar), ct);
        if (updated == 0)
        {
            return Unauthorized();
        }

        var employee = await db.Employees.AsNoTracking().SingleAsync(item => item.Id == id, ct);
        return EmployeeView.From(employee);
    }

    /// <summary>Завершить текущую сессию.</summary>
    [HttpDelete("current")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Delete(CancellationToken ct)
    {
        if (EmployeeSession.GetToken(User) is { } token)
        {
            var digest = EmployeeSession.HashToken(token);
            await db.EmployeeSessions.Where(session => session.TokenHash == digest).ExecuteDeleteAsync(ct);
        }
        await HttpContext.SignOutAsync();
        return NoContent();
    }
}
