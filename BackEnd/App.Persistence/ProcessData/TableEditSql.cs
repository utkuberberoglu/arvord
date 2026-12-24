using App.Application.Features.Processes;
using App.Persistence.Engines;
using App.Persistence.Engines.PostgreSql;
using App.Persistence.Engines.SqlServer;
using System.Text;

namespace App.Persistence.ProcessData
{
    /// <summary>
    /// The migration the page designer's "Edit table" writes with the class (2026-12-02; docs/processes/data-tables.md "Edit
    /// table"): one file per database, NNNN_name.sqlserver.sql and NNNN_name.postgresql.sql, run once by the process's
    /// migrations as a hand-written one is - on the developer's database as soon as the code compiles, on every other database
    /// at its next start. It runs after the product has added the class's new columns, so a renamed column finds the empty
    /// one the product added under the new name and takes its place. Every change is made only where the column is still as it
    /// was, so the same file fits a database the product has just made from the class (nothing to do there). Order: what is
    /// removed, then what is renamed, then what changes (by its new name). The keys and indexes of a column follow it by name
    /// (DataModels.ConstraintName): the product makes the ones missing right after the file (EnsureTablesAsync's third pass).
    /// Plain SQL, names in double quotes, ASCII.
    /// </summary>
    public static class TableEditSql
    {
        /// <summary>The file of each database (DatabaseEngine.Names) for these changes of the model's table (its name in the database).</summary>
        public static IReadOnlyDictionary<string, string> Scripts(DataModelInfo model, string table, IReadOnlyList<TableColumnChange> changes) =>
            new Dictionary<string, string>
            {
                [SqlServerEngine.Instance.Name] = SqlServer(model, table, changes),
                [PostgreSqlEngine.Instance.Name] = PostgreSql(model, table, changes)
            };

        // ---- SQL Server ----------------------------------------------------------------------------------------------

        private static string SqlServer(DataModelInfo model, string table, IReadOnlyList<TableColumnChange> changes)
        {
            var engine = SqlServerEngine.Instance;
            var keys = new Keys(model, table);
            var sql = Head(model, table, "SQL Server", "postgresql");
            var name = Name(table);
            var at = $"'{DataModels.Schema}.{table}'";
            foreach (var change in changes.Where(c => c.Remove))
            {
                sql.AppendLine($"-- {change.Column} is removed: the column goes, with its values.");
                sql.AppendLine($"IF COL_LENGTH({at}, '{change.Column}') IS NOT NULL");
                sql.AppendLine("BEGIN");
                sql.AppendLine("    -- SQL Server drops a column only without its key, indexes and default");
                foreach (var drop in DropAll(keys, change.Column, name))
                    sql.AppendLine("    " + drop);
                sql.AppendLine($"    ALTER TABLE {name} DROP COLUMN {Quote(change.Column)};");
                sql.AppendLine("END");
                sql.AppendLine();
                keys.Remove(change.Column);
            }
            foreach (var change in changes.Where(c => !c.Remove && c.RenameTo is not null))
            {
                var to = change.RenameTo!;
                sql.AppendLine($"-- {change.Column} is renamed to {to}: the column keeps its values, and its key and indexes take the new name.");
                sql.AppendLine($"IF COL_LENGTH({at}, '{change.Column}') IS NOT NULL");
                sql.AppendLine("BEGIN");
                sql.AppendLine($"    -- the empty {to} the product added from the class before this file ran makes room");
                foreach (var drop in DropAll(keys.Renamed(change.Column, to), to, name))
                    sql.AppendLine("    " + drop);
                sql.AppendLine($"    ALTER TABLE {name} DROP COLUMN IF EXISTS {Quote(to)};");
                sql.AppendLine($"    EXEC sp_rename '{DataModels.Schema}.{table}.{change.Column}', '{to}', 'COLUMN';");
                var (before, after) = (keys, keys.Renamed(change.Column, to));
                sql.AppendLine($"    IF OBJECT_ID('{DataModels.Schema}.{before.Default(change.Column)}') IS NOT NULL "
                    + $"EXEC sp_rename '{DataModels.Schema}.{before.Default(change.Column)}', '{after.Default(to)}', 'OBJECT';");
                if (before.ForeignKey(change.Column) is string key)
                    sql.AppendLine($"    IF OBJECT_ID('{DataModels.Schema}.{key}') IS NOT NULL EXEC sp_rename '{DataModels.Schema}.{key}', '{after.ForeignKey(to)}', 'OBJECT';");
                foreach (var (old, next) in before.IndexesOf(change.Column).Zip(after.IndexesOf(to)))
                    sql.AppendLine($"    IF INDEXPROPERTY(OBJECT_ID({at}), '{old}', 'IndexID') IS NOT NULL "
                        + $"EXEC sp_rename '{DataModels.Schema}.{table}.{old}', '{next}', 'INDEX';");
                sql.AppendLine("END");
                sql.AppendLine();
                keys = after;
            }
            foreach (var change in changes.Where(c => !c.Remove && c.After is not null))
            {
                var column = change.Name;
                var after = change.After!;
                foreach (var what in Changed(change))
                    sql.AppendLine($"-- {column}: {what}.");
                sql.AppendLine($"IF COL_LENGTH({at}, '{column}') IS NOT NULL");
                sql.AppendLine("BEGIN");
                sql.AppendLine("    -- SQL Server changes a column only without its key, indexes and default; the product makes the key and indexes");
                sql.AppendLine("    -- again right after this file");
                foreach (var drop in DropAll(keys, column, name))
                    sql.AppendLine("    " + drop);
                sql.AppendLine($"    ALTER TABLE {name} ALTER COLUMN {Quote(column)} {engine.ColumnType(after)} {(after.IsNullable ? "NULL" : "NOT NULL")};");
                sql.AppendLine("END");
                sql.AppendLine();
            }
            foreach (var change in changes.Where(c => !c.Remove && c.After is null && c.DropReference))
            {
                sql.AppendLine($"-- {change.Name} no longer points to the table it did: its foreign key goes.");
                sql.AppendLine($"ALTER TABLE {name} DROP CONSTRAINT IF EXISTS {Quote(keys.ForeignKey(change.Name) ?? DataModels.ConstraintName("FK", table, [change.Name]))};");
                sql.AppendLine();
            }
            return sql.ToString();
        }

        // What keeps SQL Server from dropping or changing a column: its foreign key, its indexes and its default.
        private static IEnumerable<string> DropAll(Keys keys, string column, string table)
        {
            if (keys.ForeignKey(column) is string key)
                yield return $"ALTER TABLE {table} DROP CONSTRAINT IF EXISTS {Quote(key)};";
            foreach (var index in keys.IndexesOf(column))
                yield return $"DROP INDEX IF EXISTS {Quote(index)} ON {table};";
            yield return $"ALTER TABLE {table} DROP CONSTRAINT IF EXISTS {Quote(keys.Default(column))};";
        }

        // ---- PostgreSQL -------------------------------------------------------------------------------------------------

        private static string PostgreSql(DataModelInfo model, string table, IReadOnlyList<TableColumnChange> changes)
        {
            var engine = PostgreSqlEngine.Instance;
            var keys = new Keys(model, table);
            var sql = Head(model, table, "PostgreSQL", "sqlserver");
            var name = Name(table);
            string Exists(string column) =>
                $"IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = '{DataModels.Schema}' AND table_name = '{table}' AND column_name = '{column}') THEN";
            foreach (var change in changes.Where(c => c.Remove))
            {
                sql.AppendLine($"-- {change.Column} is removed: the column goes, with its values (and its key and indexes).");
                sql.AppendLine($"ALTER TABLE {name} DROP COLUMN IF EXISTS {Quote(change.Column)};");
                sql.AppendLine();
                keys.Remove(change.Column);
            }
            foreach (var change in changes.Where(c => !c.Remove && c.RenameTo is not null))
            {
                var to = change.RenameTo!;
                var after = keys.Renamed(change.Column, to);
                sql.AppendLine($"-- {change.Column} is renamed to {to}: the column keeps its values, and its key and indexes take the new name.");
                sql.AppendLine("DO $$");
                sql.AppendLine("BEGIN");
                sql.AppendLine("    " + Exists(change.Column));
                sql.AppendLine($"        -- the empty {to} the product added from the class before this file ran makes room");
                sql.AppendLine($"        ALTER TABLE {name} DROP COLUMN IF EXISTS {Quote(to)};");
                sql.AppendLine($"        ALTER TABLE {name} RENAME COLUMN {Quote(change.Column)} TO {Quote(to)};");
                foreach (var (old, next) in keys.IndexesOf(change.Column).Zip(after.IndexesOf(to)))
                    sql.AppendLine($"        ALTER INDEX IF EXISTS {Quote(DataModels.Schema)}.{Quote(old)} RENAME TO {Quote(next)};");
                if (keys.ForeignKey(change.Column) is string key)
                {
                    sql.AppendLine("        IF EXISTS (SELECT 1 FROM information_schema.table_constraints WHERE constraint_schema = "
                        + $"'{DataModels.Schema}' AND table_name = '{table}' AND constraint_name = '{key}') THEN");
                    sql.AppendLine($"            ALTER TABLE {name} RENAME CONSTRAINT {Quote(key)} TO {Quote(after.ForeignKey(to)!)};");
                    sql.AppendLine("        END IF;");
                }
                sql.AppendLine("    END IF;");
                sql.AppendLine("END $$;");
                sql.AppendLine();
                keys = after;
            }
            foreach (var change in changes.Where(c => !c.Remove && c.After is not null))
            {
                var column = change.Name;
                var (before, after) = (change.Before, change.After!);
                foreach (var what in Changed(change))
                    sql.AppendLine($"-- {column}: {what}.");
                sql.AppendLine("DO $$");
                sql.AppendLine("BEGIN");
                sql.AppendLine("    " + Exists(column));
                if (engine.ColumnType(before) != engine.ColumnType(after))
                    sql.AppendLine($"        ALTER TABLE {name} ALTER COLUMN {Quote(column)} TYPE {engine.ColumnType(after)}{engine.Collate(after)};");
                if (before.IsNullable != after.IsNullable)
                    sql.AppendLine($"        ALTER TABLE {name} ALTER COLUMN {Quote(column)} {(after.IsNullable ? "DROP" : "SET")} NOT NULL;");
                sql.AppendLine("    END IF;");
                sql.AppendLine("END $$;");
                sql.AppendLine();
            }
            foreach (var change in changes.Where(c => !c.Remove && c.DropReference))
            {
                sql.AppendLine($"-- {change.Name} no longer points to the table it did: its foreign key goes.");
                sql.AppendLine($"ALTER TABLE {name} DROP CONSTRAINT IF EXISTS {Quote(keys.ForeignKey(change.Name) ?? DataModels.ConstraintName("FK", table, [change.Name]))};");
                sql.AppendLine();
            }
            return sql.ToString();
        }

        // ---- Both --------------------------------------------------------------------------------------------------------

        // What the file is, at its top: what wrote it, when it runs, the other database's file.
        private static StringBuilder Head(DataModelInfo model, string table, string database, string other)
        {
            var sql = new StringBuilder();
            sql.AppendLine($"-- {model.Type.Name} ({Name(table)}), changed in the page designer's Edit table together with its class: {database}'s file;");
            sql.AppendLine($"-- the .{other}.sql file of the same name does the same on the other database. It runs once on each database this");
            sql.AppendLine("-- process's code runs on, after the product has added the class's new columns; a change is made only where the column");
            sql.AppendLine("-- is still as it was, so a database made from the class as it is now has nothing to change.");
            sql.AppendLine();
            return sql;
        }

        // A changed column in words, one line per thing that changed ("at most 1000 characters (was 500)").
        private static IEnumerable<string> Changed(TableColumnChange change)
        {
            var (before, after) = (change.Before, change.After!);
            if (before.Type != after.Type)
                yield return $"{Kind(after.Type)} now (was {Kind(before.Type)}); its values are kept";
            if (before.Type == typeof(string) && after.Type == typeof(string) && before.Length != after.Length)
                yield return after.Length is int length ? $"at most {length} characters (was {Limit(before.Length)})" : $"no length limit (was {Limit(before.Length)})";
            if (before.IsNullable != after.IsNullable)
                yield return after.IsNullable ? "may be empty now" : "required now: every row must have a value";
        }

        private static string Kind(Type type) => type == typeof(int) ? "a whole number" : type == typeof(decimal) ? "a decimal" : type.Name;

        private static string Limit(int? length) => length is int n ? n.ToString(System.Globalization.CultureInfo.InvariantCulture) : "no limit";

        private static string Quote(string name) => "\"" + name.Replace("\"", "\"\"") + "\"";

        private static string Name(string table) => Quote(DataModels.Schema) + "." + Quote(table);

        /// <summary>
        /// The names the product gives a table's keys and indexes (DataModels.ConstraintName, its EnsureTablesAsync) as the file
        /// goes through the changes: a removed column's go with it, a renamed column's take its new name.
        /// </summary>
        private sealed class Keys
        {
            private readonly string table;
            private readonly HashSet<string> references;
            private readonly List<(string Prefix, List<string> Columns)> indexes;

            public Keys(DataModelInfo model, string table)
                : this(table, model.References.Select(r => r.Property.Name), model.Indexes.Select(i => (i.Unique ? "UQ" : "IX", i.Columns.ToList())))
            {
            }

            private Keys(string table, IEnumerable<string> references, IEnumerable<(string, List<string>)> indexes)
            {
                this.table = table;
                this.references = new HashSet<string>(references, StringComparer.OrdinalIgnoreCase);
                this.indexes = indexes.ToList();
            }

            public string? ForeignKey(string column) => references.Contains(column) ? DataModels.ConstraintName("FK", table, [column]) : null;

            public string Default(string column) => DataModels.ConstraintName("DF", table, [column]);

            public IReadOnlyList<string> IndexesOf(string column) =>
                indexes.Where(i => i.Columns.Contains(column, StringComparer.OrdinalIgnoreCase))
                    .Select(i => DataModels.ConstraintName(i.Prefix, table, i.Columns)).ToList();

            public void Remove(string column)
            {
                references.Remove(column);
                indexes.RemoveAll(i => i.Columns.Contains(column, StringComparer.OrdinalIgnoreCase));
            }

            public Keys Renamed(string column, string to) =>
                new(table,
                    references.Select(r => r.Equals(column, StringComparison.OrdinalIgnoreCase) ? to : r),
                    indexes.Select(i => (i.Prefix, i.Columns.Select(c => c.Equals(column, StringComparison.OrdinalIgnoreCase) ? to : c).ToList())));
        }
    }
}
