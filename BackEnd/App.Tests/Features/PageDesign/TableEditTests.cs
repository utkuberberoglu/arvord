using App.Application.Features.Designer;
using App.Application.Features.PageDesigner;
using App.Application.Features.Processes;
using App.Persistence.Engines;
using App.Repositories;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.Decisions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Text.RegularExpressions;
using After = App.Tests.Code.TableEdits.After;
using Before = App.Tests.Code.TableEdits.Before;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// The Data panel's "Edit table…" (owner's request 2026-12-02; docs/processes/data-tables.md "Edit table"): one dialog adds,
    /// renames, changes and removes a table's columns; saving changes the class and writes a migration (one file per database) that
    /// changes the table on every database, run by the process's migrations. A rename keeps the values and the designer's own lines
    /// (a step's Post-work, the record file's check) follow it, while every other line that names the column is named first; a
    /// column becomes required only when no row is empty; a removal that deletes values asks first. The migration, run on a
    /// database that has the old shape and rows - as a customer's server has it when the changed code arrives -, keeps the values
    /// and takes the keys and indexes along, and on a database just made from the class it changes nothing. On a host whose
    /// designers write code (CodeWritingHosts): the tests' Verdict table, its class put into the process's folder.
    /// </summary>
    public sealed class TableEditTests(CodeWritingHosts hosts) : IClassFixture<CodeWritingHosts>
    {
        // The Verdict table's class in the process's folder, as its code compiled (Code/Decisions.cs), in the folder's namespace.
        private static async Task<(string Space, string Folder)> VerdictClassAsync(ApiHost host, Person admin, ProcessDesign process)
        {
            await admin.Api.Post<object>($"api/PageDesign/{process.Id}/Code/Open", new OpenCodeRequest(FakeCodeEditors.Name, ProcessCodeKinds.Process, null));
            var processFile = Directory.EnumerateFiles(host.ProcessCodeFolder!, "*.cs", SearchOption.AllDirectories)
                .Single(f => File.ReadAllText(f).Contains($"[Process(\"{DecisionsProcess.Id}\")]", StringComparison.OrdinalIgnoreCase));
            var space = Regex.Match(File.ReadAllText(processFile), @"namespace\s+([\w.]+)").Groups[1].Value;
            var folder = Path.GetDirectoryName(processFile)!;
            var model = Path.Combine(folder, "Models", "Verdict.cs");
            if (!File.Exists(model))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(model)!);
                File.WriteAllText(model, $$"""
                    using App.Sdk;

                    namespace {{space}}
                    {
                        [DataModel("71935973-31c9-41df-8c49-d6afc7a036cb")]
                        public sealed class Verdict
                        {
                            public Guid Id { get; set; }
                            [References(typeof(App.Sdk.Tables.User))] public Guid DecidedById { get; set; }
                            public DateTime DecidedAt { get; set; }
                            public Guid? TicketId { get; set; }
                            [References(typeof(App.Sdk.Tables.Position))] public Guid? PositionId { get; set; }
                            [MaxLength(200)] public string? Note { get; set; }
                        }
                    }

                    """);
            }
            return (space, folder);
        }

        // Every column of the Verdict table as the dialog sends it unchanged (its compiled columns, the Id left out).
        private static async Task<List<EditColumnRequest>> VerdictColumnsAsync(Person admin, ProcessDesign process) =>
            (await admin.Api.Get<PageDesignDto>($"api/PageDesign/{process.Id}")).Ok().DataTables.Single(t => t.IsOwn && t.Name == nameof(Verdict)).Columns
                .Where(c => c.Name != "Id")
                .Select(c => new EditColumnRequest(c.Name, c.Name, DialogType(c), c.IsRequired, c.Length, c.References))
                .ToList();

        private static string? DialogType(DataColumnDto column) => column.Type.TrimEnd('?') switch
        {
            "String" => "Text",
            "Int32" => "Number",
            "Decimal" => "Decimal",
            "DateTime" => "Date",
            "Boolean" => "YesNo",
            "Guid" => "Reference",
            _ => null
        };

        private static List<EditColumnRequest> With(List<EditColumnRequest> columns, string column, Func<EditColumnRequest, EditColumnRequest> change) =>
            columns.Select(c => c.Was == column ? change(c) : c).ToList();

        private static Task<Answer<TableEditDto>> CheckAsync(Person admin, ProcessDesign process, List<EditColumnRequest> columns) =>
            admin.Api.Post<TableEditDto>($"api/PageDesign/{process.Id}/Tables/{nameof(Verdict)}/Edit/Check", new EditTableRequest(columns));

        private static Task<Answer<PageDesignDto>> EditAsync(Person admin, ProcessDesign process, List<EditColumnRequest> columns, bool confirmed = false) =>
            admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Tables/{nameof(Verdict)}/Edit", new EditTableRequest(columns, confirmed));

        private static List<string> Lines(string path) => File.ReadAllLines(path).Select(l => l.Trim()).ToList();

        private static string Shown(ApiHost host, string path) => Path.GetRelativePath(host.ProcessCodeFolder!, path).Replace('\\', '/');

        [Theory, ClassData(typeof(Engines))]
        public async Task A_rename_keeps_the_designers_lines_with_it_and_names_the_other_lines_that_use_the_column_first(string engine)
        {
            var host = await hosts.For(engine);
            var process = await CodedDesigns.DecisionsAsync(host);
            var admin = await host.Admin();
            var check = process.Step("Check").TemplateStepId;
            // The designer's lines: now into DecidedAt on Check (a step's Post-work), and the record file with DecidedAt's check.
            (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Tables/{nameof(Verdict)}/Values",
                new WriteValueRequest(nameof(Verdict.DecidedAt), ReadyValues.Now, [check]))).Ok();
            var (space, folder) = await VerdictClassAsync(host, admin, process);
            // A developer's own code naming the column - in C#, and in a DataSet's condition.
            var uses = Path.Combine(folder, "VerdictUses.cs");
            File.WriteAllText(uses, $$"""
                using App.Sdk;

                namespace {{space}}
                {
                    public static class VerdictUses
                    {
                        public static DateTime Decided(Verdict verdict) => verdict.DecidedAt;

                        public static int Late(IFlowContext context) =>
                            context.Data.Set<Verdict>().Where("DecidedAt < @now", new { now = context.UtcNow }).Count;
                    }
                }

                """);
            var usesLines = File.ReadAllLines(uses);
            var named = new[] { "verdict.DecidedAt;", "\"DecidedAt < @now\"" }
                .Select(text => $"{Shown(host, uses)}:{Array.FindIndex(usesLines, l => l.Contains(text, StringComparison.Ordinal)) + 1}").ToList();
            var postWork = Directory.EnumerateFiles(host.ProcessCodeFolder!, "*.cs", SearchOption.AllDirectories)
                .Single(f => File.ReadAllText(f).Contains($"[StepExit(\"{check}\")]", StringComparison.OrdinalIgnoreCase));
            var record = Directory.EnumerateFiles(host.ProcessCodeFolder!, DataCode.RecordFile(nameof(Verdict)) + ".cs", SearchOption.AllDirectories).Single();
            var classFile = Path.Combine(folder, "Models", "Verdict.cs");
            Assert.Contains("verdict.DecidedAt = request.Context.UtcNow;", Lines(postWork));
            Assert.Contains("if (verdict.DecidedAt == default) return NotSaved(\"Decided at must be filled.\");", Lines(record));
            var columns = With(await VerdictColumnsAsync(admin, process), nameof(Verdict.DecidedAt), c => c with { Name = "SignedAt" });

            // Checked first: what it does, the lines left to the developer, the files it writes - nothing written yet.
            var before = File.ReadAllText(classFile);
            var plan = (await CheckAsync(admin, process, columns)).Ok();

            Assert.Contains("DecidedAt is renamed to SignedAt; its values are kept.", plan.Changes);
            Assert.Empty(plan.Confirm);
            Assert.Equal(named, plan.CodeToChange);
            Assert.Contains(Shown(host, classFile), plan.Files);
            Assert.Contains(Shown(host, postWork), plan.Files);
            Assert.Contains(Shown(host, record), plan.Files);
            Assert.Contains(plan.Files, f => f.EndsWith("_VerdictDecidedAtRenamed.sqlserver.sql", StringComparison.Ordinal));
            Assert.Contains(plan.Files, f => f.EndsWith("_VerdictDecidedAtRenamed.postgresql.sql", StringComparison.Ordinal));
            Assert.Equal(before, File.ReadAllText(classFile));

            var page = (await EditAsync(admin, process, columns)).Ok();

            // The class, the designer's lines, the migration; the developer's own lines named, and as they were.
            Assert.Equal(named, page.CodeToFix);
            var property = Lines(classFile);
            Assert.Contains("public DateTime SignedAt { get; set; }", property);
            Assert.DoesNotContain(property, l => l.Contains("DecidedAt", StringComparison.Ordinal));
            Assert.Contains("verdict.SignedAt = request.Context.UtcNow;", Lines(postWork));
            Assert.Contains("if (verdict.SignedAt == default) return NotSaved(\"Signed at must be filled.\");", Lines(record));
            Assert.DoesNotContain(Lines(record), l => l.Contains("DecidedAt", StringComparison.Ordinal));
            Assert.Equal(usesLines, File.ReadAllLines(uses));
            var migrations = Path.Combine(folder, "Migrations");
            var sqlServer = File.ReadAllText(Directory.EnumerateFiles(migrations, "*_VerdictDecidedAtRenamed.sqlserver.sql").Single());
            var postgreSql = File.ReadAllText(Directory.EnumerateFiles(migrations, "*_VerdictDecidedAtRenamed.postgresql.sql").Single());
            Assert.Contains("EXEC sp_rename 'process.Decisions_Verdict.DecidedAt', 'SignedAt', 'COLUMN';", sqlServer, StringComparison.Ordinal);
            Assert.Contains("ALTER TABLE \"process\".\"Decisions_Verdict\" RENAME COLUMN \"DecidedAt\" TO \"SignedAt\";", postgreSql, StringComparison.Ordinal);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Required_is_refused_while_a_row_is_empty_and_a_removal_that_deletes_values_asks_first(string engine)
        {
            var host = await hosts.For(engine);
            var process = await CodedDesigns.DecisionsAsync(host);
            var admin = await host.Admin();
            var (_, folder) = await VerdictClassAsync(host, admin, process);
            var classFile = Path.Combine(folder, "Models", "Verdict.cs");
            // Two rows: one with a Note, one without.
            using (var scope = host.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var day = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Unspecified);
                await db.Database.ExecuteSqlRawAsync("INSERT INTO \"process\".\"Decisions_Verdict\" (\"Id\", \"DecidedById\", \"DecidedAt\", \"Note\") VALUES ({0}, {1}, {2}, NULL)",
                    Guid.NewGuid(), admin.Id, day);
                await db.Database.ExecuteSqlRawAsync("INSERT INTO \"process\".\"Decisions_Verdict\" (\"Id\", \"DecidedById\", \"DecidedAt\", \"Note\") VALUES ({0}, {1}, {2}, {3})",
                    Guid.NewGuid(), admin.Id, day, "kept");
            }
            var columns = await VerdictColumnsAsync(admin, process);
            var before = File.ReadAllText(classFile);
            int Migrations() => Directory.Exists(Path.Combine(folder, "Migrations")) ? Directory.EnumerateFiles(Path.Combine(folder, "Migrations")).Count() : 0;
            var migrationsBefore = Migrations();

            // Required while a row has no Note: refused, saying how many and what to do - checked and saved alike, nothing written.
            var required = With(columns, nameof(Verdict.Note), c => c with { Required = true });
            const string empty = "Note: 1 row has no value in it: fill it first, or keep it optional.";
            Assert.Equal([empty], (await CheckAsync(admin, process, required)).Refused(HttpStatusCode.BadRequest));
            Assert.Equal([empty], (await EditAsync(admin, process, required)).Refused(HttpStatusCode.BadRequest));
            Assert.Equal(before, File.ReadAllText(classFile));
            Assert.Equal(migrationsBefore, Migrations());

            // Removed: the values it deletes are said first; saved without the confirmation, nothing changes.
            var removed = With(columns, nameof(Verdict.Note), c => c with { Remove = true });
            var plan = (await CheckAsync(admin, process, removed)).Ok();
            Assert.Contains("Note is removed, with its values.", plan.Changes);
            const string loses = "Note: 1 row has a value in it, and removing the column deletes it.";
            Assert.Equal([loses], plan.Confirm);
            Assert.Equal([$"{loses} Confirm it to go on; nothing was changed."], (await EditAsync(admin, process, removed)).Refused(HttpStatusCode.BadRequest));
            Assert.Equal(before, File.ReadAllText(classFile));

            // Confirmed: the property goes from the class, and the migration drops the column on both databases.
            (await EditAsync(admin, process, removed, confirmed: true)).Ok();
            Assert.DoesNotContain(Lines(classFile), l => l.Contains("Note", StringComparison.Ordinal));
            var dir = Path.Combine(folder, "Migrations");
            Assert.Contains("ALTER TABLE \"process\".\"Decisions_Verdict\" DROP COLUMN \"Note\";",
                File.ReadAllText(Directory.EnumerateFiles(dir, "*_VerdictNoteRemoved.sqlserver.sql").Single()), StringComparison.Ordinal);
            Assert.Contains("ALTER TABLE \"process\".\"Decisions_Verdict\" DROP COLUMN IF EXISTS \"Note\";",
                File.ReadAllText(Directory.EnumerateFiles(dir, "*_VerdictNoteRemoved.postgresql.sql").Single()), StringComparison.Ordinal);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task IsDeleted_and_the_times_added_to_a_table_with_rows_are_required_and_filled_for_them(string engine)
        {
            var host = await hosts.For(engine);
            using var scope = host.Services.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IProcessDataStore>();
            var warnings = scope.ServiceProvider.GetRequiredService<IProcessDataWarnings>();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var problems = new List<string>();
            var old = DataModels.Find(typeof(App.Tests.Code.TableEdits.Unstamped.CrateProcess), problems);
            var now = DataModels.Find(typeof(App.Tests.Code.TableEdits.Stamped.CrateProcess), problems);
            Assert.Empty(problems);
            var model = old.Single();
            var owner = Guid.NewGuid();
            CompiledProcess Owner(IReadOnlyList<DataModelInfo> models) => new() { TemplateId = owner, ClassName = "CrateProcess", DataModels = models };
            try
            {
                await store.EnsureTablesAsync([], [Owner(old)]);
                await db.Database.ExecuteSqlRawAsync("INSERT INTO \"process\".\"Crate_Crate\" (\"Id\", \"Label\") VALUES ({0}, {1})", Guid.NewGuid(), "Old");

                await store.EnsureTablesAsync([], [Owner(now)]);

                Assert.Empty(warnings.ForModel(model.ModelId));
                var connection = db.Database.GetDbConnection();
                if (connection.State != System.Data.ConnectionState.Open)
                    await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = "SELECT \"IsDeleted\", \"CreatedAt\", \"UpdatedAt\" FROM \"process\".\"Crate_Crate\"";
                await using var reader = await command.ExecuteReaderAsync();
                Assert.True(await reader.ReadAsync());
                Assert.False(reader.GetBoolean(0));
                var created = reader.GetDateTime(1);
                Assert.True(created > DateTime.UtcNow.AddMinutes(-5) && created < DateTime.UtcNow.AddMinutes(5), $"CreatedAt {created:O}");
                Assert.True(reader.IsDBNull(2));
                Assert.False(await reader.ReadAsync());
            }
            finally
            {
                await db.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS \"process\".\"Crate_Crate\"");
                await db.Database.ExecuteSqlRawAsync("DELETE FROM \"process\".\"DataModels\" WHERE \"ModelId\" = {0}", model.ModelId);
            }
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_migration_changes_a_table_of_the_old_shape_keeping_its_values_and_changes_nothing_in_a_table_made_new(string engine)
        {
            var host = await hosts.For(engine);
            using var scope = host.Services.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IProcessDataStore>();
            var warnings = scope.ServiceProvider.GetRequiredService<IProcessDataWarnings>();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var database = scope.ServiceProvider.GetRequiredService<DatabaseEngine>();
            var problems = new List<string>();
            var old = DataModels.Find(typeof(Before.ShelfProcess), problems);
            var now = DataModels.Find(typeof(After.ShelfProcess), problems);
            Assert.Empty(problems);
            var model = old.Single();
            ColumnShape Shape(string column) => ColumnShape.Of(model.Schema.Single(c => c.Name == column));
            // What "Edit table…" writes for these changes (both files, as the process's assembly carries them).
            var scripts = store.TableEditScripts(model, "Shelf_Box",
            [
                new TableColumnChange("Label", Shape("Label"), RenameTo: "Title"),
                new TableColumnChange("OwnerId", Shape("OwnerId"), RenameTo: "KeeperId"),
                new TableColumnChange("Note", Shape("Note"), Remove: true),
                new TableColumnChange("Count", Shape("Count"), After: Shape("Count") with { IsNullable = false }),
                new TableColumnChange("Size", Shape("Size"), After: Shape("Size") with { Length = 40 })
            ]);
            var migrations = scripts.Select(s => new DataMigration($"0001_BoxEdited.{s.Key.ToLowerInvariant()}.sql", s.Value)).ToList();
            CompiledProcess Owner(Guid id, IReadOnlyList<DataModelInfo> models, IReadOnlyList<DataMigration> files) =>
                new() { TemplateId = id, ClassName = "ShelfProcess", DataModels = models, Migrations = files };
            var (first, second) = (Guid.NewGuid(), Guid.NewGuid());

            async Task<List<object?[]>> Query(string sql, params object[] values)
            {
                var connection = db.Database.GetDbConnection();
                if (connection.State != System.Data.ConnectionState.Open)
                    await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = sql;
                for (var i = 0; i < values.Length; i++)
                {
                    var parameter = command.CreateParameter();
                    parameter.ParameterName = "@p" + i;
                    parameter.Value = values[i];
                    command.Parameters.Add(parameter);
                }
                var rows = new List<object?[]>();
                await using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                    rows.Add(Enumerable.Range(0, reader.FieldCount).Select(i => reader.IsDBNull(i) ? null : reader.GetValue(i)).ToArray());
                return rows;
            }
            async Task<Dictionary<string, (bool Nullable, int? Length)>> Columns() =>
                (await Query("SELECT COLUMN_NAME, IS_NULLABLE, CHARACTER_MAXIMUM_LENGTH FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = @p0 AND TABLE_NAME = @p1",
                    "process", "Shelf_Box"))
                .ToDictionary(r => (string)r[0]!, r => ((string)r[1]! == "YES", r[2] is null ? (int?)null : Convert.ToInt32(r[2])));
            async Task<bool> Index(string name) => (await Query(database.IndexExistsSql, "process", "Shelf_Box", name)).Count > 0;
            async Task<bool> ForeignKey(string name) => (await Query("SELECT 1 FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS WHERE CONSTRAINT_TYPE = 'FOREIGN KEY' "
                + "AND TABLE_SCHEMA = @p0 AND TABLE_NAME = @p1 AND CONSTRAINT_NAME = @p2", "process", "Shelf_Box", name)).Count > 0;
            async Task Forget()
            {
                await db.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS \"process\".\"Shelf_Box\"");
                await db.Database.ExecuteSqlRawAsync("DELETE FROM \"process\".\"DataModels\" WHERE \"ModelId\" = {0}", model.ModelId);
            }

            try
            {
                // A database with the old shape and two rows, as a customer's server has it.
                await store.EnsureTablesAsync([], [Owner(first, old, [])]);
                await db.Database.ExecuteSqlRawAsync("INSERT INTO \"process\".\"Shelf_Box\" (\"Id\", \"Label\", \"Note\", \"Count\", \"Size\") VALUES ({0}, {1}, {2}, {3}, {4})",
                    Guid.NewGuid(), "Alpha", "first", 1, "small");
                await db.Database.ExecuteSqlRawAsync("INSERT INTO \"process\".\"Shelf_Box\" (\"Id\", \"Label\", \"Note\", \"Count\", \"Size\") VALUES ({0}, {1}, NULL, {2}, NULL)",
                    Guid.NewGuid(), "Beta", 2);
                Assert.True(await Index("IX_Shelf_Box_Label"));
                Assert.True(await ForeignKey("FK_Shelf_Box_OwnerId"));

                // The changed code arrives with its migration: the product adds what the class has, the migration runs, the keys follow.
                var done = await store.EnsureTablesAsync([], [Owner(first, now, migrations)]);

                Assert.Contains("ShelfProcess: ran migration 0001_BoxEdited.sql.", done);
                var rows = await Query("SELECT \"Title\", \"Count\", \"Size\" FROM \"process\".\"Shelf_Box\" ORDER BY \"Title\"");
                Assert.Equal(new object?[] { "Alpha", 1, "small" }, rows[0]);
                Assert.Equal(new object?[] { "Beta", 2, null }, rows[1]);
                var columns = await Columns();
                Assert.Equal(new[] { "Count", "Id", "KeeperId", "Size", "Title" }, columns.Keys.Order(StringComparer.Ordinal));
                Assert.False(columns["Count"].Nullable);
                Assert.Equal(40, columns["Size"].Length);
                Assert.True(await Index("IX_Shelf_Box_Title"));
                Assert.False(await Index("IX_Shelf_Box_Label"));
                Assert.True(await Index("IX_Shelf_Box_KeeperId"));
                Assert.False(await Index("IX_Shelf_Box_OwnerId"));
                Assert.True(await ForeignKey("FK_Shelf_Box_KeeperId"));
                Assert.False(await ForeignKey("FK_Shelf_Box_OwnerId"));
                Assert.Empty(warnings.ForModel(model.ModelId));
                Assert.Empty(warnings.ForOwner(first));

                // A database made from the class as it is now (a new installation): the same file changes nothing and runs.
                await Forget();
                done = await store.EnsureTablesAsync([], [Owner(second, now, migrations)]);

                Assert.Contains("ShelfProcess: ran migration 0001_BoxEdited.sql.", done);
                Assert.Equal(new[] { "Count", "Id", "KeeperId", "Size", "Title" }, (await Columns()).Keys.Order(StringComparer.Ordinal));
                Assert.True(await Index("IX_Shelf_Box_Title"));
                Assert.True(await ForeignKey("FK_Shelf_Box_KeeperId"));
                Assert.Empty(warnings.ForModel(model.ModelId));
                Assert.Empty(warnings.ForOwner(second));
            }
            finally
            {
                await Forget();
                await db.Database.ExecuteSqlRawAsync("DELETE FROM \"process\".\"DataMigrations\" WHERE \"TemplateWorkflowId\" IN ({0}, {1})", first, second);
            }
        }
    }
}
