using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace TimeTracker.Api.Data;

/// <summary>Применяет миграции и однократно создаёт главного администратора.</summary>
internal sealed class DatabaseBootstrap(TrackerDb db, IPasswordHasher<Employee> hasher,
    IHostEnvironment environment, IConfiguration configuration)
{
    internal const string DemoEmployeePassword = "Tabel-demo-2026!";

    internal async Task InitializeAsync()
    {
        await db.Database.MigrateAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (await db.Employees.AnyAsync(employee => employee.Role == EmployeeRoles.Owner))
        {
            return;
        }

        var demo = environment.IsDevelopment() && configuration.GetValue<bool>("Demo:Enabled");
        var password = configuration["Bootstrap:OwnerPassword"];
        if (!demo && string.IsNullOrEmpty(password))
        {
            return;
        }
        if (!demo && (password!.Length < 12 || string.IsNullOrWhiteSpace(password)))
        {
            throw new InvalidOperationException("Для главного администратора задайте пароль длиной от 12 символов.");
        }
        if (await db.Employees.AnyAsync(employee => employee.Login == "admin"))
        {
            throw new InvalidOperationException("Логин admin уже занят в существующей базе.");
        }

        var seed = demo && configuration.GetValue<bool>("Demo:SeedData") &&
            !await db.Employees.AnyAsync() && !await db.Projects.AnyAsync();
        var owner = AddEmployee("admin", "Алексей Орлов", demo ? "admin" : password!, EmployeeRoles.Owner, demo);
        if (seed)
        {
            await SeedDemoAsync(owner);
        }
        else
        {
            await db.SaveChangesAsync();
        }
        await transaction.CommitAsync();
    }

    private async Task SeedDemoAsync(Employee owner)
    {
        var anna = AddEmployee("anna", "Анна Волкова", DemoEmployeePassword, EmployeeRoles.Employee, true);
        var ivan = AddEmployee("ivan", "Иван Кузнецов", DemoEmployeePassword, EmployeeRoles.Employee, true);
        var maria = AddEmployee("maria", "Мария Соколова", DemoEmployeePassword, EmployeeRoles.Employee, true);

        var portal = new Project { Code = "PORTAL", Name = "Портал сотрудников", IsActive = true };
        var support = new Project { Code = "HELP", Name = "Служба поддержки", IsActive = true };
        var archive = new Project { Code = "ARCH", Name = "Архив документов", IsActive = false };
        db.Projects.AddRange(portal, support, archive);

        var review = new WorkTask { Name = "Ревью прав доступа", Project = portal, AssignedEmployee = owner, IsActive = true };
        var integration = new WorkTask { Name = "Интеграция личного кабинета", Project = portal, AssignedEmployee = anna,
            IsActive = true, WorkflowState = TaskStates.Submitted };
        var documentation = new WorkTask { Name = "Документация API", Project = portal, AssignedEmployee = maria, IsActive = true };
        var dashboard = new WorkTask { Name = "Сводка обращений", Project = support, AssignedEmployee = ivan, IsActive = true };
        var onboarding = new WorkTask { Name = "Памятка для первой линии", Project = support, AssignedEmployee = maria, IsActive = true };
        var import = new WorkTask { Name = "Перенос справочников", Project = archive, AssignedEmployee = ivan,
            IsActive = false, WorkflowState = TaskStates.Accepted };
        db.Tasks.AddRange(review, integration, documentation, dashboard, onboarding, import);
        await db.SaveChangesAsync();

        var today = DateOnly.FromDateTime(DateTime.Today);
        for (var offset = -5; offset <= 0; offset++)
        {
            var date = today.AddDays(offset);
            AddEntry(owner, review, date, offset % 3 == 0 ? 8 : 4.5m, "Проверка требований и доступа");
            AddEntry(anna, integration, date, 5, "Разработка и сверка интеграции");
            AddEntry(ivan, offset < -2 ? import : dashboard, date, 6, "Обработка данных и проверка отчёта");
            AddEntry(maria, documentation, date, 3.5m, "Подготовка примеров для документации");
            AddEntry(maria, onboarding, date, 4.5m, "Проверка и обновление памятки");
        }
        AddEntry(owner, documentation, today, 1.25m, "Сверка документации с API");
        AddEntry(anna, documentation, today, 3, "Описание сценария входа");
        await db.SaveChangesAsync();
    }

    private Employee AddEmployee(string login, string name, string password, string role, bool demo)
    {
        var employee = new Employee { Login = login, Name = name, Role = role, IsDemo = demo };
        employee.PasswordHash = hasher.HashPassword(employee, password);
        db.Employees.Add(employee);
        return employee;
    }

    private void AddEntry(Employee employee, WorkTask task, DateOnly date, decimal hours, string description) =>
        db.TimeEntries.Add(new TimeEntry { EmployeeId = employee.Id, TaskId = task.Id, Date = date,
            Hours = hours, Description = description });
}
