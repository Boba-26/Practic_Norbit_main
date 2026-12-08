using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TimeTracker.Api.Data;

/// <summary>Добавляет защищённую копию пароля, выданного при создании сотрудника.</summary>
[DbContext(typeof(TrackerDb))]
[Migration("202612080006_EmployeeCredentials")]
public sealed class EmployeeCredentials : Migration
{
    protected override void Up(MigrationBuilder migration) =>
        migration.AddColumn<string>(name: "ProtectedPassword", table: "Employees", nullable: true);

    protected override void Down(MigrationBuilder migration) =>
        migration.DropColumn(name: "ProtectedPassword", table: "Employees");
}
