using App.Application.Features.Pages;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.Kinds;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.Engine
{
    /// <summary>
    /// The record chosen in a Dropdown, written in a step's Post-work (2026-12-05, owner's decision: a change to a row is a process;
    /// docs/processes/writing-to-a-table.md "The record chosen in a Dropdown" - the code as the page designer writes it, the tests'
    /// process Code/Kinds.cs on the tests' shared table AbsenceKind): a chosen record is updated - only the columns the step writes;
    /// with none chosen a new record is added and the form's Dropdown names it after; a removed-from-use mark is a Checkbox written
    /// like any field; a chosen Id that is not in the table is refused and nothing is written; nothing of one press reaches the
    /// next; and another process picks the shared table's records in a Dropdown.
    /// </summary>
    public sealed class OpenedRecordTests
    {
        private static readonly Guid Kind = Guid.Parse(KindEditProcess.KindId);
        private static readonly Guid Name = Guid.Parse(KindEditProcess.NameId);
        private static readonly Guid Days = Guid.Parse(KindEditProcess.DaysId);
        private static readonly Guid Removed = Guid.Parse(KindEditProcess.RemovedId);

        private static Task<Answer<T>> CallAsync<T>(Person person, string command, Dictionary<string, object?> args) =>
            person.Api.Post<T>($"api/Processes/{KindEditProcess.Id}/Commands/{command}",
                new PageCallRequest(null, args.ToDictionary(a => a.Key, a => JsonSerializer.SerializeToElement(a.Value))));

        private static async Task<KindRow?> KindAsync(Person person, Guid id) => (await CallAsync<KindRow?>(person, "kind", new() { ["id"] = id })).Ok();

        private static async Task<int> CountAsync(Person person, string name) => (await CallAsync<int>(person, "count", new() { ["name"] = name })).Ok();

        // The record a finished process's Kind names: its Id and text.
        private static async Task<(Guid Id, string Text)> ChosenAsync(Person person, Guid process)
        {
            var chosen = (await CallAsync<JsonElement>(person, "chosen", new() { ["process"] = process })).Ok();
            return (chosen.GetProperty("id").GetGuid(), chosen.GetProperty("text").GetString()!);
        }

        private static string Unique(string name) => $"{name} {Guid.NewGuid():N}"[..30];

        [Theory, ClassData(typeof(Engines))]
        public async Task A_chosen_record_is_updated_in_its_bound_columns_and_with_none_chosen_a_new_one_is_added_and_named(string engine)
        {
            var host = await Hosts.For(engine);
            var kinds = await CodedDesigns.KindsAsync(host);
            var person = await host.NewPersonAsync(null);
            var (annual, renamed) = (Unique("Annual"), Unique("Annual leave"));
            var id = (await CallAsync<Guid>(person, "add", new() { ["name"] = annual, ["note"] = "kept" })).Ok();

            // Chosen: Name and Days written; Note, which no field writes, stays.
            var edited = await person.StartAsync(kinds.Edit, "Send", new() { [Kind] = new { id, text = annual }, [Name] = renamed, [Days] = 20 });

            Assert.Equal(new KindRow(renamed, 20, "kept", false), await KindAsync(person, id));
            Assert.Equal((id, renamed), await ChosenAsync(person, edited.InstanceId));

            // None chosen: a new record, and the finished process's Kind names it.
            var sick = Unique("Sick");
            var added = await person.StartAsync(kinds.Edit, "Send", new() { [Name] = sick, [Days] = 3 });

            var made = await ChosenAsync(person, added.InstanceId);
            Assert.NotEqual(id, made.Id);
            Assert.Equal(sick, made.Text);
            Assert.Equal(new KindRow(sick, 3, null, false), await KindAsync(person, made.Id));
            Assert.Equal(1, await CountAsync(person, sick));

            // Removed from use: a Checkbox written to IsDeleted like any field (an empty Name keeps the record's; Days may be empty).
            await person.StartAsync(kinds.Edit, "Send", new() { [Kind] = new { id = made.Id, text = sick }, [Removed] = true });

            Assert.Equal(new KindRow(sick, null, null, true), await KindAsync(person, made.Id));
            Assert.Equal(new KindRow(renamed, 20, "kept", false), await KindAsync(person, id));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_chosen_record_that_is_not_in_the_table_is_refused_and_nothing_is_written(string engine)
        {
            var host = await Hosts.For(engine);
            var kinds = await CodedDesigns.KindsAsync(host);
            var person = await host.NewPersonAsync(null);
            var name = Unique("Forged");

            var refused = await person.TryStartAsync(kinds.Edit, "Send", new() { [Kind] = new { id = Guid.NewGuid(), text = "Gone" }, [Name] = name, [Days] = 1 });

            Assert.Contains("The absence kind chosen is not there any more: choose another one.", refused.Refused(HttpStatusCode.BadRequest));
            Assert.Equal(0, await CountAsync(person, name));
            // A new record without its required Name is refused the same way: nothing written.
            Assert.Contains("Name must be filled.", (await person.TryStartAsync(kinds.Edit, "Send", new() { [Days] = 2 })).Refused(HttpStatusCode.BadRequest));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Each_press_has_its_own_record_and_another_process_picks_them_in_a_dropdown(string engine)
        {
            var host = await Hosts.For(engine);
            var kinds = await CodedDesigns.KindsAsync(host);
            var person = await host.NewPersonAsync(null);
            var (first, second) = (Unique("Study"), Unique("Unpaid"));

            var a = await ChosenAsync(person, (await person.StartAsync(kinds.Edit, "Send", new() { [Name] = first })).InstanceId);
            var b = await ChosenAsync(person, (await person.StartAsync(kinds.Edit, "Send", new() { [Name] = second })).InstanceId);

            Assert.NotEqual(a.Id, b.Id);
            Assert.Equal(first, (await KindAsync(person, a.Id))!.Name);
            Assert.Equal(second, (await KindAsync(person, b.Id))!.Name);
            var choices = (await person.Api.Post<List<LookupItemDto>>($"api/Processes/{kinds.Use.Id}/Lookups/{KindUseProcess.KindId}",
                new PageLookupRequest(first, null))).Ok();
            var picked = Assert.Single(choices);
            Assert.Equal(first, picked.Text);
            Assert.Equal(a.Id, Assert.IsType<JsonElement>(picked.Value).GetProperty("id").GetGuid());
        }
    }
}
