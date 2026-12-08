using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TimeTracker.Api.Data;

/// <summary>Переводит длительность с сотых долей часа на десятичное хранение.</summary>
[DbContext(typeof(TrackerDb))]
[Migration("202612080002_PreciseDurations")]
public sealed class PreciseDurations : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        // Раздельно переносим целую и дробную части, сохраняя значение до последней сотой.
        migration.Sql("""
            CREATE TABLE TimeEntries_Precise (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                EmployeeId INTEGER NOT NULL REFERENCES Employees (Id) ON DELETE RESTRICT,
                TaskId INTEGER NOT NULL REFERENCES Tasks (Id) ON DELETE RESTRICT,
                Date TEXT NOT NULL, Description TEXT NOT NULL,
                Hours TEXT NOT NULL
                    CONSTRAINT CK_TimeEntries_Hours CHECK (CAST(Hours AS REAL) > 0 AND CAST(Hours AS REAL) <= 24)
            );
            INSERT INTO TimeEntries_Precise (Id, EmployeeId, TaskId, Date, Description, Hours)
            SELECT Id, EmployeeId, TaskId, Date, Description,
                   printf('%d.%02d', HoursHundredths / 100, HoursHundredths % 100)
            FROM TimeEntries;
            UPDATE sqlite_sequence
            SET seq = MAX(seq, COALESCE((SELECT seq FROM sqlite_sequence WHERE name = 'TimeEntries'), 0))
            WHERE name = 'TimeEntries_Precise';
            DROP TABLE TimeEntries;
            ALTER TABLE TimeEntries_Precise RENAME TO TimeEntries;
            CREATE INDEX IX_TimeEntries_EmployeeId_Date ON TimeEntries (EmployeeId, Date);
            CREATE INDEX IX_TimeEntries_TaskId ON TimeEntries (TaskId);
            """);
    }

    protected override void Down(MigrationBuilder migration)
    {
        // Старая схема не хранит дробные значения точнее сотой. Блокируем откат при потере данных.
        migration.Sql("""
            CREATE TABLE TimeEntries_Hundredths (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                EmployeeId INTEGER NOT NULL REFERENCES Employees (Id) ON DELETE RESTRICT,
                TaskId INTEGER NOT NULL REFERENCES Tasks (Id) ON DELETE RESTRICT,
                Date TEXT NOT NULL, Description TEXT NOT NULL,
                HoursHundredths INTEGER NOT NULL
                    CONSTRAINT CK_TimeEntries_HoursHundredths CHECK (HoursHundredths BETWEEN 1 AND 2400)
            );
            INSERT INTO TimeEntries_Hundredths (Id, EmployeeId, TaskId, Date, Description, HoursHundredths)
            SELECT Id, EmployeeId, TaskId, Date, Description,
                   CASE
                       WHEN instr(Hours, '.') = 0 THEN CAST(Hours AS INTEGER) * 100
                       WHEN trim(substr(Hours, instr(Hours, '.') + 3), '0') = '' THEN
                           CAST(Hours AS INTEGER) * 100
                           + CAST(substr(substr(Hours, instr(Hours, '.') + 1) || '00', 1, 2) AS INTEGER)
                       ELSE NULL
                   END
            FROM TimeEntries;
            UPDATE sqlite_sequence
            SET seq = MAX(seq, COALESCE((SELECT seq FROM sqlite_sequence WHERE name = 'TimeEntries'), 0))
            WHERE name = 'TimeEntries_Hundredths';
            DROP TABLE TimeEntries;
            ALTER TABLE TimeEntries_Hundredths RENAME TO TimeEntries;
            CREATE INDEX IX_TimeEntries_EmployeeId_Date ON TimeEntries (EmployeeId, Date);
            CREATE INDEX IX_TimeEntries_TaskId ON TimeEntries (TaskId);
            """);
    }
}
