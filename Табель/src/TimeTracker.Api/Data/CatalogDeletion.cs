using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TimeTracker.Api.Data;

/// <summary>Сохраняет ссылки истории при удалении проектов, задач и аккаунтов.</summary>
[DbContext(typeof(TrackerDb))]
[Migration("202612080010_CatalogDeletion")]
public sealed class CatalogDeletion : Migration
{
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        ALTER TABLE Projects ADD COLUMN IsDeleted INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE Tasks ADD COLUMN IsDeleted INTEGER NOT NULL DEFAULT 0;
        DROP INDEX IX_Projects_Code;
        CREATE UNIQUE INDEX IX_Projects_Code ON Projects (Code) WHERE IsDeleted = 0;
        DROP INDEX IX_Employees_Login;
        CREATE UNIQUE INDEX IX_Employees_Login ON Employees (Login) WHERE IsEnabled = 1;
        """);

    protected override void Down(MigrationBuilder migration) => migration.Sql("""
        DROP INDEX IX_Employees_Login;
        CREATE UNIQUE INDEX IX_Employees_Login ON Employees (Login);
        DROP INDEX IX_Projects_Code;
        CREATE UNIQUE INDEX IX_Projects_Code ON Projects (Code);
        ALTER TABLE Tasks DROP COLUMN IsDeleted;
        ALTER TABLE Projects DROP COLUMN IsDeleted;
        """);
}
