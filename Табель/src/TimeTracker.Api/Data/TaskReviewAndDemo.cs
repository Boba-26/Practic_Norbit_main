using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TimeTracker.Api.Data;

/// <summary>Добавляет комментарий проверки и отметку о заполнении расширенного демонабора.</summary>
[DbContext(typeof(TrackerDb))]
[Migration("202612080007_TaskReviewAndDemo")]
public sealed class TaskReviewAndDemo : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        migration.AddColumn<string>("ReviewNote", "Tasks", nullable: true);
        migration.AddColumn<bool>("ExpandedDemoSeeded", "Employees", nullable: false, defaultValue: false);
    }

    protected override void Down(MigrationBuilder migration)
    {
        migration.DropColumn("ReviewNote", "Tasks");
        migration.DropColumn("ExpandedDemoSeeded", "Employees");
    }
}
