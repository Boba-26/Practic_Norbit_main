using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.WebUtilities;
using TimeTracker.Api.Data;

namespace TimeTracker.Api.Services;

/// <summary>Восстанавливает действующие права из базы при каждом запросе.</summary>
internal sealed class EmployeeSession(TrackerDb db, IHostEnvironment environment, IConfiguration configuration)
    : CookieAuthenticationEvents
{
    private const string SessionClaim = "worklog_session";
    internal static readonly TimeSpan Lifetime = TimeSpan.FromHours(8);

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var id = GetEmployeeId(context.Principal);
        var token = GetToken(context.Principal);
        if (token is null)
        {
            context.RejectPrincipal();
            return;
        }
        var digest = HashToken(token);
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var employee = await db.EmployeeSessions.AsNoTracking().Where(session =>
            session.TokenHash == digest && session.EmployeeId == id && session.ExpiresAtUnix > now)
            .Select(session => session.Employee).SingleOrDefaultAsync(context.HttpContext.RequestAborted);

        if (employee is null || !CanSignIn(employee, context.HttpContext))
        {
            context.RejectPrincipal();
            return;
        }

        // Роль из старой cookie не используется после её смены в базе.
        context.ReplacePrincipal(CreatePrincipal(employee, token));
    }

    public override Task RedirectToLogin(Microsoft.AspNetCore.Authentication.RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }

    public override Task RedirectToAccessDenied(Microsoft.AspNetCore.Authentication.RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }

    internal bool CanSignIn(Employee employee, HttpContext context) => employee.IsEnabled &&
        (!employee.IsDemo || IsLocalDemo(context, environment, configuration));

    internal static bool IsLocalDemo(HttpContext context, IHostEnvironment environment, IConfiguration configuration) =>
        environment.IsDevelopment() && configuration.GetValue<bool>("Demo:Enabled")
            && IsLoopback(context.Connection.RemoteIpAddress)
            && (string.Equals(context.Request.Host.Host, "localhost", StringComparison.OrdinalIgnoreCase)
                || IPAddress.TryParse(context.Request.Host.Host.Trim('[', ']'), out var host) && IsLoopback(host));

    internal static int GetEmployeeId(ClaimsPrincipal? user) =>
        int.TryParse(user?.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None,
            CultureInfo.InvariantCulture, out var id) ? id : 0;

    internal static string CreateToken() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    internal static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    internal static string? GetToken(ClaimsPrincipal? user) =>
        user?.FindFirstValue(SessionClaim) is { Length: 43 } token ? token : null;

    internal static ClaimsPrincipal CreatePrincipal(Employee employee, string token) => new(new ClaimsIdentity(
        [
            new(ClaimTypes.NameIdentifier, employee.Id.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, employee.Name),
            new(ClaimTypes.Role, employee.Role),
            new(SessionClaim, token)
        ], CookieAuthenticationDefaults.AuthenticationScheme));

    private static bool IsLoopback(IPAddress? address) => address is not null &&
        IPAddress.IsLoopback(address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address);
}
