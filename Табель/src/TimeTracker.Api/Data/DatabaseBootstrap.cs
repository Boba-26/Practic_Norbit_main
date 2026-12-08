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
        var demo = environment.IsDevelopment() && configuration.GetValue<bool>("Demo:Enabled");
        var seed = demo && configuration.GetValue<bool>("Demo:SeedData");
        var sample = !demo && configuration.GetValue<bool>("Bootstrap:SampleData");
        var existingOwner = await db.Employees.SingleOrDefaultAsync(employee => employee.Role == EmployeeRoles.Owner);
        if (existingOwner is not null)
        {
            if (seed && existingOwner.IsDemo)
            {
                if (!existingOwner.ExpandedDemoSeeded)
                {
                    await SeedExpandedDemoAsync(existingOwner, DemoEmployeePassword, demo: true);
                }
                if (!existingOwner.FreeDemoTasksSeeded)
                {
                    await SeedFreeTasksAsync(existingOwner);
                }
                if (!existingOwner.DemoJournalChecked)
                {
                    await ReconcileDemoJournalAsync(existingOwner);
                }
                await transaction.CommitAsync();
            }
            return;
        }

        var password = configuration["Bootstrap:OwnerPassword"];
        var samplePassword = configuration["Bootstrap:SamplePassword"];
        if (sample && (string.IsNullOrWhiteSpace(password) || password.Length < 12 ||
            string.IsNullOrWhiteSpace(samplePassword) || samplePassword.Length < 12 || samplePassword == password))
        {
            throw new InvalidOperationException("Для учебной базы задайте разные пароли администратора и сотрудников длиной от 12 символов.");
        }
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

        var seedNewDatabase = (seed || sample) &&
            !await db.Employees.AnyAsync() && !await db.Projects.AnyAsync();
        var owner = AddEmployee("admin", "Алексей Орлов", demo ? "admin" : password!, EmployeeRoles.Owner, demo);
        if (seedNewDatabase)
        {
            var employeePassword = demo ? DemoEmployeePassword : samplePassword!;
            await SeedDemoAsync(owner, employeePassword, demo);
            await SeedExpandedDemoAsync(owner, employeePassword, demo);
            await SeedFreeTasksAsync(owner);
            await ReconcileDemoJournalAsync(owner);
        }
        else
        {
            await db.SaveChangesAsync();
        }
        await transaction.CommitAsync();
    }

    private async Task SeedDemoAsync(Employee owner, string password, bool demo)
    {
        var anna = AddEmployee("anna", "Анна Волкова", password, EmployeeRoles.Employee, demo);
        var ivan = AddEmployee("ivan", "Иван Кузнецов", password, EmployeeRoles.Employee, demo);
        var maria = AddEmployee("maria", "Мария Соколова", password, EmployeeRoles.Employee, demo);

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
        AddEntry(owner, review, today, 1.25m, "Сверка документации с API");
        AddEntry(anna, integration, today, 3, "Описание сценария входа");
        await db.SaveChangesAsync();
    }

    private async Task SeedExpandedDemoAsync(Employee owner, string password, bool demo)
    {
        var people = new (string Login, string Name, string Avatar)[]
        {
            ("elena", "Елена Морозова", "star"), ("dmitry", "Дмитрий Лебедев", "mountain"),
            ("sofia", "София Соколова", "moon"), ("pavel", "Павел Власов", "wave"),
            ("nina", "Нина Крылова", "leaf"),
        };
        var usedLogins = await db.Employees.Select(person => person.Login).ToListAsync();
        var employees = new List<Employee> { owner };
        foreach (var person in people.Where(person => !usedLogins.Contains(person.Login)))
        {
            var employee = AddEmployee(person.Login, person.Name, password, EmployeeRoles.Employee, demo);
            employee.Avatar = person.Avatar;
            employees.Add(employee);
        }

        var catalog = new (string Code, string Name, string[] Tasks)[]
        {
            ("ONBRD", "Адаптация сотрудников", ["Маршрут первого рабочего дня", "Обновление памятки наставника", "Проверка анкеты новичка", "Макет портала адаптации"]),
            ("REPORT", "Операционная аналитика", ["Витрина показателей команды", "Выгрузка за квартал", "Сверка справочника отделов", "Проверка расчёта показателей"]),
            ("DESK", "Управление заявками", ["Сценарий согласования заявок", "Категории сервисных заявок", "Правила уведомлений", "Карточка запроса оборудования"]),
            ("MOBILE", "Мобильный кабинет", ["Экран рабочих уведомлений", "Тестирование авторизации", "Навигация по профилю", "Список команд в кабинете"]),
            ("DOCFLOW", "Согласование документов", ["Шаблон служебной записки", "Очередь согласования", "Приёмочные испытания", "Проверка маршрута подписания"]),
        };
        var usedCodes = await db.Projects.Select(project => project.Code).ToListAsync();
        var tasks = new List<WorkTask>();
        foreach (var item in catalog.Where(item => !usedCodes.Contains(item.Code)))
        {
            var project = new Project { Code = item.Code, Name = item.Name, IsActive = true };
            foreach (var name in item.Tasks)
            {
                var index = tasks.Count;
                var state = (index % 8) switch
                {
                    2 => TaskStates.Submitted,
                    3 => TaskStates.Accepted,
                    _ => TaskStates.Open
                };
                var task = new WorkTask
                {
                    Name = name, Project = project, IsActive = state != TaskStates.Accepted,
                    WorkflowState = state,
                    AssignedEmployee = index % 7 == 6 ? null : employees[index % employees.Count],
                    ReviewNote = index % 8 == 4 ? "Дополните результаты проверки примерами." : null
                };
                tasks.Add(task);
            }
        }
        db.Tasks.AddRange(tasks);
        owner.ExpandedDemoSeeded = true;
        await db.SaveChangesAsync();

        var today = DateOnly.FromDateTime(DateTime.Today);
        var occupiedDays = (await db.TimeEntries.Where(entry => entry.EmployeeId == owner.Id && entry.Date >= today.AddDays(-76))
            .Select(entry => entry.Date).Distinct().ToListAsync()).ToHashSet();
        for (var index = 0; index < employees.Count; index++)
        {
            var person = employees[index];
            var assigned = tasks.Where(task => task.AssignedEmployee == person).ToArray();
            if (assigned.Length == 0) continue;

            for (var offset = 0; offset <= 76; offset++)
            {
                var date = today.AddDays(-offset);
                if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ||
                    (offset + index * 3) % 13 == 6 || (person == owner && occupiedDays.Contains(date))) continue;

                var task = assigned[(offset + index) % assigned.Length];
                var hours = ((offset + index) % 7) switch
                {
                    0 => 1.5m, 1 => 3.25m, 2 => 5m, 3 => 8m, 4 => 9.25m, 5 => 11m, _ => 14m
                };
                var split = hours >= 5m ? 4m : 0m;
                AddEntry(person, task, date, hours - split, "Работа по задаче «" + task.Name + "»");
                if (split > 0m)
                {
                    AddEntry(person, assigned[(offset + index + 1) % assigned.Length], date, split,
                        "Сверка результатов и подготовка материалов");
                }
            }
        }
        await db.SaveChangesAsync();
    }

    private async Task SeedFreeTasksAsync(Employee owner)
    {
        var examples = new (string ProjectCode, string Name)[]
        {
            ("PORTAL", "Проверка уведомлений в личном кабинете"),
            ("REPORT", "Сверка показателей нового отчёта"),
            ("MOBILE", "Проверка формы обратной связи"),
            ("DESK", "Подготовка шаблонов ответов"),
            ("DOCFLOW", "Проверка выгрузки согласованных документов"),
            ("ONBRD", "Обновление чек-листа первого рабочего дня")
        };
        var codes = examples.Select(item => item.ProjectCode).ToArray();
        var projectIds = await db.Projects.Where(project => project.IsActive && codes.Contains(project.Code))
            .ToDictionaryAsync(project => project.Code, project => project.Id);
        foreach (var example in examples)
        {
            if (projectIds.TryGetValue(example.ProjectCode, out var projectId) &&
                !await db.Tasks.AnyAsync(task => task.ProjectId == projectId && task.Name == example.Name))
            {
                db.Tasks.Add(new WorkTask { Name = example.Name, ProjectId = projectId, IsActive = true });
            }
        }
        owner.FreeDemoTasksSeeded = true;
        await db.SaveChangesAsync();
    }

    private async Task ReconcileDemoJournalAsync(Employee owner)
    {
        var demoEmployeeIds = db.Employees.Where(employee => employee.IsDemo).Select(employee => employee.Id);
        var mismatched = await db.TimeEntries.Include(entry => entry.Task)
            .Where(entry => demoEmployeeIds.Contains(entry.EmployeeId) && entry.Task.AssignedEmployeeId != entry.EmployeeId)
            .ToListAsync();

        // Личная архивная копия сохраняет исходные название, проект, часы и вложения.
        foreach (var group in mismatched.GroupBy(entry => new { entry.EmployeeId, entry.TaskId }))
        {
            var original = group.First().Task;
            var archive = new WorkTask
            {
                Name = original.Name, ProjectId = original.ProjectId, IsActive = false,
                AssignedEmployeeId = group.Key.EmployeeId
            };
            foreach (var entry in group) entry.Task = archive;
        }
        owner.DemoJournalChecked = true;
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
