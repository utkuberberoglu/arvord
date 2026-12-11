using App.Application.Features.Pages;
using App.Application.Features.Processes;
using App.Repositories;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.Leaves;
using App.Tests.Code.OtherTables;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.Engine
{
    /// <summary>
    /// A process uses another process's tables (2026-12-06, owner's decision; docs/processes/data-tables.md "Using another process's
    /// table"): the table stays in the process that made it - its name and rows - and any other process reads and writes it through
    /// the same data store, with the code the page designer writes for it (the tests' process Code/OtherTables.cs on the tests' Leaves
    /// process's LeaveKind, whose class lists its absences - the owner's back-list shape): its Dropdown offers the other process's rows,
    /// a chosen row is changed and with none chosen a new one is added; a table of its own pointing to the other process's gets its
    /// foreign key, and the row it points to is not removed by the process that owns it.
    /// </summary>
    public sealed class OtherProcessTableTests
    {
        private static readonly Guid Kind = Guid.Parse(OtherTablesProcess.KindId);
        private static readonly Guid Name = Guid.Parse(OtherTablesProcess.NameId);

        private static Task<Answer<T>> CallAsync<T>(Person person, string process, string command, Dictionary<string, object?> args) =>
            person.Api.Post<T>($"api/Processes/{process}/Commands/{command}",
                new PageCallRequest(null, args.ToDictionary(a => a.Key, a => JsonSerializer.SerializeToElement(a.Value))));

        private static async Task<KindSeen> SeenAsync(Person person, Guid id) =>
            (await CallAsync<KindSeen?>(person, OtherTablesProcess.Id, "kind", new() { ["id"] = id })).Ok()!;

        // The record a finished process's Kind names: its Id.
        private static async Task<Guid> ChosenAsync(Person person, Guid process) =>
            (await CallAsync<JsonElement>(person, OtherTablesProcess.Id, "chosen", new() { ["process"] = process })).Ok().GetProperty("id").GetGuid();

        private static string Unique(string name) => $"{name} {Guid.NewGuid():N}"[..30];

        [Theory, ClassData(typeof(Engines))]
        public async Task Its_dropdown_offers_another_processes_rows_and_it_changes_a_chosen_one_and_adds_a_new_one(string engine)
        {
            var host = await Hosts.For(engine);
            var other = await CodedDesigns.OtherTablesAsync(host);
            var person = await host.NewPersonAsync(null);
            // A kind of the Leaves process with one absence in its list.
            var name = Unique("Annual");
            var id = (await CallAsync<Guid>(person, LeavesProcess.Id, "add", new() { ["kind"] = name, ["who"] = "Ada", ["how"] = "list" })).Ok();

            // The Dropdown offers the Leaves process's row.
            var choices = (await person.Api.Post<List<LookupItemDto>>($"api/Processes/{OtherTablesProcess.Id}/Lookups/{OtherTablesProcess.KindId}",
                new PageLookupRequest(name, null))).Ok();
            Assert.Equal(id, Assert.IsType<JsonElement>(Assert.Single(choices).Value).GetProperty("id").GetGuid());

            // Chosen: renamed; its list - the Leaves process's other table - is as it was, read through the navigation by either process.
            var renamed = Unique("Annual leave");
            await person.StartAsync(other, "Send", new() { [Kind] = new { id, text = name }, [Name] = renamed });
            var seen = await SeenAsync(person, id);
            Assert.Equal(renamed, seen.Name);
            Assert.Equal(["Ada"], seen.Absences);
            var read = (await CallAsync<KindRead>(person, LeavesProcess.Id, "read", new() { ["kind"] = renamed })).Ok();
            Assert.Equal(1, read.Kinds);
            Assert.Equal(["Ada"], read.Listed);

            // None chosen: a new row in the Leaves process's table, which the finished form names.
            var sick = Unique("Sick");
            var made = await ChosenAsync(person, (await person.StartAsync(other, "Send", new() { [Name] = sick })).InstanceId);
            Assert.NotEqual(id, made);
            seen = await SeenAsync(person, made);
            Assert.Equal(sick, seen.Name);
            Assert.Empty(seen.Absences);
            Assert.Equal(1, (await CallAsync<KindRead>(person, LeavesProcess.Id, "read", new() { ["kind"] = sick })).Ok().Kinds);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Its_own_table_pointing_to_another_processes_table_gets_the_foreign_key_and_keeps_the_row_from_being_removed(string engine)
        {
            var host = await Hosts.For(engine);
            var other = await CodedDesigns.OtherTablesAsync(host);
            var person = await host.NewPersonAsync(null);

            // The key: process.OtherTables_KindNote.KindId -> process.Leaves_LeaveKind (the Leaves process's table, by its name there).
            using (var scope = host.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var connection = db.Database.GetDbConnection();
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = "SELECT u.TABLE_NAME FROM INFORMATION_SCHEMA.REFERENTIAL_CONSTRAINTS r "
                    + "JOIN INFORMATION_SCHEMA.TABLE_CONSTRAINTS u ON u.CONSTRAINT_NAME = r.UNIQUE_CONSTRAINT_NAME AND u.CONSTRAINT_SCHEMA = r.UNIQUE_CONSTRAINT_SCHEMA "
                    + $"WHERE r.CONSTRAINT_SCHEMA = 'process' AND r.CONSTRAINT_NAME = '{DataModels.ConstraintName("FK", "OtherTables_KindNote", ["KindId"])}'";
                Assert.Equal("Leaves_LeaveKind", await command.ExecuteScalarAsync());
            }

            // A kind with no absence (added by this process), and a note on it: the Leaves process cannot remove the kind and says who points to it.
            var name = Unique("Study");
            var id = await ChosenAsync(person, (await person.StartAsync(other, "Send", new() { [Name] = name })).InstanceId);
            (await CallAsync<Guid>(person, OtherTablesProcess.Id, "note", new() { ["kind"] = id })).Ok();

            var refused = (await CallAsync<JsonElement>(person, LeavesProcess.Id, "remove", new() { ["kind"] = name })).Refused(HttpStatusCode.BadRequest);

            Assert.Contains(refused, error => error.Contains("is used by KindNote (KindId)", StringComparison.Ordinal));
            Assert.Equal(name, (await SeenAsync(person, id)).Name);
        }
    }
}
