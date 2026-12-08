using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TimeTracker.Api.Data;

/// <summary>Удаляет восстанавливаемые пароли и переносит сессии на хеши случайных токенов.</summary>
[DbContext(typeof(TrackerDb))]
[Migration("202612080011_HashOnlyCredentials")]
public sealed class HashOnlyCredentials : Migration
{
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        PRAGMA secure_delete = ON;
        ALTER TABLE Employees DROP COLUMN ProtectedPassword;
        ALTER TABLE Employees DROP COLUMN HasCustomPassword;
        ALTER TABLE Employees DROP COLUMN SessionKey;
        CREATE TABLE EmployeeSessions (
            TokenHash TEXT NOT NULL PRIMARY KEY,
            EmployeeId INTEGER NOT NULL REFERENCES Employees (Id) ON DELETE CASCADE,
            ExpiresAtUnix INTEGER NOT NULL
        );
        CREATE INDEX IX_EmployeeSessions_EmployeeId ON EmployeeSessions (EmployeeId);
        CREATE INDEX IX_EmployeeSessions_ExpiresAtUnix ON EmployeeSessions (ExpiresAtUnix);
        """);

    protected override void Down(MigrationBuilder migration) => migration.Sql("""
        DROP TABLE EmployeeSessions;
        ALTER TABLE Employees ADD COLUMN SessionKey TEXT NOT NULL DEFAULT '';
        UPDATE Employees SET SessionKey = lower(hex(randomblob(16)));
        ALTER TABLE Employees ADD COLUMN HasCustomPassword INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE Employees ADD COLUMN ProtectedPassword TEXT;
        """);
}
