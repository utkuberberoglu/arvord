using App.Application.Features.Pages;
using App.Application.Features.Tasks;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.Hooks;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// Read-only commands and the steps processes wait on (SDK 1.17; BackEnd/CLAUDE.md "Process data and product tables"): a
    /// command marked [Command(ReadOnly = true)] runs on a task page for anyone who may see the process, not only for the
    /// person who can act now, and it never writes; any other command stays the acting person's. Process code asks who each
    /// of a list of processes waits for in one call, answered by the product's assignment rule; a process that does not run
    /// waits for nobody.
    /// </summary>
    public sealed class ReaderCommandTests
    {
        private static PageCallRequest Args(params (string Name, string Value)[] args) =>
            new(null, args.ToDictionary(a => a.Name, a => JsonSerializer.SerializeToElement(a.Value)));

        private static Task<Answer<JsonElement>> CallAsync(Person person, Guid stepId, string command, Guid instanceId) =>
            person.Api.Post<JsonElement>($"api/Tasks/{stepId}/Commands/{command}", Args(("instance", instanceId.ToString())));

        // The page a person opens for the process: the Review task (theirs to act on, or read only).
        private static async Task<Guid> PageAsync(Person person, Guid instanceId) =>
            (await person.Api.Get<TaskDto>($"api/Tasks/Process?id={instanceId}")).Ok().StepId;

        [Theory, ClassData(typeof(Engines))]
        public async Task A_read_only_command_runs_for_whoever_may_see_the_process(string engine)
        {
            var host = await Hosts.For(engine);
            var hooks = await CodedDesigns.HooksAsync(host);
            var initiator = await host.NewPersonAsync(null);
            var stranger = await host.NewPersonAsync(null, "Stranger");
            var started = await initiator.StartAsync(hooks.Process, "Send");
            var review = (await hooks.Reviewer.TaskAsync(started.InstanceId, "Review")).StepId;
            Assert.Equal(review, await PageAsync(initiator, started.InstanceId));

            // The initiator reads the process: the read-only command runs, the writing one stays the reviewer's.
            (await CallAsync(initiator, review, "notes", started.InstanceId)).Ok();
            (await CallAsync(initiator, review, "touch", started.InstanceId)).Refused(HttpStatusCode.Forbidden);
            (await CallAsync(hooks.Reviewer, review, "touch", started.InstanceId)).Ok();
            Assert.Contains($"touched {HooksProcess.Mark(started.InstanceId)}",
                (await CallAsync(initiator, review, "notes", started.InstanceId)).Ok().EnumerateArray().Select(n => n.GetString()));

            // Someone who may not see the process runs neither.
            (await CallAsync(stranger, review, "notes", started.InstanceId)).Refused(HttpStatusCode.Forbidden);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_read_only_command_never_writes(string engine)
        {
            var host = await Hosts.For(engine);
            var hooks = await CodedDesigns.HooksAsync(host);
            var initiator = await host.NewPersonAsync(null);
            var started = await initiator.StartAsync(hooks.Process, "Send");
            var review = (await hooks.Reviewer.TaskAsync(started.InstanceId, "Review")).StepId;

            // Not even for the person who can act now.
            (await CallAsync(hooks.Reviewer, review, "sneak", started.InstanceId)).Refused(HttpStatusCode.BadRequest);
            Assert.DoesNotContain((await CallAsync(hooks.Reviewer, review, "notes", started.InstanceId)).Ok().EnumerateArray(),
                n => n.GetString()!.StartsWith("sneaked", StringComparison.Ordinal));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Process_code_reads_whom_a_list_of_processes_waits_for_at_once(string engine)
        {
            var host = await Hosts.For(engine);
            var hooks = await CodedDesigns.HooksAsync(host);
            var admin = await host.Admin();
            var initiator = await host.NewPersonAsync(null);
            var first = await initiator.StartAsync(hooks.Process, "Send");
            var second = await initiator.StartAsync(hooks.Process, "Send");
            var cancelled = await initiator.StartAsync(hooks.Process, "Send");
            (await admin.Api.Post<JsonElement>($"api/ProcessMonitor/{cancelled.InstanceId}/Cancel")).Ok();

            var rows = (await initiator.Api.Post<List<WaitingRow>>($"api/Processes/{HooksProcess.Id}/Commands/waiting",
                Args(("instances", string.Join(",", first.InstanceId, second.InstanceId, cancelled.InstanceId))))).Ok();

            // One row each for the two running ones; the cancelled one waits for nobody.
            Assert.Equal(new[] { first.InstanceId, second.InstanceId }.Order(), rows.Select(r => r.InstanceId).Order());
            foreach (var row in rows)
            {
                Assert.Equal("Review", row.StepName);
                Assert.Equal(hooks.Reviewer.Id, Assert.Single(row.People));
                Assert.Null(row.Problem);
                Assert.Equal((await hooks.Reviewer.TaskAsync(row.InstanceId, "Review")).StepId, row.RunStepId);
            }
        }
    }
}
