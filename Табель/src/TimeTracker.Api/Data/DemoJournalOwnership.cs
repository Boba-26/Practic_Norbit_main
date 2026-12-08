using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TimeTracker.Api.Data;

/// <summary>Добавляет отметку о проверке принадлежности проводок на демонстрационной базе.</summary>
[DbContext(typeof(TrackerDb))]
[Migration("202612080009_DemoJournalOwnership")]
public sealed class DemoJournalOwnership : Migration
{
    protected override void Up(MigrationBuilder migration) =>
        migration.AddColumn<bool>("DemoJournalChecked", "Employees", nullable: false, defaultValue: false);

    protected override void Down(MigrationBuilder migration) =>
        migration.DropColumn("DemoJournalChecked", "Employees");
}
