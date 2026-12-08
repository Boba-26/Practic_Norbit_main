using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TimeTracker.Api.Data;

/// <summary>Восстанавливает однозначные назначения по ранее списанному времени.</summary>
[DbContext(typeof(TrackerDb))]
[Migration("202612080008_FreeTaskPickup")]
public sealed class FreeTaskPickup : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        migration.AddColumn<bool>("FreeDemoTasksSeeded", "Employees", nullable: false, defaultValue: false);
        migration.Sql("""
            WITH Contributors AS (
                SELECT TaskId, MIN(EmployeeId) AS EmployeeId
                FROM TimeEntries
                GROUP BY TaskId
                HAVING COUNT(DISTINCT EmployeeId) = 1
            )
            UPDATE Tasks
            SET AssignedEmployeeId = Contributors.EmployeeId
            FROM Contributors JOIN Employees ON Employees.Id = Contributors.EmployeeId
            WHERE Tasks.Id = Contributors.TaskId AND Employees.IsEnabled = 1
              AND Tasks.AssignedEmployeeId IS NULL AND Tasks.IsActive = 1 AND Tasks.WorkflowState = 'open';
            """);
    }

    protected override void Down(MigrationBuilder migration) =>
        migration.DropColumn("FreeDemoTasksSeeded", "Employees");
}
