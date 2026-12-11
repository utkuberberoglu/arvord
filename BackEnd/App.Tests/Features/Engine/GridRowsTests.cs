using App.Application.Features.Pages;
using App.Application.Features.Tasks;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.Crews;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.Engine
{
    /// <summary>
    /// A grid's rows written to the process's own table, one table row per grid row (SDK 1.18, plan "Many rows from one form"
    /// phase 2; docs/processes/writing-to-a-table.md "A grid's rows", form-and-fields.md "A grid row's Id"), the code as the page
    /// designer writes it (the tests' process Code/Crews.cs): a table row's Id is its grid row's Id, kept from step to step; a
    /// later step's Post-work updates a row changed there (same Id), adds a row added there and takes out a row taken out of the
    /// grid - the table holds exactly the grid's rows. A required column of a new row left empty refuses the action naming the
    /// grid and the row, and nothing of the press is kept. An action's own code sets a column on every row and the step's
    /// Post-work saves it with the step's columns. An Id the page sends that this process's grid never had - another process's
    /// row's - is replaced: it never reaches another process's row, and nothing of one press or process reaches another.
    /// </summary>
    public sealed class GridRowsTests
    {
        private static readonly Guid Members = Guid.Parse(CrewsProcess.MembersId);

        private static Dictionary<string, object?> Member(string name, int days, Guid? id = null)
        {
            var row = new Dictionary<string, object?> { [CrewsProcess.NameId] = name, [CrewsProcess.DaysId] = days };
            if (id is Guid rowId)
                row["id"] = rowId;
            return row;
        }

        private static Dictionary<Guid, object?> Grid(params Dictionary<string, object?>[] rows) => new() { [Members] = rows };

        private static string Unique(string name) => $"{name} {Guid.NewGuid():N}"[..20];

        private static Task<Answer<T>> CallAsync<T>(Person person, string command, string name, string value) =>
            person.Api.Post<T>($"api/Processes/{CrewsProcess.Id}/Commands/{command}",
                new PageCallRequest(null, new Dictionary<string, JsonElement> { [name] = JsonSerializer.SerializeToElement(value) }));

        private static async Task<List<CrewRow>> RowsAsync(Person person, Guid process) =>
            (await CallAsync<List<CrewRow>>(person, "rows", "process", process.ToString())).Ok();

        // The grid's rows as the Check task's page gets them: each row's Id and name.
        private static async Task<(Guid StepId, Dictionary<string, Guid> Ids)> CheckAsync(Person person, Guid process)
        {
            var check = await person.TaskAsync(process, "Check");
            var grid = Assert.IsType<JsonElement>((await person.Api.Get<TaskDto>($"api/Tasks/{check.StepId}")).Ok().Fields.Single(f => f.FieldId == Members).Value);
            return (check.StepId, grid.EnumerateArray().ToDictionary(r => r.GetProperty(CrewsProcess.NameId).GetString()!, r => r.GetProperty("id").GetGuid()));
        }

        private static Task<Answer<TaskActedDto>> ActAsync(Person person, ProcessDesign crews, Guid stepId, string action, Dictionary<Guid, object?> values) =>
            person.Api.Post<TaskActedDto>($"api/Tasks/{stepId}/Actions", new ActOnTaskRequest(crews.Action("Check", action).ActionId, values));

        [Theory, ClassData(typeof(Engines))]
        public async Task The_table_holds_exactly_the_grids_rows_each_by_its_grid_rows_id(string engine)
        {
            var host = await Hosts.For(engine);
            var crews = await CodedDesigns.CrewsAsync(host);
            var person = await host.NewPersonAsync(null);
            var (ann, bob, cem) = (Unique("Ann"), Unique("Bob"), Unique("Cem"));

            // Start writes a row per grid row; the page then gets each grid row with its Id - the table row's Id.
            var started = await person.StartAsync(crews, "Send", Grid(Member(ann, 3), Member(bob, 5)));
            var (stepId, ids) = await CheckAsync(person, started.InstanceId);
            Assert.Equal(new[] { new CrewRow(ids[ann], ann, 3, null), new CrewRow(ids[bob], bob, 5, null) }.OrderBy(r => r.Name),
                await RowsAsync(person, started.InstanceId));

            // On Check, Bob changed and moved first, Cem added, Ann taken out: the table follows - Bob keeps his row's Id.
            (await ActAsync(person, crews, stepId, "Done", Grid(Member(bob, 7, ids[bob]), Member(cem, 2)))).Ok();

            var rows = await RowsAsync(person, started.InstanceId);
            Assert.Equal(new[] { bob, cem }.Order(), rows.Select(r => r.Name));
            Assert.Equal(new CrewRow(ids[bob], bob, 7, null), rows.Single(r => r.Name == bob));
            Assert.DoesNotContain(rows, r => r.Id == ids[ann]);
            Assert.NotEqual(Guid.Empty, rows.Single(r => r.Name == cem).Id);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_new_row_left_without_a_required_column_refuses_the_action_naming_its_row_and_keeps_nothing(string engine)
        {
            var host = await Hosts.For(engine);
            var crews = await CodedDesigns.CrewsAsync(host);
            var person = await host.NewPersonAsync(null);
            var (ann, dan) = (Unique("Ann"), Unique("Dan"));

            // Row 2 has no name: the start is refused with the grid and the row named, and row 1 is not kept either.
            var refused = await person.TryStartAsync(crews, "Send", Grid(Member(ann, 3), new Dictionary<string, object?> { [CrewsProcess.DaysId] = 4 }));
            Assert.Contains("Members, row 2: Name must be filled.", refused.Refused(HttpStatusCode.BadRequest));
            Assert.Equal(0, (await CallAsync<int>(person, "count", "name", ann)).Ok());

            // On Check: Ann changed and a nameless row added - refused, and Ann stays as Start saved her.
            var started = await person.StartAsync(crews, "Send", Grid(Member(ann, 3)));
            var (stepId, ids) = await CheckAsync(person, started.InstanceId);
            var again = await ActAsync(person, crews, stepId, "Done", Grid(Member(dan, 9, ids[ann]), new Dictionary<string, object?> { [CrewsProcess.DaysId] = 1 }));
            Assert.Contains("Members, row 2: Name must be filled.", again.Refused(HttpStatusCode.BadRequest));
            Assert.Equal(new[] { new CrewRow(ids[ann], ann, 3, null) }, await RowsAsync(person, started.InstanceId));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task An_actions_code_sets_every_row_and_the_steps_post_work_saves_it(string engine)
        {
            var host = await Hosts.For(engine);
            var crews = await CodedDesigns.CrewsAsync(host);
            var person = await host.NewPersonAsync(null);
            var (ann, eda) = (Unique("Ann"), Unique("Eda"));

            var started = await person.StartAsync(crews, "Send", Grid(Member(ann, 3)));
            var (stepId, ids) = await CheckAsync(person, started.InstanceId);
            // Approve's own code sets IsApproved on every grid row - Ann's and Eda's, added on Check - before the Post-work saves them.
            (await ActAsync(person, crews, stepId, "Approve", Grid(Member(ann, 3, ids[ann]), Member(eda, 6)))).Ok();

            var rows = await RowsAsync(person, started.InstanceId);
            Assert.Equal(new[] { ann, eda }.Order(), rows.Select(r => r.Name));
            Assert.All(rows, r => Assert.True(r.IsApproved));
            Assert.Equal(ids[ann], rows.Single(r => r.Name == ann).Id);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task An_id_the_page_sends_never_reaches_another_processs_row_and_nothing_leaks_between_processes(string engine)
        {
            var host = await Hosts.For(engine);
            var crews = await CodedDesigns.CrewsAsync(host);
            var person = await host.NewPersonAsync(null);
            var (ann, bob, eve) = (Unique("Ann"), Unique("Bob"), Unique("Eve"));

            // Two processes, two presses: each its own rows.
            var a = await person.StartAsync(crews, "Send", Grid(Member(ann, 3)));
            var b = await person.StartAsync(crews, "Send", Grid(Member(bob, 5)));
            var (_, aIds) = await CheckAsync(person, a.InstanceId);
            var (bStep, bIds) = await CheckAsync(person, b.InstanceId);
            Assert.Equal(new[] { ann }, (await RowsAsync(person, a.InstanceId)).Select(r => r.Name));
            Assert.Equal(new[] { bob }, (await RowsAsync(person, b.InstanceId)).Select(r => r.Name));

            // B's page sends a row with A's row's Id (made up, or copied): it is a new row of B's, A's row is not touched; and B's
            // RemoveGone takes out none of A's rows.
            (await ActAsync(person, crews, bStep, "Done", Grid(Member(bob, 5, bIds[bob]), Member(eve, 1, aIds[ann])))).Ok();

            var bRows = await RowsAsync(person, b.InstanceId);
            Assert.Equal(new[] { bob, eve }.Order(), bRows.Select(r => r.Name));
            Assert.NotEqual(aIds[ann], bRows.Single(r => r.Name == eve).Id);
            Assert.Equal(new[] { new CrewRow(aIds[ann], ann, 3, null) }, await RowsAsync(person, a.InstanceId));
        }
    }
}
