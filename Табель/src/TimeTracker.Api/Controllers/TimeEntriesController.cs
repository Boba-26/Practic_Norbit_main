using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TimeTracker.Api.Data;

namespace TimeTracker.Api.Controllers;

/// <summary>Личный журнал проводок сотрудника.</summary>
[ApiController, Authorize, Route("api/v1/time-entries")]
[Produces("application/json")]
public sealed class TimeEntriesController(TrackerDb db) : ControllerBase
{
    private const decimal DailyLimit = 24m;
    private const decimal DailyTarget = 8m;
    private static readonly System.Numerics.BigInteger LimitUnits = HourTotals.ToUnits(DailyLimit);
    private static readonly System.Numerics.BigInteger TargetUnits = HourTotals.ToUnits(DailyTarget);
    private int EmployeeId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!, CultureInfo.InvariantCulture);
    private IQueryable<TimeEntry> OwnEntries => db.TimeEntries.Where(entry => entry.EmployeeId == EmployeeId);

    /// <summary>Получить проводки и сумму часов за всё время, день или месяц.</summary>
    /// <param name="date">Календарная дата в формате yyyy-MM-dd.</param>
    /// <param name="month">Календарный месяц в формате yyyy-MM.</param>
    /// <param name="page">Номер страницы, начиная с 1.</param>
    /// <param name="pageSize">Количество записей на странице.</param>
    /// <param name="ct">Токен отмены запроса.</param>
    /// <response code="400">Неверный формат или одновременно указаны дата и месяц.</response>
    [HttpGet]
    [ProducesResponseType(400)]
    public async Task<ActionResult<EntryPage>> List([FromQuery] string? date, [FromQuery] string? month,
        [FromQuery, Range(1, 10_000_000)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 25,
        CancellationToken ct = default)
    {
        // Модель привязки ASP.NET преобразует пустую строку в null. Наличие
        // параметра позволяет отличить отсутствие фильтра от ошибочного ввода.
        var hasDate = Request.Query.ContainsKey(nameof(date));
        var hasMonth = Request.Query.ContainsKey(nameof(month));
        if (hasDate && hasMonth)
        {
            return Problem(statusCode: 400, title: "Укажите только дату или только месяц.");
        }

        DateOnly? selectedDay = null;
        var query = OwnEntries.AsNoTracking();
        if (hasDate)
        {
            if (Request.Query[nameof(date)].Count != 1 || !TryDate(date, out var day))
            {
                return Problem(statusCode: 400, title: "Дата должна иметь формат ГГГГ-ММ-ДД.");
            }

            selectedDay = day;
            query = query.Where(entry => entry.Date == day);
        }

        if (hasMonth)
        {
            if (Request.Query[nameof(month)].Count != 1 || month?.Length != 7 || !TryDate(month + "-01", out var start))
            {
                return Problem(statusCode: 400, title: "Месяц должен иметь формат ГГГГ-ММ.");
            }

            var end = new DateOnly(start.Year, start.Month, DateTime.DaysInMonth(start.Year, start.Month));
            query = query.Where(entry => entry.Date >= start && entry.Date <= end);
        }

        // Один снимок данных для суммы, количества и строк страницы.
        await db.Database.OpenConnectionAsync(ct);
        var connection = (SqliteConnection)db.Database.GetDbConnection();
        await using var snapshot = connection.BeginTransaction(deferred: true);
        await db.Database.UseTransactionAsync(snapshot, ct);
        var count = await query.CountAsync(ct);
        var units = await HourTotals.SumAsync(query, ct);
        var total = HourTotals.ToDecimal(units);
        var items = await query.OrderByDescending(entry => entry.Date).ThenByDescending(entry => entry.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).Select(EntryView.Select).ToArrayAsync(ct);
        await snapshot.CommitAsync(ct);

        var summary = selectedDay is { } selected
            ? new DaySummary(selected, total, DailyTarget, units < TargetUnits ? "below" : units == TargetUnits ? "met" : "above")
            : null;
        return new EntryPage(items, page, pageSize, count, total, summary);
    }

    /// <summary>Получить свою проводку по идентификатору.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(404)]
    public async Task<ActionResult<EntryView>> Get(int id, CancellationToken ct)
    {
        var entry = await FindView(id, ct);
        return entry is null ? NotFound() : entry;
    }

    /// <summary>Списать время на активную задачу.</summary>
    /// <response code="201">Проводка создана. Заголовок Location содержит адрес проводки.</response>
    /// <response code="400">Укажите календарную дату, задачу, однострочное описание и длительность больше нуля, до 24 часов.</response>
    /// <response code="404">Задача не найдена.</response>
    /// <response code="409">Задача неактивна или превышен лимит 24 часа.</response>
    [HttpPost]
    [ProducesResponseType(typeof(EntryView), 201)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public Task<ActionResult<EntryView>> Create(EntryInput input, CancellationToken ct) => Write(null, input, ct);

    /// <summary>Изменить свою проводку. Для неактивной задачи её выбор заблокирован.</summary>
    /// <response code="404">Проводка текущего сотрудника или задача не найдена.</response>
    /// <response code="409">Операция нарушает ограничение по задаче или суточный лимит.</response>
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(EntryView), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public Task<ActionResult<EntryView>> Update(int id, EntryInput input, CancellationToken ct) => Write(id, input, ct);

    /// <summary>Удалить свою проводку.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(204)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var changed = await OwnEntries.Where(entry => entry.Id == id).ExecuteDeleteAsync(ct);
        return changed == 0 ? NotFound() : NoContent();
    }

    private async Task<ActionResult<EntryView>> Write(int? id, EntryInput input, CancellationToken ct)
    {
        // SQLite захватывает право записи до чтения суммы и состояния задач.
        // Параллельная запись ждёт завершения этой транзакции и проверяет уже обновлённые данные.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var entry = id is null ? null : await OwnEntries.Include(item => item.Task)
            .SingleOrDefaultAsync(item => item.Id == id.Value, ct);
        if (id is not null && entry is null)
        {
            return NotFound();
        }

        if (entry is { Task.IsActive: false } && entry.TaskId != input.TaskId)
        {
            return Problem(statusCode: 409, title: "Задачу существующей проводки нельзя изменить после её деактивации.");
        }

        var task = await db.Tasks.FindAsync([input.TaskId], ct);
        if (task is null)
        {
            return Problem(statusCode: 404, title: "Задача не найдена.");
        }

        if (!task.IsActive && entry?.TaskId != task.Id)
        {
            return Problem(statusCode: 409, title: "Выберите активную задачу.");
        }

        var date = input.Date!.Value;
        var excludedId = id.GetValueOrDefault();
        var entriesForDay = OwnEntries.Where(item => item.Date == date && item.Id != excludedId);
        var currentUnits = await HourTotals.SumAsync(entriesForDay, ct);
        if (currentUnits + HourTotals.ToUnits(input.Hours) > LimitUnits)
        {
            var available = HourTotals.ToDecimal(LimitUnits - currentUnits);
            return Problem(statusCode: 409, title: "Сумма проводок за день не может превышать 24 часа.",
                detail: $"На выбранную дату доступно {available:G29} ч.");
        }

        if (entry is null)
        {
            entry = new TimeEntry { EmployeeId = EmployeeId, Description = "" };
            db.TimeEntries.Add(entry);
        }

        entry.Date = date;
        entry.TaskId = task.Id;
        entry.Hours = input.Hours;
        entry.Description = input.Description.Trim();
        await db.SaveChangesAsync(ct);
        var view = (await FindView(entry.Id, ct))!;
        await transaction.CommitAsync(ct);

        return id is null ? CreatedAtAction(nameof(Get), new { id = entry.Id }, view) : view;
    }

    private Task<EntryView?> FindView(int id, CancellationToken ct) =>
        OwnEntries.AsNoTracking().Where(entry => entry.Id == id).Select(EntryView.Select).SingleOrDefaultAsync(ct);

    private static bool TryDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
}
