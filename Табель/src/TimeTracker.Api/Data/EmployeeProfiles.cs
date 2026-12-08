using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TimeTracker.Api.Data;

/// <summary>Добавляет настройки профиля и отзыв доступа сотрудников с сохранением журнала.</summary>
[DbContext(typeof(TrackerDb))]
[Migration("202612080004_EmployeeProfiles")]
public sealed class EmployeeProfiles : Migration
{
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        ALTER TABLE Employees ADD COLUMN Avatar TEXT NOT NULL DEFAULT 'initials';
        ALTER TABLE Employees ADD COLUMN IsEnabled INTEGER NOT NULL DEFAULT 1;
        CREATE TRIGGER Employees_ProtectOwnerAccess
        BEFORE UPDATE OF IsEnabled ON Employees WHEN OLD.Role = 'owner' AND NEW.IsEnabled = 0
        BEGIN
            SELECT RAISE(ABORT, 'The owner account cannot be disabled.');
        END;
        """);

    protected override void Down(MigrationBuilder migration) => migration.Sql("""
        DROP TRIGGER Employees_ProtectOwnerAccess;
        ALTER TABLE Employees DROP COLUMN IsEnabled;
        ALTER TABLE Employees DROP COLUMN Avatar;
        """);
}
