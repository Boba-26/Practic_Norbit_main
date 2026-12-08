using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.FirstOrDefault() ?? "http://localhost:5187";
// Разные контейнеры cookie имитируют двух сотрудников и анонимного посетителя.
using var first = Connect();
using var second = Connect();
using var guest = Connect();
var key = Guid.NewGuid().ToString("N")[..10];
const string day = "2026-12-08";
const string month = "2026-12";
const string otherDay = "2026-11-30";
const string raceDay = "2026-12-09";
const string precisionDay = "2026-12-10";

await Send(guest, "GET", "time-entries", 401);
await Send(first, "POST", "sessions", 401, new { login = key, password = "wrong" });
await SignIn(first, "a" + key);
await SignIn(second, "b" + key);
await Send(first, "GET", "sessions/current", 200);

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

var task = Id(await Send(first, "POST", "tasks", 201, Task("Интеграция")));
var otherProject = Id(await Send(first, "POST", "projects", 201, new { name = "Внутренние сервисы", code = "Y" + key, isActive = true }));
var alternate = Id(await Send(first, "POST", "tasks", 201, new { name = "Документация", projectId = otherProject, isActive = true }));
var taskPath = $"tasks/{task}";
var taskCard = await Send(first, "GET", taskPath, 200);
Check(taskCard.GetProperty("projectId").GetInt32() == project, "Задача связана с выбранным проектом");
var tasks = await Send(first, "GET", "tasks", 200);
Check(tasks.EnumerateArray().Any(item => Id(item) == alternate), "Созданная задача присутствует в списке");
await Send(first, "DELETE", projectPath, 409);

await Summary(first, 0, "below");
foreach (var hours in new[] { -1m, 0m, 24.01m })
{
    await Send(first, "POST", "time-entries", 400, Entry(task, hours));
}
await Send(first, "POST", "time-entries", 400, Entry(task, 1, "2026-02-30"));
await Send(first, "POST", "time-entries", 400, Entry(task, 1, "2026-12-08T12:00:00"));
await Send(first, "POST", "time-entries", 404, Entry(int.MaxValue, 1));
await Send(first, "POST", "time-entries", 400, new { date = day, hours = 1, taskId = task, description = "строка\nвторая" });
var entry = Id(await Send(first, "POST", "time-entries", 201, Entry(task, 3.25m)));
var entryPath = $"time-entries/{entry}";
await Summary(first, 3.25m, "below");
var repeat = Id(await Send(first, "POST", "time-entries", 201, Entry(task, 4.75m)));
await Summary(first, 8, "met");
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
await Send(first, "DELETE", taskPath, 409);
await Summary(first, 20.75m, "above");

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
await Send(second, "POST", "time-entries", 201, Entry(alternate, 24));
await Summary(second, 24, "above");
// Даже минимальная положительная десятичная длительность должна нарушить лимит в 24 часа.
const decimal smallestHour = 0.0000000000000000000000000001m;
await Send(second, "POST", "time-entries", 409, Entry(alternate, smallestHour));
await Send(second, "POST", "time-entries", 201, Entry(alternate, 7.999m, precisionDay));
await Send(second, "POST", "time-entries", 201, Entry(alternate, 0.001m, precisionDay));
await Summary(second, 8, "met", precisionDay);
var exactEntry = await Send(second, "POST", "time-entries", 201, Entry(alternate, smallestHour, precisionDay));
Check(exactEntry.GetProperty("hours").GetDecimal() == smallestHour, "Дробная длительность сохранена точно");
var exactDay = await Send(second, "GET", $"time-entries?date={precisionDay}", 200);
Check(exactDay.GetProperty("day").GetProperty("status").GetString() == "above", "Статус учитывает даже минимальное превышение нормы");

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

await Send(first, "DELETE", $"time-entries/{repeat}", 204);
await Send(first, "DELETE", $"time-entries/{repeat}", 404);
var disposableProject = Id(await Send(first, "POST", "projects", 201, new { name = "Архив", code = "X" + key, isActive = false }));
var disposableTask = Id(await Send(first, "POST", "tasks", 201, new { name = "Архив", projectId = disposableProject, isActive = false }));
await Send(first, "DELETE", $"tasks/{disposableTask}", 204);
await Send(first, "DELETE", $"projects/{disposableProject}", 204);
await Send(first, "DELETE", "sessions/current", 204);
await Send(first, "GET", "sessions/current", 401);

using var swagger = await guest.GetAsync("/swagger/v1/swagger.json");
swagger.EnsureSuccessStatusCode();
var openApi = await swagger.Content.ReadFromJsonAsync<JsonElement>();
var paths = openApi.GetProperty("paths");
foreach (var route in new[] { "projects", "tasks", "time-entries", "employees", "sessions" })
{
    Check(paths.GetProperty("/api/v1/" + route).GetProperty("post").TryGetProperty("summary", out _),
        $"Swagger содержит XML-документацию маршрута {route}");
}
Console.WriteLine("Все HTTP-проверки пройдены.");

HttpClient Connect() => new(new HttpClientHandler
{
    CookieContainer = new CookieContainer(),
    AllowAutoRedirect = false,
})
{
    BaseAddress = new Uri(baseUrl),
    Timeout = TimeSpan.FromSeconds(40),
};

async Task SignIn(HttpClient client, string login)
{
    const string password = "Local-acceptance-2026!";
    await Send(client, "POST", "employees", 201, new { login, name = "Тестовый сотрудник", password });
    await Send(client, "POST", "sessions", 200, new { login, password });
}

async Task Summary(HttpClient client, decimal hours, string status, string date = day)
{
    var response = await Send(client, "GET", "time-entries?date=" + date, 200);
    var summary = response.GetProperty("day");
    Check(summary.GetProperty("hours").GetDecimal() == hours, $"Часы за {date}: {hours}");
    Check(summary.GetProperty("status").GetString() == status, $"Статус за {date}: {status}");
}

object Task(string name, bool isActive = true) => new { name, projectId = project, isActive };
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
