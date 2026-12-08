using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using TimeTracker.Api;
using TimeTracker.Api.Data;
using TimeTracker.Api.Services;

var builder = WebApplication.CreateBuilder(args);
var database = builder.Configuration.GetConnectionString("TimeTracker")
    ?? "Data Source=timetracker.db;Foreign Keys=True";
builder.Services.AddDbContext<TrackerDb>(options => options.UseSqlite(database));
builder.Services.AddScoped<TimeJournal>();
builder.Services.AddScoped<EmployeeSession>();
builder.Services.AddScoped<DatabaseBootstrap>();
builder.Services.AddScoped<IPasswordHasher<Employee>, PasswordHasher<Employee>>();
builder.Services.Configure<PasswordHasherOptions>(options => options.IterationCount = 220_000);
builder.Services.AddProblemDetails();
builder.Services.AddControllers();
builder.Services.AddHealthChecks();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    // У локальных экземпляров на разных портах общий набор cookie для localhost.
    options.Cookie.Name = "TimeTracker.Worklog.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsProduction()
        && builder.Configuration.GetValue("Security:RequireHttps", true)
        ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
    options.ExpireTimeSpan = EmployeeSession.Lifetime;
    options.SlidingExpiration = false;
    options.EventsType = typeof(EmployeeSession);
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("credentials", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Учёт рабочего времени",
        Version = "v1",
        Description = "Войдите через POST /api/v1/sessions. Swagger UI использует cookie текущего браузера."
    });
    options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, "TimeTracker.Api.xml"), true);
    options.MapType<DateOnly>(() => new OpenApiSchema { Type = "string", Format = "date" });
    options.OperationFilter<SessionOperationFilter>();
});

var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<DatabaseBootstrap>().InitializeAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSwagger();
app.UseSwaggerUI();
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context =>
    {
        if (context.File.Name == "index.html")
        {
            context.Context.Response.Headers.CacheControl = "no-cache";
        }
    }
});
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health");
app.Run();
