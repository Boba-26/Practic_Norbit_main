using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.FirstOrDefault() ?? "http://localhost:5187";
// Разные контейнеры cookie имитируют двух сотрудников и анонимного посетителя.
var firstCookies = new CookieContainer();
using var first = Connect(firstCookies);
using var second = Connect();
using var guest = Connect();
using var owner = Connect();
var key = Guid.NewGuid().ToString("N")[..10];
const string day = "2026-12-08";
const string month = "2026-12";
const string otherDay = "2026-11-30";
const string raceDay = "2026-12-09";
const string precisionDay = "2026-12-10";
const string weekStart = "2026-12-07";
const string weekEnd = "2026-12-13";
const string weekPath = "time-entries/week";

await Send(guest, "GET", "time-entries", 401);
await Send(guest, "GET", $"{weekPath}?date={day}", 401);
await Send(guest, "POST", "employees", 401, new { login = key, password = "Local-acceptance-2026!" });
await Send(first, "POST", "sessions", 401, new { login = key, password = "wrong" });
var ownerProfile = await Send(owner, "POST", "sessions", 200, new { login = "admin", password = "admin" });
await SignIn(first, "a" + key);
await SignIn(second, "b" + key);
var firstId = Id(await Send(first, "GET", "sessions/current", 200));
var secondId = Id(await Send(second, "GET", "sessions/current", 200));
var firstRole = $"employees/{firstId}/administrator";
var secondRole = $"employees/{secondId}/administrator";
var secondCredentials = $"employees/{secondId}/credentials";
var grant = new { isAdministrator = true };
var revoke = new { isAdministrator = false };
await Send(first, "GET", "employees", 403);
await Send(first, "POST", "employees", 403, new { login = key, password = "Local-acceptance-2026!" });
await Send(guest, "GET", secondCredentials, 404);
await Send(first, "GET", secondCredentials, 404);
await Send(first, "GET", $"employees/{secondId}/activity?date={day}", 403);
await Send(first, "PUT", firstRole, 403, grant);
await Send(first, "POST", "projects", 403, new { name = "Портал", code = key, isActive = true });
Check(ownerProfile.GetProperty("role").GetString() == "owner", "Главный администратор создан");
await Send(owner, "DELETE", $"employees/{Id(ownerProfile)}", 409);
await Send(owner, "GET", $"employees/{Id(ownerProfile)}/credentials", 404);
await Send(owner, "PUT", $"employees/{Id(ownerProfile)}/administrator", 409, revoke);
await Send(owner, "PUT", firstRole, 200, grant);
var directory = await Send(first, "GET", "employees", 200);
foreach (var person in directory.EnumerateArray())
{
    Check(person.GetProperty("isEnabled").GetBoolean(), "В списке только действующие сотрудники");
    Check(!person.EnumerateObject().Any(field => field.Name.Contains("password", StringComparison.OrdinalIgnoreCase)),
        "В списке нет паролей, хешей и шифртекста");
}
await Send(first, "PUT", secondRole, 200, grant);
await Send(owner, "GET", secondCredentials, 404);
await Send(second, "GET", "employees", 200);
await Send(second, "PUT", firstRole, 403, revoke);
await Send(owner, "PUT", secondRole, 200, revoke);
await Send(second, "GET", "employees", 403);
await Send(second, "PUT", "sessions/current/profile", 400, new { name = "Профиль", avatar = "../avatar" });
var editedProfile = await Send(second, "PUT", "sessions/current/profile", 200,
    new { name = "Второй сотрудник", avatar = "star", role = "owner" });
Check(editedProfile.GetProperty("name").GetString() == "Второй сотрудник"
    && editedProfile.GetProperty("avatar").GetString() == "star"
    && editedProfile.GetProperty("role").GetString() == "employee", "Сотрудник меняет только имя и аватар");
foreach (var query in new[] { "", "?date=", "?date=08.12.2026", "?date=2026-02-29", "?date=2026-12-08T12:00:00", "?date=9999-12-31" })
{
    await Send(first, "GET", weekPath + query, 400);
}
var emptyWeek = await Week(first, day, weekStart, weekEnd);
foreach (var summary in emptyWeek.EnumerateArray())
{
    CheckStatus(summary, 0, "below");
}

var project = Id(await Send(first, "POST", "projects", 201, new { name = "Портал", code = key, isActive = true }));
var projectPath = $"projects/{project}";
await Send(first, "POST", "projects", 409, new { name = "Повтор", code = key.ToUpperInvariant(), isActive = true });
await Send(first, "PUT", projectPath, 200, new { name = "Корпоративный портал", code = key, isActive = true });
var projectCard = await Send(first, "GET", projectPath, 200);
Check(projectCard.GetProperty("name").GetString() == "Корпоративный портал", "Имя проекта обновлено");
Check(projectCard.GetProperty("code").GetString() == key.ToUpperInvariant(), "Код проекта нормализован");
Check(projectCard.GetProperty("isActive").GetBoolean(), "Признак активности проекта сохранён");
var projects = await Send(first, "GET", "projects", 200);
Check(projects.EnumerateArray().Any(item => Id(item) == project), "Созданный проект присутствует в списке");
await Send(first, "POST", "projects", 400, new { name = "Строка\nПеренос", code = "BAD", isActive = true });
await Send(first, "POST", "tasks", 404, new { name = "Нет проекта", projectId = int.MaxValue, isActive = true });

var task = Id(await Send(first, "POST", "tasks", 201, new { name = "Интеграция", projectId = project, isActive = true }));
var otherProject = Id(await Send(first, "POST", "projects", 201, new { name = "Внутренние сервисы", code = "Y" + key, isActive = true }));
var alternate = Id(await Send(first, "POST", "tasks", 201, new { name = "Документация", projectId = otherProject, isActive = true, assignedEmployeeId = firstId }));
var secondTask = Id(await Send(first, "POST", "tasks", 201, new { name = "Подготовка примеров", projectId = otherProject, isActive = true, assignedEmployeeId = secondId }));
var taskPath = $"tasks/{task}";
var taskCard = await Send(first, "GET", taskPath, 200);
Check(taskCard.GetProperty("projectId").GetInt32() == project, "Задача связана с выбранным проектом");
var tasks = await Send(first, "GET", "tasks", 200);
Check(tasks.EnumerateArray().Any(item => Id(item) == alternate), "Созданная задача присутствует в списке");

await Summary(first, 0, "below");
foreach (var hours in new[] { -1m, 0m, 24.01m })
{
    await Send(first, "POST", "time-entries", 400, Entry(task, hours));
}
await Send(first, "POST", "time-entries", 400, Entry(task, 1, "2026-02-30"));
await Send(first, "POST", "time-entries", 400, Entry(task, 1, "2026-12-08T12:00:00"));
await Send(first, "POST", "time-entries", 404, Entry(int.MaxValue, 1));
await Send(first, "POST", "time-entries", 400, new { date = day, hours = 1, taskId = task, description = "строка\nвторая" });
await Send(first, "POST", "time-entries", 409, Entry(task, 3.25m));
await Send(first, "PUT", taskPath + "/claim", 200);
var entry = Id(await Send(first, "POST", "time-entries", 201, Entry(task, 3.25m)));
await Send(second, "PUT", taskPath + "/claim", 409);
await Send(second, "POST", "time-entries", 409, Entry(task, 1));
var entryPath = $"time-entries/{entry}";
await Summary(first, 3.25m, "below");
var repeat = Id(await Send(first, "POST", "time-entries", 201, Entry(task, 4.75m)));
await Summary(first, 8, "met");
var metWeek = await Week(first, weekEnd, weekStart, weekEnd);
CheckStatus(metWeek[1], 8, "met");
var secondProjectEntry = Id(await Send(first, "POST", "time-entries", 201, Entry(alternate, 16)));
await Summary(first, 24, "above");
await Send(first, "POST", "time-entries", 409, Entry(alternate, 0.01m));
await Send(first, "PUT", entryPath, 200, Entry(task, 3.25m));
await Send(first, "PUT", entryPath, 409, Entry(task, 3.26m));
await Send(first, "GET", entryPath, 200);

await Send(first, "PUT", taskPath, 200, Task("Интеграция", false));
await Send(first, "POST", "time-entries", 409, Entry(task, 1, otherDay));
await Send(first, "PUT", entryPath, 409, Entry(alternate, 3.25m));
await Send(first, "PUT", $"time-entries/{secondProjectEntry}", 409, Entry(task, 16));
await Send(first, "PUT", entryPath, 200, Entry(task, 3, otherDay));
await Send(first, "DELETE", taskPath, 204);
await Send(first, "GET", taskPath, 404);
await Send(first, "DELETE", taskPath, 404);
await Send(first, "PUT", taskPath, 404, Task("Интеграция"));
var deletedTaskEntry = await Send(first, "GET", entryPath, 200);
Check(deletedTaskEntry.GetProperty("taskIsDeleted").GetBoolean() &&
    deletedTaskEntry.GetProperty("taskName").GetString() == "Интеграция", "Удалённая задача видна в старой проводке");
await Summary(first, 20.75m, "above");
var updatedWeek = await Week(first, weekStart, weekStart, weekEnd);
CheckStatus(updatedWeek[1], 20.75m, "above");
var previousWeek = await Week(first, otherDay, otherDay, "2026-12-06");
CheckStatus(previousWeek[0], 3, "below");

var monthly = await Send(first, "GET", $"time-entries?month={month}&pageSize=1", 200);
Check(monthly.GetProperty("totalCount").GetInt32() == 2, "Количество за месяц");
Check(monthly.GetProperty("items").GetArrayLength() == 1, "Размер страницы");
Check(monthly.GetProperty("totalHours").GetDecimal() == 20.75m, "Месячный итог не зависит от пагинации");
var nextPage = await Send(first, "GET", $"time-entries?month={month}&pageSize=1&page=2", 200);
Check(Id(monthly.GetProperty("items")[0]) != Id(nextPage.GetProperty("items")[0]), "Запись не дублируется на соседних страницах");
var all = await Send(first, "GET", "time-entries", 200);
Check(all.GetProperty("totalCount").GetInt32() == 3, "Все записи, включая другой месяц");
await Send(first, "GET", $"time-entries?date={day}&month={month}", 400);
await Send(first, "GET", "time-entries?month=2026-13", 400);
await Send(first, "GET", "time-entries?date=08.12.2026", 400);
await Send(first, "GET", "time-entries?pageSize=0", 400);

await Summary(second, 0, "below");
await Send(second, "GET", entryPath, 404);
await Send(second, "PUT", entryPath, 404, Entry(alternate, 1));
await Send(second, "DELETE", entryPath, 404);
await Send(second, "POST", "time-entries", 201, Entry(secondTask, 24));
await Summary(second, 24, "above");
// Даже минимальная положительная десятичная длительность должна нарушить лимит в 24 часа.
const decimal smallestHour = 0.0000000000000000000000000001m;
await Send(second, "POST", "time-entries", 409, Entry(secondTask, smallestHour));
await Send(second, "POST", "time-entries", 201, Entry(secondTask, 7.999m, precisionDay));
await Send(second, "POST", "time-entries", 201, Entry(secondTask, 0.001m, precisionDay));
await Summary(second, 8, "met", precisionDay);
var exactEntry = await Send(second, "POST", "time-entries", 201, Entry(secondTask, smallestHour, precisionDay));
Check(exactEntry.GetProperty("hours").GetDecimal() == smallestHour, "Дробная длительность сохранена точно");
var exactDay = await Send(second, "GET", $"time-entries?date={precisionDay}", 200);
Check(exactDay.GetProperty("day").GetProperty("status").GetString() == "above", "Статус учитывает даже минимальное превышение нормы");
var secondWeek = await Week(second, precisionDay, weekStart, weekEnd);
CheckStatus(secondWeek[1], 24, "above");
Check(secondWeek[3].GetProperty("status").GetString() == "above",
    "Недельный статус использует точную сумму при минимальном превышении 8 часов");

using (var request1 = Request("POST", "time-entries", Entry(alternate, 13, raceDay)))
using (var request2 = Request("POST", "time-entries", Entry(alternate, 13, raceDay)))
{
    var responses = await System.Threading.Tasks.Task.WhenAll(first.SendAsync(request1), first.SendAsync(request2));
    using var left = responses[0];
    using var right = responses[1];
    Check(responses.Select(item => (int)item.StatusCode).Order().SequenceEqual([201, 409]),
        "При параллельной записи обе операции не должны пройти");
}
await Summary(first, 13, "above", raceDay);
var concurrentWeek = await Week(first, raceDay, weekStart, weekEnd);
CheckStatus(concurrentWeek[1], 20.75m, "above");
CheckStatus(concurrentWeek[2], 13, "above");
CheckStatus(concurrentWeek[3], 0, "below");

// Воскресенье входит в ту же неделю при смене года. Следующий понедельник открывает отдельный период.
await Send(first, "POST", "time-entries", 201, Entry(alternate, 2.5m, "2026-12-31"));
await Send(first, "POST", "time-entries", 201, Entry(alternate, 8, "2027-01-03"));
await Send(first, "POST", "time-entries", 201, Entry(alternate, 9, "2027-01-04"));
var yearBoundary = await Week(first, "2027-01-03", "2026-12-28", "2027-01-03");
CheckStatus(yearBoundary[3], 2.5m, "below");
CheckStatus(yearBoundary[6], 8, "met");
var nextWeek = await Week(first, "2027-01-04", "2027-01-04", "2027-01-10");
CheckStatus(nextWeek[0], 9, "above");

await Send(first, "DELETE", $"time-entries/{repeat}", 204);
await Send(first, "DELETE", $"time-entries/{repeat}", 404);
var afterDelete = await Week(first, day, weekStart, weekEnd);
CheckStatus(afterDelete[1], 16, "above");
var disposableProject = Id(await Send(first, "POST", "projects", 201, new { name = "Архив", code = "X" + key, isActive = false }));
var claimRace = Id(await Send(first, "POST", "tasks", 201, new { name = "Свободная задача", projectId = otherProject, isActive = true }));
using (var request1 = Request("PUT", $"tasks/{claimRace}/claim", null))
using (var request2 = Request("PUT", $"tasks/{claimRace}/claim", null))
{
    var claims = await System.Threading.Tasks.Task.WhenAll(first.SendAsync(request1), second.SendAsync(request2));
    using var left = claims[0];
    using var right = claims[1];
    Check(claims.Select(item => (int)item.StatusCode).Order().SequenceEqual([200, 409]),
        "У одной свободной задачи может быть только один исполнитель");
}
var disposableTask = Id(await Send(first, "POST", "tasks", 201, new { name = "Архив", projectId = disposableProject, isActive = false }));
await Send(first, "DELETE", $"tasks/{disposableTask}", 204);
var assigned = Id(await Send(first, "POST", "tasks", 201, new
{
    name = "Задача на приёмку", projectId = otherProject, isActive = true,
}));
var assignedPath = $"tasks/{assigned}";
var assignment = new { assignedEmployeeId = secondId };
await Send(second, "PUT", assignedPath + "/assignment", 403, assignment);
await Send(first, "PUT", assignedPath + "/assignment", 404, new { assignedEmployeeId = int.MaxValue });
var assignedView = await Send(first, "PUT", assignedPath + "/assignment", 200, assignment);
Check(assignedView.GetProperty("assignedEmployeeId").GetInt32() == secondId &&
    assignedView.GetProperty("projectId").GetInt32() == otherProject, "Назначение меняет исполнителя, сохраняя проект");
await Send(first, "PUT", assignedPath + "/submission", 403);
await Send(first, "PUT", assignedPath + "/acceptance", 409);
await Send(second, "PUT", assignedPath + "/acceptance", 403);
var rejection = new { reviewNote = "Добавить результаты проверки." };
await Send(first, "PUT", assignedPath + "/rejection", 409, rejection);
var submitted = await Send(second, "PUT", assignedPath + "/submission", 200);
Check(submitted.GetProperty("workflowState").GetString() == "submitted", "Исполнитель передал задачу на приёмку");
await Send(second, "GET", assignedPath + "/review", 403);
await Send(second, "PUT", assignedPath + "/rejection", 403, rejection);
var returned = await Send(first, "PUT", assignedPath + "/rejection", 200, rejection);
Check(returned.GetProperty("workflowState").GetString() == "open" && returned.GetProperty("isActive").GetBoolean() &&
    returned.GetProperty("assignedEmployeeId").GetInt32() == secondId &&
    returned.GetProperty("reviewNote").GetString() == rejection.reviewNote, "Задача возвращена исполнителю с комментарием");
await Send(second, "PUT", assignedPath + "/submission", 200);
var feedback = new { reviewNote = "Результат принят.\nСпасибо за примеры." };
var accepted = await Send(first, "PUT", assignedPath + "/acceptance", 200, feedback);
var employeeReview = await Send(second, "GET", assignedPath, 200);
Check(employeeReview.GetProperty("reviewNote").GetString() == feedback.reviewNote, "Исполнитель видит отзыв по принятой задаче");
await Send(first, "PUT", assignedPath + "/assignment", 409, assignment);
Check(!accepted.GetProperty("isActive").GetBoolean() && accepted.GetProperty("workflowState").GetString() == "accepted",
    "Приёмка закрывает задачу для новых списаний");
await Send(second, "POST", "time-entries", 409, Entry(assigned, 1, "2026-12-11"));
await Send(first, "DELETE", assignedPath, 204);
await Send(first, "DELETE", $"tasks/{claimRace}", 204);
await Send(first, "DELETE", $"projects/{disposableProject}", 204);
await Send(first, "GET", $"employees/{secondId}/activity?date=08.12.2026", 400);
var activity = await Send(first, "GET", $"employees/{secondId}/activity?date={day}", 200);
var activityDays = activity.GetProperty("days");
Check(activityDays.GetArrayLength() == 84, "Календарь содержит 12 полных недель");
Check(activity.GetProperty("start").GetString() == "2026-09-21"
    && activity.GetProperty("end").GetString() == "2026-12-13", "Границы календаря");
var dateActivity = activityDays.EnumerateArray().Single(item => item.GetProperty("date").GetString() == day);
CheckStatus(dateActivity, 24, "above");
await Send(second, "GET", "sessions/current", 200);
await Send(first, "DELETE", $"employees/{secondId}", 204);
var freedTask = await Send(first, "GET", $"tasks/{secondTask}", 200);
Check(freedTask.GetProperty("assignedEmployeeId").ValueKind == JsonValueKind.Null &&
    freedTask.GetProperty("workflowState").GetString() == "open", "Активная задача удалённого сотрудника снова свободна");
await Send(first, "GET", secondCredentials, 404);
var activeDirectory = await Send(first, "GET", "employees", 200);
Check(!activeDirectory.EnumerateArray().Any(person => Id(person) == secondId), "Удалённый сотрудник отсутствует в списке");
await Send(second, "GET", "sessions/current", 401);
await Send(second, "POST", "sessions", 401, new { login = "b" + key, password = "Local-acceptance-2026!" });
var inactiveActivity = await Send(first, "GET", $"employees/{secondId}/activity?date={day}", 200);
Check(inactiveActivity.GetProperty("totalHours").GetDecimal() == activity.GetProperty("totalHours").GetDecimal(),
    "Отключение аккаунта сохраняет статистику");
var recreated = await Send(owner, "POST", "employees", 201, new { login = "b" + key, password = "Local-recreated-2026!" });
Check(Id(recreated) != secondId, "Повторный логин получает новый аккаунт");
await Send(second, "POST", "sessions", 200, new { login = "b" + key, password = "Local-recreated-2026!" });
await Summary(second, 0, "below");

const string attachmentDay = "2026-07-12";
using (var multipart = new MultipartFormDataContent())
{
    multipart.Add(new StringContent(JsonSerializer.Serialize(Entry(alternate, 24, attachmentDay))), "entry");
    multipart.Add(new StringContent("Проверка содержимого"), "files", "notes.txt");
    using var response = await first.PostAsync("/api/v1/time-entries/with-attachments", multipart);
    Check(response.StatusCode == HttpStatusCode.Created,
        "Проводка с файлом должна создаться: " + await response.Content.ReadAsStringAsync());
    var fileEntry = await response.Content.ReadFromJsonAsync<JsonElement>();
    Check(fileEntry.GetProperty("attachmentCount").GetInt32() == 1, "Отображается количество вложений");
    var listPath = $"time-entries/{Id(fileEntry)}/attachments";
    var files = await Send(first, "GET", listPath, 200);
    var downloadPath = listPath + "/" + Id(files[0]);
    await Send(owner, "GET", listPath, 404);
    await Send(owner, "GET", downloadPath, 404);
    using var download = await first.GetAsync("/api/v1/" + downloadPath);
    Check(download.Content.Headers.ContentDisposition?.DispositionType == "attachment"
        && await download.Content.ReadAsStringAsync() == "Проверка содержимого", "Загружается исходный файл");

    var reviewPath = $"tasks/{alternate}/review";
    await Send(owner, "GET", reviewPath, 404);
    await Send(first, "PUT", $"tasks/{alternate}/submission", 200);
    await Send(guest, "GET", reviewPath, 401);
    var materials = await Send(owner, "GET", reviewPath, 200);
    var material = materials.EnumerateArray().Single(item => Id(item) == Id(fileEntry));
    Check(material.GetProperty("description").GetString() == "Разработка", "Администратор видит описание проводки");
    var reviewFile = reviewPath + $"/entries/{Id(fileEntry)}/attachments/{Id(files[0])}";
    await Send(guest, "GET", reviewFile, 401);
    using var reviewDownload = await owner.GetAsync("/api/v1/" + reviewFile);
    Check(reviewDownload.IsSuccessStatusCode && await reviewDownload.Content.ReadAsStringAsync() == "Проверка содержимого",
        "Администратор скачивает файл только через проверяемую задачу");
    await Send(owner, "GET", $"tasks/{assigned}/review/entries/{Id(fileEntry)}/attachments/{Id(files[0])}", 404);
    await Send(owner, "PUT", $"tasks/{alternate}/rejection", 200, new { reviewNote = "Нужны подробности." });
    await Send(owner, "GET", reviewFile, 404);

    using var extra = new MultipartFormDataContent();
    extra.Add(new StringContent(JsonSerializer.Serialize(Entry(alternate, 1, attachmentDay))), "entry");
    extra.Add(new StringContent("Не должно сохраниться"), "files", "second.txt");
    using var rejected = await first.PostAsync("/api/v1/time-entries/with-attachments", extra);
    Check(rejected.StatusCode == HttpStatusCode.Conflict, "Вложения не обходят лимит 24 часа");
    var saved = await Send(first, "GET", "time-entries?date=" + attachmentDay, 200);
    Check(saved.GetProperty("totalCount").GetInt32() == 1, "Отклонённая проводка не появилась в журнале");
    await Send(owner, "PUT", $"tasks/{alternate}/assignment", 200, new { assignedEmployeeId = Id(ownerProfile) });
    var archivedEntry = await Send(first, "GET", $"time-entries/{Id(fileEntry)}", 200);
    Check(archivedEntry.GetProperty("taskId").GetInt32() != alternate && !archivedEntry.GetProperty("taskIsActive").GetBoolean(),
        "При смене исполнителя проводка остаётся в личном журнале автора на архивной задаче");
    await Send(first, "GET", listPath, 200);
    await Send(owner, "GET", listPath, 404);
    await Send(owner, "DELETE", $"projects/{otherProject}", 204);
    await Send(first, "GET", $"projects/{otherProject}", 404);
    await Send(first, "GET", $"tasks/{alternate}", 404);
    await Send(first, "POST", "tasks", 404, new { name = "Призрак", projectId = otherProject, isActive = true });
    var beforeRemoval = await Send(first, "GET", $"time-entries/{Id(fileEntry)}", 200);
    Check(beforeRemoval.GetProperty("taskIsDeleted").GetBoolean() &&
        beforeRemoval.GetProperty("projectCode").GetString() == ("Y" + key).ToUpperInvariant(), "Данные проекта остались в проводке");
    await Send(first, "GET", listPath, 200);
    var replacementProject = await Send(first, "POST", "projects", 201, new
        { name = "Новый проект с тем же кодом", code = "Y" + key, isActive = true });
    Check(Id(replacementProject) != otherProject, "Повторный код проекта получает новый идентификатор");
    await Send(first, "DELETE", $"time-entries/{Id(fileEntry)}", 204);
    await Send(first, "GET", downloadPath, 404);
}
using var parallelSession = Connect();
await Send(parallelSession, "POST", "sessions", 200, new { login = "a" + key, password = "Local-acceptance-2026!" });
var endpoint = new Uri(baseUrl);
var oldSessionCookies = new CookieContainer();
oldSessionCookies.SetCookies(endpoint, firstCookies.GetCookieHeader(endpoint));
using var oldSession = Connect(oldSessionCookies);
await Send(oldSession, "GET", "sessions/current", 200);
await Send(first, "DELETE", "sessions/current", 204);
await Send(first, "GET", "sessions/current", 401);
await Send(oldSession, "GET", "sessions/current", 401);
await Send(parallelSession, "GET", "sessions/current", 200);

using var swagger = await guest.GetAsync("/swagger/v1/swagger.json");
swagger.EnsureSuccessStatusCode();
var openApi = await swagger.Content.ReadFromJsonAsync<JsonElement>();
var paths = openApi.GetProperty("paths");
Check(!paths.TryGetProperty("/api/v1/employees/{id}/credentials", out _), "API просмотра паролей отсутствует");
var weekOperation = paths.GetProperty("/api/v1/" + weekPath).GetProperty("get");
Check(weekOperation.TryGetProperty("summary", out _), "Swagger содержит описание недельного календаря");
Check(weekOperation.GetProperty("responses").TryGetProperty("400", out _),
    "Swagger документирует неверную дату недели");
foreach (var route in new[] { "projects", "tasks", "time-entries", "employees", "sessions" })
{
    Check(paths.GetProperty("/api/v1/" + route).GetProperty("post").TryGetProperty("summary", out _),
        $"Swagger содержит XML-документацию маршрута {route}");
}
Console.WriteLine("Все HTTP-проверки пройдены.");

HttpClient Connect(CookieContainer? cookies = null) => new(new HttpClientHandler
{
    CookieContainer = cookies ?? new CookieContainer(),
    AllowAutoRedirect = false,
})
{
    BaseAddress = new Uri(baseUrl),
    Timeout = TimeSpan.FromSeconds(40),
};

async Task SignIn(HttpClient client, string login)
{
    const string password = "Local-acceptance-2026!";
    await Send(owner, "POST", "employees", 201, new { login, password });
    await Send(client, "POST", "sessions", 200, new { login, password });
}

async Task Summary(HttpClient client, decimal hours, string status, string date = day)
{
    var response = await Send(client, "GET", "time-entries?date=" + date, 200);
    CheckStatus(response.GetProperty("day"), hours, status);
}

async Task<JsonElement> Week(HttpClient client, string anchor, string start, string end)
{
    var response = await Send(client, "GET", $"{weekPath}?date={anchor}", 200);
    Check(response.GetProperty("start").GetString() == start, $"Начало недели для {anchor}: {start}");
    Check(response.GetProperty("end").GetString() == end, $"Конец недели для {anchor}: {end}");
    var days = response.GetProperty("days");
    Check(days.GetArrayLength() == 7, "Календарь содержит семь дней");
    var monday = DateOnly.ParseExact(start, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    for (var index = 0; index < days.GetArrayLength(); index++)
    {
        var expectedDate = monday.AddDays(index).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        Check(days[index].GetProperty("date").GetString() == expectedDate, $"Позиция календаря {index}: {expectedDate}");
        Check(days[index].GetProperty("targetHours").GetDecimal() == 8, $"Норма за {expectedDate}: 8 часов");
    }

    return days;
}

static void CheckStatus(JsonElement summary, decimal hours, string status)
{
    var date = summary.GetProperty("date").GetString();
    Check(summary.GetProperty("hours").GetDecimal() == hours, $"Часы за {date}: {hours}");
    Check(summary.GetProperty("status").GetString() == status, $"Статус за {date}: {status}");
}

object Task(string name, bool isActive = true) => new { name, projectId = project, isActive, assignedEmployeeId = firstId };
static object Entry(int taskId, decimal hours, string date = day) => new { taskId, hours, date, description = "Разработка" };
static int Id(JsonElement item) => item.GetProperty("id").GetInt32();

static HttpRequestMessage Request(string method, string path, object? body) =>
    new(new HttpMethod(method), "/api/v1/" + path) { Content = body is null ? null : JsonContent.Create(body) };

static async Task<JsonElement> Send(HttpClient client, string method, string path, int expected, object? body = null)
{
    using var request = Request(method, path, body);
    using var response = await client.SendAsync(request);
    var payload = await response.Content.ReadAsStringAsync();
    Check((int)response.StatusCode == expected, $"{method} {path}: ожидался {expected}, получен {response.StatusCode}. {payload}");
    if (expected == 200 && method == "GET"
        && (path.StartsWith("time-entries", StringComparison.Ordinal) || path == "sessions/current"))
    {
        Check(response.Headers.CacheControl?.NoStore == true, $"{method} {path}: данные сотрудника нельзя кешировать");
    }
    if (expected == 201 && path != "employees")
    {
        Check(response.Headers.Location is not null, $"{method} {path}: заголовок Location");
    }
    Console.WriteLine($"{expected} {method} {path}");
    if (payload.Length == 0) return default;
    using var json = JsonDocument.Parse(payload);
    return json.RootElement.Clone();
}

static void Check(bool success, string message)
{
    if (!success) throw new InvalidOperationException(message);
}
