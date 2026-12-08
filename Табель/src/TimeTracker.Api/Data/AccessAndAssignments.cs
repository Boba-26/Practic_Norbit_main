using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TimeTracker.Api.Data;

/// <summary>Добавляет роли, ключи сессий и состояния назначенных задач.</summary>
[DbContext(typeof(TrackerDb))]
[Migration("202612080003_AccessAndAssignments")]
public sealed class AccessAndAssignments : Migration
{
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        ALTER TABLE Employees ADD COLUMN Role TEXT NOT NULL DEFAULT 'employee'
            CHECK (Role IN ('employee', 'administrator', 'owner'));
        ALTER TABLE Employees ADD COLUMN SessionKey TEXT NOT NULL DEFAULT '';
        ALTER TABLE Employees ADD COLUMN IsDemo INTEGER NOT NULL DEFAULT 0;
        UPDATE Employees SET SessionKey = lower(hex(randomblob(16)));
        CREATE UNIQUE INDEX IX_Employees_OnlyOwner ON Employees (Role) WHERE Role = 'owner';

        CREATE TRIGGER Employees_ProtectOwner
        BEFORE UPDATE OF Role ON Employees WHEN OLD.Role = 'owner' AND NEW.Role <> 'owner'
        BEGIN
            SELECT RAISE(ABORT, 'The owner role cannot be revoked.');
        END;

        ALTER TABLE Tasks ADD COLUMN AssignedEmployeeId INTEGER REFERENCES Employees (Id) ON DELETE RESTRICT;
        ALTER TABLE Tasks ADD COLUMN WorkflowState TEXT NOT NULL DEFAULT 'open'
            CHECK (WorkflowState IN ('open', 'submitted', 'accepted'));
        CREATE INDEX IX_Tasks_AssignedEmployeeId ON Tasks (AssignedEmployeeId);
        """);

    protected override void Down(MigrationBuilder migration) => migration.Sql("""
        DROP INDEX IX_Tasks_AssignedEmployeeId;
        ALTER TABLE Tasks DROP COLUMN WorkflowState;
        ALTER TABLE Tasks DROP COLUMN AssignedEmployeeId;
        DROP TRIGGER Employees_ProtectOwner;
        DROP INDEX IX_Employees_OnlyOwner;
        ALTER TABLE Employees DROP COLUMN IsDemo;
        ALTER TABLE Employees DROP COLUMN SessionKey;
        ALTER TABLE Employees DROP COLUMN Role;
        """);
}
