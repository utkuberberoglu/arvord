using App.Application.Features.Pages;
using App.Application.Features.Tasks;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.Trips;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.Engine
{
    /// <summary>
    /// This process's row of a table written in the steps' Post-work (owner's decision 2026-12-01; docs/processes/writing-to-a-table.md,
    /// the code as the page designer writes it - the tests' process Code/Trips.cs): what a step saves is decided in that step's
    /// Post-work, each step writing only the fields chosen for it. The step that makes the row creates it; a later step with
    /// other lines updates only its columns and leaves the first step's values, even when the form's value changed since. One row
    /// per press (owner's decision 2026-12-02): an action's own code runs before the step's Post-work and gets the same row - what
    /// it sets is saved with the step's fields, on the step that makes the row too, and its code as the Flow designer writes it
    /// works untouched there; an action's code of before, which saves the row itself, still works with it. Nothing of one press
    /// reaches the next or another process. Several tables in one step's Post-work each get their row. A refusal - a required
    /// column of a new row left empty after everything ran: the record's Save answers it once, at the end, and the block returns
    /// it - refuses the action and keeps nothing, not even a row the same Post-work saved before it; its sentence is the
    /// action's 400 answer, which the start and task pages show as it is.
    /// </summary>
    public sealed class PostWorkRowTests
    {
        private static readonly Guid Destination = Guid.Parse(TripsProcess.DestinationId);
        private static readonly Guid Phone = Guid.Parse(TripsProcess.PhoneId);
        private static readonly Guid Note = Guid.Parse(TripsProcess.NoteId);

        private static Task<Answer<T>> CallAsync<T>(Person person, string command, string name, string value) =>
            person.Api.Post<T>($"api/Processes/{TripsProcess.Id}/Commands/{command}",
                new PageCallRequest(null, new Dictionary<string, JsonElement> { [name] = JsonSerializer.SerializeToElement(value) }));

        private static async Task<TripRows> RowsAsync(Person person, Guid process) =>
            (await CallAsync<TripRows>(person, "rows", "process", process.ToString())).Ok();

        private static async Task<int> CountAsync(Person person, string destination) =>
            (await CallAsync<int>(person, "count", "destination", destination)).Ok();

        private static string Unique(string place) => $"{place} {Guid.NewGuid():N}"[..20];

        [Theory, ClassData(typeof(Engines))]
        public async Task Each_steps_post_work_writes_only_its_own_columns_of_this_processs_row(string engine)
        {
            var host = await Hosts.For(engine);
            var trips = await CodedDesigns.TripsAsync(host);
            var person = await host.NewPersonAsync(null);
            var destination = Unique("Oslo");

            // Start's Post-work makes both rows - two tables in one step's Post-work - with its own columns only: Note, typed on
            // Start too, is not one of them. Send's own code set the outcome on the same row before: one row, saved once.
            var started = await person.StartAsync(trips, "Send", new() { [Destination] = destination, [Phone] = "555 0100", [Note] = "Typed on Start" });

            Assert.Equal(new TripRows(destination, null, "Sent", "555 0100"), await RowsAsync(person, started.InstanceId));

            // Check's Post-work writes only Note: Destination, changed on Check, stays as Start wrote it. Done's own code ran first
            // on the same row - the outcome; and its code of before, saving the row itself, IsChecked - and the Post-work saved it.
            var check = await person.TaskAsync(started.InstanceId, "Check");
            (await person.Api.Post<TaskActedDto>($"api/Tasks/{check.StepId}/Actions", new ActOnTaskRequest(trips.Action("Check", "Done").ActionId,
                new() { [Destination] = "Changed on Check", [Note] = "Looks fine" }))).Ok();

            Assert.Equal(new TripRows(destination, "Looks fine", "Done", "555 0100", true), await RowsAsync(person, started.InstanceId));
            Assert.Equal(0, await CountAsync(person, "Changed on Check"));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task An_actions_untouched_code_works_on_the_step_that_makes_the_row_and_no_row_reaches_another_press(string engine)
        {
            var host = await Hosts.For(engine);
            var trips = await CodedDesigns.TripsAsync(host);
            var person = await host.NewPersonAsync(null);
            var (first, second) = (Unique("Lima"), Unique("Quito"));

            // Close's code as the Flow designer writes it, untouched, on Start - whose Post-work makes the row: the press goes through.
            var closed = await person.StartAsync(trips, "Close", new() { [Destination] = first, [Phone] = "555 0104" });
            Assert.Equal(new TripRows(first, null, null, "555 0104"), await RowsAsync(person, closed.InstanceId));

            // Then two presses of Send, two processes: each its own row, with its own outcome - nothing of the press before.
            var a = await person.StartAsync(trips, "Send", new() { [Destination] = first, [Phone] = "555 0105" });
            var b = await person.StartAsync(trips, "Send", new() { [Destination] = second, [Phone] = "555 0106" });
            Assert.Equal(new TripRows(first, null, "Sent", "555 0105"), await RowsAsync(person, a.InstanceId));
            Assert.Equal(new TripRows(second, null, "Sent", "555 0106"), await RowsAsync(person, b.InstanceId));
            Assert.Equal(new TripRows(first, null, null, "555 0104"), await RowsAsync(person, closed.InstanceId));
        }

        private static async Task<TripStarter> StarterAsync(Person person, Guid process) =>
            (await CallAsync<TripStarter>(person, "starter", "process", process.ToString())).Ok();

        // A ready value (docs/processes/writing-to-a-table.md "Ready values"): a column gets the person who started or now in the
        // Post-work of the steps ticked, without a field - Start's Post-work of the tests' process writes both into its Trip row.
        [Theory, ClassData(typeof(Engines))]
        public async Task A_ready_value_in_the_post_work_writes_the_person_who_started_and_the_moment(string engine)
        {
            var host = await Hosts.For(engine);
            var trips = await CodedDesigns.TripsAsync(host);
            var person = await host.NewPersonAsync(null);
            var before = DateTime.UtcNow.AddSeconds(-5);

            var started = await person.StartAsync(trips, "Send", new() { [Destination] = Unique("Rome"), [Phone] = "555 0103" });

            var after = DateTime.UtcNow.AddSeconds(5);
            var written = await StarterAsync(person, started.InstanceId);
            Assert.Equal(person.Id, written.TravellerId);
            Assert.NotNull(written.SentAt);
            Assert.InRange(written.SentAt.Value, before, after);

            // Check's Post-work writes no ready value: what Start wrote stays as it was.
            var check = await person.TaskAsync(started.InstanceId, "Check");
            (await person.Api.Post<TaskActedDto>($"api/Tasks/{check.StepId}/Actions", new ActOnTaskRequest(trips.Action("Check", "Done").ActionId,
                new() { [Note] = "Fine" }))).Ok();
            Assert.Equal(written, await StarterAsync(person, started.InstanceId));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_refusal_in_the_post_work_keeps_nothing(string engine)
        {
            var host = await Hosts.For(engine);
            var trips = await CodedDesigns.TripsAsync(host);
            var person = await host.NewPersonAsync(null);
            var destination = Unique("Paris");

            // Phone left empty: the new Contact row is refused - after the Trip row was saved by the same Post-work, which goes too.
            // Send's own code had set the outcome: it is not saved either, and the refusal comes once, from the Post-work's save.
            var refused = await person.TryStartAsync(trips, "Send", new() { [Destination] = destination });

            Assert.Single(refused.Refused(HttpStatusCode.BadRequest), e => e.Contains("must be filled.", StringComparison.Ordinal));
            Assert.Contains(refused.Refused(HttpStatusCode.BadRequest), e => e.Contains("Phone must be filled.", StringComparison.Ordinal));
            Assert.Equal(0, await CountAsync(person, destination));

            // Destination left empty: the first row is refused - the column really empty after Send's code and the fields.
            var empty = await person.TryStartAsync(trips, "Send", new() { [Phone] = "555 0101" });
            Assert.Contains(empty.Refused(HttpStatusCode.BadRequest), e => e.Contains("Destination must be filled.", StringComparison.Ordinal));

            // Both given: the rows are made.
            var started = await person.StartAsync(trips, "Send", new() { [Destination] = destination, [Phone] = "555 0102" });
            Assert.Equal(new TripRows(destination, null, "Sent", "555 0102"), await RowsAsync(person, started.InstanceId));
            Assert.Equal(1, await CountAsync(person, destination));
        }
    }
}
