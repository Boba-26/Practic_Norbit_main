using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TimeTracker.Api.Data;

/// <summary>Добавляет вложения проводок и признак замены исходного демонстрационного пароля.</summary>
[DbContext(typeof(TrackerDb))]
[Migration("202612080005_AttachmentsAndPasswordReset")]
public sealed class AttachmentsAndPasswordReset : Migration
{
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        ALTER TABLE Employees ADD COLUMN HasCustomPassword INTEGER NOT NULL DEFAULT 0;
        CREATE TABLE EntryAttachments (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            TimeEntryId INTEGER NOT NULL REFERENCES TimeEntries (Id) ON DELETE CASCADE,
            Name TEXT NOT NULL, Size INTEGER NOT NULL, Content BLOB NOT NULL
        );
        CREATE INDEX IX_EntryAttachments_TimeEntryId ON EntryAttachments (TimeEntryId);
        """);

    protected override void Down(MigrationBuilder migration) => migration.Sql("""
        DROP TABLE EntryAttachments;
        ALTER TABLE Employees DROP COLUMN HasCustomPassword;
        """);
}
