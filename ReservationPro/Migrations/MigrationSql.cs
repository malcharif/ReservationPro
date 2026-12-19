using Microsoft.EntityFrameworkCore.Migrations;

namespace ReservationPro.Migrations
{
    /// <summary>
    /// Idempotent DDL helpers. The production databases were partly changed by hand over the years
    /// (e.g. Person.FirstLastName exists there but has no migration), so the Dec 2026 migrations only
    /// add what is missing and can be run safely more than once.
    /// </summary>
    internal static class MigrationSql
    {
        public static void AddColumnIfMissing(this MigrationBuilder mb, string table, string column, string definition)
        {
            mb.Sql($"IF COL_LENGTH(N'[dbo].[{table}]', N'{column}') IS NULL EXEC(N'ALTER TABLE [dbo].[{table}] ADD [{column}] {definition.Replace("'", "''")}');");
        }

        public static void CreateIndexIfMissing(this MigrationBuilder mb, string name, string table, string columns, string filter = null)
        {
            var where = filter == null ? "" : " WHERE " + filter;
            // dynamic SQL so a script run as one batch never fails on columns added earlier in the same batch
            mb.Sql($"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'{name}' AND object_id = OBJECT_ID(N'[dbo].[{table}]')) EXEC(N'CREATE INDEX [{name}] ON [dbo].[{table}] ({columns}){where}');");
        }

        public static void DropIndexIfExists(this MigrationBuilder mb, string name, string table)
        {
            mb.Sql($"IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'{name}' AND object_id = OBJECT_ID(N'[dbo].[{table}]')) DROP INDEX [{name}] ON [dbo].[{table}];");
        }

        public static void DropColumnIfExists(this MigrationBuilder mb, string table, string column)
        {
            mb.Sql($"IF COL_LENGTH(N'[dbo].[{table}]', N'{column}') IS NOT NULL EXEC(N'ALTER TABLE [dbo].[{table}] DROP COLUMN [{column}]');");
        }
    }
}
