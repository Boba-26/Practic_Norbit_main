using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TimeTracker.Api.Services;
using TimeTracker.Api.Data;

namespace TimeTracker.Api.Controllers;

/// <summary>Личный журнал проводок сотрудника.</summary>
[ApiController, Authorize, Route("api/v1/time-entries")]
[Produces("application/json")]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class TimeEntriesController(TimeJournal journal) : ControllerBase
{
    private const int MaxAttachmentBytes = 5 * 1024 * 1024;
    private static readonly JsonSerializerOptions FormJson = new(JsonSerializerDefaults.Web);
    private int EmployeeId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!, CultureInfo.InvariantCulture);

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
        DateOnly? monthStart = null;
        if (hasDate)
        {
            if (Request.Query[nameof(date)].Count != 1 || !TryDate(date, out var day))
            {
                return Problem(statusCode: 400, title: "Дата должна иметь формат ГГГГ-ММ-ДД.");
            }

            selectedDay = day;
        }

        if (hasMonth)
        {
            if (Request.Query[nameof(month)].Count != 1 || month?.Length != 7 || !TryDate(month + "-01", out var start))
            {
                return Problem(statusCode: 400, title: "Месяц должен иметь формат ГГГГ-ММ.");
            }

            monthStart = start;
        }

        return await journal.ListAsync(EmployeeId, selectedDay, monthStart, page, pageSize, ct);
    }

    /// <summary>Получить личные итоги за неделю выбранной даты, включая дни без проводок.</summary>
    /// <param name="date">Любой день недели в формате yyyy-MM-dd.</param>
    /// <param name="ct">Токен отмены запроса.</param>
    /// <response code="400">Дата отсутствует, задана несколько раз, имеет неверный формат или недоступна полная неделя.</response>
    [HttpGet("week")]
    [ProducesResponseType(400)]
    public async Task<ActionResult<WeekSummary>> Week([FromQuery, Required] string date, CancellationToken ct)
    {
        if (Request.Query[nameof(date)].Count != 1 || !TryDate(date, out var selected))
        {
            return Problem(statusCode: 400, title: "Укажите одну дату в формате ГГГГ-ММ-ДД.");
        }

        var week = await journal.WeekAsync(EmployeeId, selected, ct);
        return week is null
            ? Problem(statusCode: 400, title: "Для выбранной даты полная календарная неделя недоступна.")
            : week;
    }

    /// <summary>Получить свою проводку по идентификатору.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(404)]
    public async Task<ActionResult<EntryView>> Get(int id, CancellationToken ct)
    {
        var entry = await journal.FindAsync(EmployeeId, id, ct);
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

    /// <summary>Создать проводку с файлами в одной транзакции.</summary>
    /// <param name="entry">Данные проводки в формате JSON.</param>
    /// <param name="files">От одного до трёх файлов, до 5 МиБ каждый.</param>
    /// <param name="ct">Токен отмены.</param>
    [HttpPost("with-attachments")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(16 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxAttachmentBytes + 1024, ValueLengthLimit = 4096)]
    [ProducesResponseType(typeof(EntryView), 201)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    [ProducesResponseType(413)]
    public async Task<ActionResult<EntryView>> CreateWithAttachments(
        [FromForm, Required] string entry, [FromForm] List<IFormFile> files, CancellationToken ct)
    {
        EntryInput? input;
        try
        {
            input = JsonSerializer.Deserialize<EntryInput>(entry, FormJson);
        }
        catch (JsonException)
        {
            return Problem(statusCode: 400, title: "Некорректные данные проводки.");
        }
        if (input is null)
        {
            return Problem(statusCode: 400, title: "Укажите данные проводки.");
        }
        if (!TryValidateModel(input))
        {
            return ValidationProblem();
        }
        if (files.Count is < 1 or > 3 || files.Any(file => file.Length is < 1 or > MaxAttachmentBytes))
        {
            return Problem(statusCode: 400, title: "Прикрепите от одного до трёх непустых файлов, до 5 МиБ каждый.");
        }

        var attachments = new List<EntryAttachment>(files.Count);
        foreach (var file in files)
        {
            var name = Path.GetFileName(file.FileName.Replace('\\', '/'));
            name = string.Concat(name.Where(character => !char.IsControl(character))).Trim();
            if (string.IsNullOrEmpty(name) || name is "." or ".." || name.Length > 180)
            {
                return Problem(statusCode: 400, title: "Имя файла должно содержать от 1 до 180 символов.");
            }

            var bytes = new byte[(int)file.Length];
            await using var stream = file.OpenReadStream();
            await stream.ReadExactlyAsync(bytes, ct);
            attachments.Add(new EntryAttachment { Name = name, Size = bytes.Length, Content = bytes });
        }

        return await Write(null, input, ct, attachments);
    }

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
        return await journal.DeleteAsync(EmployeeId, id, ct) ? NoContent() : NotFound();
    }

    private async Task<ActionResult<EntryView>> Write(int? id, EntryInput input, CancellationToken ct,
        IReadOnlyList<EntryAttachment>? attachments = null)
    {
        var result = await journal.SaveAsync(EmployeeId, id, input, ct, attachments);
        return result.Status switch
        {
            EntryWriteStatus.EntryMissing => NotFound(),
            EntryWriteStatus.TaskMissing => Problem(statusCode: 404, title: "Задача не найдена."),
            EntryWriteStatus.TaskLocked => Problem(statusCode: 409,
                title: "Задачу существующей проводки нельзя изменить после её деактивации."),
            EntryWriteStatus.TaskInactive => Problem(statusCode: 409, title: "Выберите активную задачу."),
            EntryWriteStatus.TaskNotAssigned => Problem(statusCode: 409, title: "Списывать время можно только на свои задачи."),
            EntryWriteStatus.DailyLimitExceeded => Problem(statusCode: 409,
                title: "Сумма проводок за день не может превышать 24 часа.",
                detail: $"На выбранную дату доступно {result.AvailableHours:G29} ч."),
            EntryWriteStatus.Saved when result.Entry is { } entry && id is null =>
                CreatedAtAction(nameof(Get), new { id = entry.Id }, entry),
            EntryWriteStatus.Saved when result.Entry is { } entry => entry,
            _ => throw new InvalidOperationException("Сохранение проводки не вернуло результат.")
        };
    }

    private static bool TryDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
}
