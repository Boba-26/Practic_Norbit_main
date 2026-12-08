using System.Numerics;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TimeTracker.Api.Data;

namespace TimeTracker.Api.Services;

/// <summary>Применяет правила личного журнала к данным текущего сотрудника.</summary>
public sealed class TimeJournal(TrackerDb db)
{
    private const decimal DailyLimit = 24m;
    private const decimal DailyTarget = 8m;
    private static readonly BigInteger LimitUnits = HourTotals.ToUnits(DailyLimit);
    private static readonly BigInteger TargetUnits = HourTotals.ToUnits(DailyTarget);

    internal async Task<EntryPage> ListAsync(int employeeId, DateOnly? day, DateOnly? monthStart,
        int page, int pageSize, CancellationToken ct)
    {
        var query = OwnEntries(employeeId).AsNoTracking();
        if (day is { } selected)
        {
            query = query.Where(entry => entry.Date == selected);
        }

        if (monthStart is { } start)
        {
            var end = new DateOnly(start.Year, start.Month, DateTime.DaysInMonth(start.Year, start.Month));
            query = query.Where(entry => entry.Date >= start && entry.Date <= end);
        }

        // Строки, количество и сумма относятся к одному снимку. Чтение не захватывает право записи.
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            var connection = (SqliteConnection)db.Database.GetDbConnection();
            await using var snapshot = connection.BeginTransaction(deferred: true);
            await using var transaction = await db.Database.UseTransactionAsync(snapshot, ct);
            var count = await query.CountAsync(ct);
            var units = await HourTotals.SumAsync(query, ct);
            var items = await query.OrderByDescending(entry => entry.Date).ThenByDescending(entry => entry.Id)
                .Skip((page - 1) * pageSize).Take(pageSize).Select(EntryView.Select).ToArrayAsync(ct);
            await transaction!.CommitAsync(ct);

            var summary = day is { } date ? Summarize(date, units) : null;
            return new EntryPage(items, page, pageSize, count, HourTotals.ToDecimal(units), summary);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    internal async Task<WeekSummary?> WeekAsync(int employeeId, DateOnly date, CancellationToken ct)
    {
        const int weekLength = 7;
        var start = date.AddDays(-(((int)date.DayOfWeek + 6) % weekLength));
        if (start.DayNumber > DateOnly.MaxValue.DayNumber - (weekLength - 1))
        {
            return null;
        }

        var end = start.AddDays(weekLength - 1);
        var totals = await ReadDailyTotalsAsync(employeeId, start, end, ct);
        return new WeekSummary(start, end, DescribeDays(start, totals));
    }

    internal async Task<EmployeeActivity?> ActivityAsync(int employeeId, DateOnly date, CancellationToken ct)
    {
        const int precedingDays = 11 * 7;
        var monday = date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
        if (monday.DayNumber < precedingDays || monday.DayNumber > DateOnly.MaxValue.DayNumber - 6)
        {
            return null;
        }

        var start = monday.AddDays(-precedingDays);
        var end = monday.AddDays(6);
        var totals = await ReadDailyTotalsAsync(employeeId, start, end, ct);
        var total = totals.Aggregate(BigInteger.Zero, (sum, day) => sum + day);
        return new EmployeeActivity(start, end, HourTotals.ToDecimal(total),
            totals.Count(day => day > BigInteger.Zero), DescribeDays(start, totals));
    }

    private async Task<BigInteger[]> ReadDailyTotalsAsync(int employeeId, DateOnly start, DateOnly end, CancellationToken ct)
    {
        var totals = new BigInteger[end.DayNumber - start.DayNumber + 1];
        var rows = OwnEntries(employeeId).AsNoTracking()
            .Where(entry => entry.Date >= start && entry.Date <= end)
            .Select(entry => new { entry.Date, entry.Hours });
        // Поток читает только дату и длительность за один диапазон индекса (сотрудник, дата).
        await foreach (var row in rows.AsAsyncEnumerable().WithCancellation(ct))
        {
            totals[row.Date.DayNumber - start.DayNumber] += HourTotals.ToUnits(row.Hours);
        }

        return totals;
    }

    private static DaySummary[] DescribeDays(DateOnly start, BigInteger[] totals) =>
        totals.Select((hours, index) => Summarize(start.AddDays(index), hours)).ToArray();

    internal Task<EntryView?> FindAsync(int employeeId, int id, CancellationToken ct) =>
        OwnEntries(employeeId).AsNoTracking().Where(entry => entry.Id == id)
            .Select(EntryView.Select).SingleOrDefaultAsync(ct);

    internal async Task<bool> DeleteAsync(int employeeId, int id, CancellationToken ct) =>
        await OwnEntries(employeeId).Where(entry => entry.Id == id).ExecuteDeleteAsync(ct) > 0;

    internal async Task<EntryWriteResult> SaveAsync(int employeeId, int? id, EntryInput input, CancellationToken ct,
        IReadOnlyList<EntryAttachment>? attachments = null)
    {
        // SQLite начинает запись до проверки задачи и суммы. Конкурентный запрос читает уже обновлённые данные.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var entries = OwnEntries(employeeId);
        var entry = id is null ? null : await entries.Include(item => item.Task)
            .SingleOrDefaultAsync(item => item.Id == id.Value, ct);
        if (id is not null && entry is null)
        {
            return new EntryWriteResult(EntryWriteStatus.EntryMissing);
        }

        if (entry is { Task.IsActive: false } && entry.TaskId != input.TaskId)
        {
            return new EntryWriteResult(EntryWriteStatus.TaskLocked);
        }

        var task = await db.Tasks.FindAsync([input.TaskId], ct);
        if (task is null)
        {
            return new EntryWriteResult(EntryWriteStatus.TaskMissing);
        }

        if (!task.IsActive && entry?.TaskId != task.Id)
        {
            return new EntryWriteResult(EntryWriteStatus.TaskInactive);
        }
        var choosingTask = entry?.TaskId != task.Id;
        if (choosingTask && task.AssignedEmployeeId is { } assigneeId && assigneeId != employeeId)
        {
            return new EntryWriteResult(EntryWriteStatus.TaskAlreadyAssigned);
        }

        var date = input.Date!.Value;
        var excludedId = id.GetValueOrDefault();
        var units = await HourTotals.SumAsync(entries.Where(item => item.Date == date && item.Id != excludedId), ct);
        if (units + HourTotals.ToUnits(input.Hours) > LimitUnits)
        {
            var available = HourTotals.ToDecimal(BigInteger.Max(BigInteger.Zero, LimitUnits - units));
            return new EntryWriteResult(EntryWriteStatus.DailyLimitExceeded, AvailableHours: available);
        }

        if (choosingTask && task.AssignedEmployeeId is null && task.WorkflowState == TaskStates.Open)
        {
            task.AssignedEmployeeId = employeeId;
        }
        if (entry is null)
        {
            entry = new TimeEntry { EmployeeId = employeeId, Description = "" };
            foreach (var attachment in attachments ?? [])
            {
                entry.Attachments.Add(attachment);
            }
            db.TimeEntries.Add(entry);
        }

        entry.Date = date;
        entry.TaskId = task.Id;
        entry.Hours = input.Hours;
        entry.Description = input.Description.Trim();
        await db.SaveChangesAsync(ct);
        var result = await FindAsync(employeeId, entry.Id, ct);
        await transaction.CommitAsync(ct);
        return new EntryWriteResult(EntryWriteStatus.Saved, result);
    }

    private IQueryable<TimeEntry> OwnEntries(int employeeId) =>
        db.TimeEntries.Where(entry => entry.EmployeeId == employeeId);

    private static DaySummary Summarize(DateOnly date, BigInteger units)
    {
        var status = units.CompareTo(TargetUnits) switch { < 0 => "below", 0 => "met", _ => "above" };
        return new DaySummary(date, HourTotals.ToDecimal(units), DailyTarget, status);
    }
}

internal enum EntryWriteStatus
{
    Saved,
    EntryMissing,
    TaskMissing,
    TaskLocked,
    TaskInactive,
    TaskAlreadyAssigned,
    DailyLimitExceeded
}

internal sealed record EntryWriteResult(EntryWriteStatus Status, EntryView? Entry = null, decimal AvailableHours = 0);
