using App.Application.Features.Processes;
using App.Persistence.ProcessData;
using Before = App.Tests.Code.TableEdits.Before;

namespace App.Tests.Rules
{
    /// <summary>
    /// The migration the page designer's "Edit table…" writes with the class (docs/processes/data-tables.md "Edit table";
    /// TableEditSql): one file per database, plain ASCII SQL with names in double quotes; what is removed first, then what is
    /// renamed, then what changes (by its new name); each change only where the column is still as it was (SQL Server: COL_LENGTH,
    /// PostgreSQL: information_schema or IF EXISTS); a renamed column's key and indexes take its new name - the names the product
    /// gives them - and SQL Server drops a column's key, indexes and default before it drops or changes the column.
    /// </summary>
    public sealed class TableEditSqlTests
    {
        private static readonly IReadOnlyDictionary<string, string> Scripts = Make();

        private static IReadOnlyDictionary<string, string> Make()
        {
            var problems = new List<string>();
            var model = DataModels.Find(typeof(Before.ShelfProcess), problems).Single();
            Assert.Empty(problems);
            ColumnShape Shape(string column) => ColumnShape.Of(model.Schema.Single(c => c.Name == column));
            return TableEditSql.Scripts(model, "Shelf_Box",
            [
                new TableColumnChange("Label", Shape("Label"), RenameTo: "Title"),
                new TableColumnChange("OwnerId", Shape("OwnerId"), RenameTo: "KeeperId"),
                new TableColumnChange("Note", Shape("Note"), Remove: true),
                new TableColumnChange("Count", Shape("Count"), After: Shape("Count") with { IsNullable = false }),
                new TableColumnChange("Size", Shape("Size"), After: Shape("Size") with { Length = 40 })
            ]);
        }

        [Fact]
        public void SQL_Servers_file_removes_then_renames_then_changes_each_only_where_the_column_is_as_it_was()
        {
            var sql = Scripts["SqlServer"];

            Assert.All(sql, c => Assert.True(c < 128, "ASCII only"));
            int At(string line)
            {
                var at = sql.IndexOf(line, StringComparison.Ordinal);
                Assert.True(at >= 0, $"the file has: {line}");
                return at;
            }
            var removed = At("ALTER TABLE \"process\".\"Shelf_Box\" DROP COLUMN \"Note\";");
            Assert.True(At("IF COL_LENGTH('process.Shelf_Box', 'Note') IS NOT NULL") < removed);
            // A rename: the empty column the product added under the new name makes room (its default and index first), the
            // column is renamed, its index and key follow.
            var renamed = At("EXEC sp_rename 'process.Shelf_Box.Label', 'Title', 'COLUMN';");
            Assert.True(removed < renamed);
            Assert.True(At("ALTER TABLE \"process\".\"Shelf_Box\" DROP CONSTRAINT IF EXISTS \"DF_Shelf_Box_Title\";") < At("ALTER TABLE \"process\".\"Shelf_Box\" DROP COLUMN IF EXISTS \"Title\";"));
            Assert.True(At("DROP INDEX IF EXISTS \"IX_Shelf_Box_Title\" ON \"process\".\"Shelf_Box\";") < renamed);
            Assert.True(renamed < At("IF INDEXPROPERTY(OBJECT_ID('process.Shelf_Box'), 'IX_Shelf_Box_Label', 'IndexID') IS NOT NULL "
                + "EXEC sp_rename 'process.Shelf_Box.IX_Shelf_Box_Label', 'IX_Shelf_Box_Title', 'INDEX';"));
            At("IF OBJECT_ID('process.FK_Shelf_Box_OwnerId') IS NOT NULL EXEC sp_rename 'process.FK_Shelf_Box_OwnerId', 'FK_Shelf_Box_KeeperId', 'OBJECT';");
            At("EXEC sp_rename 'process.Shelf_Box.OwnerId', 'KeeperId', 'COLUMN';");
            // A change: without the column's default (and key and indexes, which the product makes again), by its type and NULL.
            var required = At("ALTER TABLE \"process\".\"Shelf_Box\" ALTER COLUMN \"Count\" INT NOT NULL;");
            Assert.True(renamed < required);
            Assert.True(At("ALTER TABLE \"process\".\"Shelf_Box\" DROP CONSTRAINT IF EXISTS \"DF_Shelf_Box_Count\";") < required);
            At("ALTER TABLE \"process\".\"Shelf_Box\" ALTER COLUMN \"Size\" NVARCHAR(40) NULL;");
            At("-- Size: at most 40 characters (was 20).");
        }

        [Fact]
        public void PostgreSQLs_file_does_the_same_in_its_own_words()
        {
            var sql = Scripts["PostgreSql"];

            Assert.All(sql, c => Assert.True(c < 128, "ASCII only"));
            int At(string line)
            {
                var at = sql.IndexOf(line, StringComparison.Ordinal);
                Assert.True(at >= 0, $"the file has: {line}");
                return at;
            }
            var removed = At("ALTER TABLE \"process\".\"Shelf_Box\" DROP COLUMN IF EXISTS \"Note\";");
            var renamed = At("ALTER TABLE \"process\".\"Shelf_Box\" RENAME COLUMN \"Label\" TO \"Title\";");
            Assert.True(removed < renamed);
            Assert.True(At("IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'process' AND table_name = 'Shelf_Box' AND column_name = 'Label') THEN") < renamed);
            Assert.True(At("ALTER TABLE \"process\".\"Shelf_Box\" DROP COLUMN IF EXISTS \"Title\";") < renamed);
            At("ALTER INDEX IF EXISTS \"process\".\"IX_Shelf_Box_Label\" RENAME TO \"IX_Shelf_Box_Title\";");
            At("ALTER TABLE \"process\".\"Shelf_Box\" RENAME CONSTRAINT \"FK_Shelf_Box_OwnerId\" TO \"FK_Shelf_Box_KeeperId\";");
            Assert.True(renamed < At("ALTER TABLE \"process\".\"Shelf_Box\" ALTER COLUMN \"Count\" SET NOT NULL;"));
            At("ALTER TABLE \"process\".\"Shelf_Box\" ALTER COLUMN \"Size\" TYPE varchar(40) COLLATE \"ci\";");
            Assert.DoesNotContain("sp_rename", sql, StringComparison.Ordinal);
        }
    }
}
