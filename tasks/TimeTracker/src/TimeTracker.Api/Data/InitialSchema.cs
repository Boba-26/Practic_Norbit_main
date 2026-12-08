using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TimeTracker.Api.Data;

[DbContext(typeof(TrackerDb))]
[Migration("202612080001_InitialSchema")]
public sealed class InitialSchema : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        migration.Sql("""
            CREATE TABLE Projects (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL, Code TEXT NOT NULL, IsActive INTEGER NOT NULL
            );
            CREATE UNIQUE INDEX IX_Projects_Code ON Projects (Code);
            CREATE TABLE Employees (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Login TEXT NOT NULL, Name TEXT NOT NULL, PasswordHash TEXT NOT NULL
            );
            CREATE UNIQUE INDEX IX_Employees_Login ON Employees (Login);
            CREATE TABLE Tasks (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL, IsActive INTEGER NOT NULL,
                ProjectId INTEGER NOT NULL REFERENCES Projects (Id) ON DELETE RESTRICT
            );
            CREATE INDEX IX_Tasks_ProjectId ON Tasks (ProjectId);
            CREATE TABLE TimeEntries (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                EmployeeId INTEGER NOT NULL REFERENCES Employees (Id) ON DELETE RESTRICT,
                TaskId INTEGER NOT NULL REFERENCES Tasks (Id) ON DELETE RESTRICT,
                Date TEXT NOT NULL, Description TEXT NOT NULL,
                HoursHundredths INTEGER NOT NULL
                    CONSTRAINT CK_TimeEntries_HoursHundredths CHECK (HoursHundredths BETWEEN 1 AND 2400)
            );
            CREATE INDEX IX_TimeEntries_EmployeeId_Date ON TimeEntries (EmployeeId, Date);
            CREATE INDEX IX_TimeEntries_TaskId ON TimeEntries (TaskId);
            """);
    }

    protected override void Down(MigrationBuilder migration)
    {
        migration.DropTable("TimeEntries");
        migration.DropTable("Tasks");
        migration.DropTable("Employees");
        migration.DropTable("Projects");
    }
}
