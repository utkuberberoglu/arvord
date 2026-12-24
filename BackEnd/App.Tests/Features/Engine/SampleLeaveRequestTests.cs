using App.Application.Features.Engine;
using App.Application.Features.Pages;
using App.Application.Features.ProcessStart;
using App.Application.Features.Tasks;
using App.Application.Features.Versions;
using App.Repositories;
using App.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.Engine
{
    /// <summary>
    /// The sample process as a new installation gets it: its code (App.Processes/LeaveRequest) runs in the API,
    /// db/sample-leave-request.sql puts its design in and the next start makes its v1. Then, as people do it: anyone asks for
    /// leave with a type and two dates, both days counted and the end not before the start; their manager accepts it, or
    /// rejects it and must write why; the outcome and the note come back to the person, whose Done ends the process; the
    /// list "Other leaves" shows only that person's others. An installation without the sample (an update does not bring it)
    /// skips these. The code is reached by its Ids, never by its types, so the tests compile there too.
    /// </summary>
    public sealed class SampleLeaveRequestTests(SampleHosts hosts) : IClassFixture<SampleHosts>
    {
        private static readonly Guid Process = Guid.Parse("9964db49-0027-4ba9-a231-20d75bf9690b");
        private static readonly Guid Send = Guid.Parse("a11cb99e-1032-4275-89e4-eea8735b88c1");
        private static readonly Guid Employee = Guid.Parse("7991ff79-e5b0-441a-908c-25b5b7cdba7f");
        private static readonly Guid LeaveType = Guid.Parse("46c27f39-75d6-4183-8038-78f9b2fd9ead");
        private static readonly Guid StartDate = Guid.Parse("bf133fd7-0707-4b6d-a60a-a9fbabbe3ac6");
        private static readonly Guid EndDate = Guid.Parse("da38ea16-1885-446d-b456-e0ecfac6b299");
        private static readonly Guid DayCount = Guid.Parse("65c79848-bd8c-418e-9a9c-03f8f5fac81c");
        private static readonly Guid CheckNote = Guid.Parse("8eec90dc-1520-427d-98da-1988680955f3");
        private static readonly Guid Outcome = Guid.Parse("019d3711-32c4-4464-9a87-6325c6197bbf");

        [Theory, ClassData(typeof(Engines))]
        public async Task A_rejected_leave_comes_back_with_the_outcome_and_the_managers_reason(string engine)
        {
            var team = await (await hosts.For(engine)).NewTeamAsync();

            // The start form: the employee is filled in, the note and the outcome are not there yet.
            var form = (await team.Member.Api.Get<StartFormDto>($"api/Processes/{Process}/StartForm")).Ok();
            Assert.Equal([Employee, LeaveType, StartDate, EndDate, DayCount], form.Fields.Select(f => f.FieldId));
            Assert.Contains(team.Member.Name, Text(form.Fields, Employee));
            Assert.Null(form.PageProblem);

            var process = (await StartAsync(team.Member, "Sick", "2026-12-28", "2027-01-02")).Ok().InstanceId;

            var check = await PageAsync(team.Manager, process);
            Assert.Equal(("Request Check", true), (check.StepName, check.CanAct));
            Assert.Equal(["Accept", "Reject"], check.Actions.Select(a => a.Name));
            Assert.Contains(team.Member.Name, Text(check.Fields, Employee));
            Assert.Contains("Sick leave", Text(check.Fields, LeaveType));
            Assert.Equal("6", Text(check.Fields, DayCount));
            Assert.DoesNotContain(check.Fields, f => f.FieldId == Outcome);
            Assert.False((await PageAsync(team.Member, process)).CanAct);

            var refused = (await ActAsync(team.Manager, check, "Reject", null)).Refused(HttpStatusCode.BadRequest);
            Assert.Contains(refused, e => e.Contains("Write why the leave is rejected."));
            refused = (await ActAsync(team.Manager, check, "Reject", new string('x', 501))).Refused(HttpStatusCode.BadRequest);
            Assert.Contains(refused, e => e.Contains("at most 500 characters"));
            (await ActAsync(team.Manager, check, "Reject", "Two people are away that week.")).Ok();

            var result = await PageAsync(team.Member, process);
            Assert.Equal(("Result", true), (result.StepName, result.CanAct));
            Assert.Equal(("Rejected", "Two people are away that week."), (Text(result.Fields, Outcome), Text(result.Fields, CheckNote)));
            Assert.All(result.Fields, f => Assert.Equal("ReadOnly", f.Mode));

            Assert.Equal("Completed", (await ActAsync(team.Member, result, "Done", null)).Ok().Status);
            var ended = await PageAsync(team.Member, process);
            Assert.Equal(("Result", false, "Rejected"), (ended.StepName, ended.IsOpen, Text(ended.Fields, Outcome)));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task An_accepted_leave_needs_no_note_and_its_dates_and_type_are_asked_for(string engine)
        {
            var team = await (await hosts.For(engine)).NewTeamAsync();

            Assert.Contains((await StartAsync(team.Member, "Annual", "2026-12-28", "2026-12-27")).Refused(HttpStatusCode.BadRequest),
                e => e.Contains("It is before the start date."));
            Assert.Contains((await StartAsync(team.Member, null, "2026-12-28", "2026-12-28")).Refused(HttpStatusCode.BadRequest),
                e => e.Contains("Leave type"));

            var process = (await StartAsync(team.Member, "Annual", "2026-12-28", "2026-12-28")).Ok().InstanceId;
            var check = await PageAsync(team.Manager, process);
            Assert.Equal("1", Text(check.Fields, DayCount));
            (await ActAsync(team.Manager, check, "Accept", null)).Ok();

            var result = await PageAsync(team.Member, process);
            Assert.Equal(("Accepted", ""), (Text(result.Fields, Outcome), Text(result.Fields, CheckNote)));
            Assert.Equal("Completed", (await ActAsync(team.Member, result, "Done", null)).Ok().Status);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Other_leaves_are_the_employees_own_newest_first_with_where_each_stands(string engine)
        {
            var host = await hosts.For(engine);
            var team = await host.NewTeamAsync();
            var other = await host.NewPersonAsync(team.MemberPosition.Id, "Other");
            await StartAsync(other, "Unpaid", "2026-11-02", "2026-11-03");
            var accepted = (await StartAsync(team.Member, "Annual", "2026-10-05", "2026-10-09")).Ok().InstanceId;
            (await ActAsync(team.Manager, await PageAsync(team.Manager, accepted), "Accept", null)).Ok();
            await StartAsync(team.Member, "Marriage", "2026-12-14", "2026-12-16");
            var process = (await StartAsync(team.Member, "Sick", "2026-12-28", "2026-12-28")).Ok().InstanceId;

            // The manager's page of this leave: the member's two others, never this one or a colleague's.
            var check = await PageAsync(team.Manager, process);
            var rows = (await team.Manager.Api.Post<JsonElement>($"api/Tasks/{check.StepId}/Commands/myLeaves", new PageCallRequest(null, null))).Ok()
                .EnumerateArray().Select(r => (r.GetProperty("type").GetString(), r.GetProperty("start").GetString(), r.GetProperty("end").GetString(),
                    r.GetProperty("days").GetString(), r.GetProperty("outcome").GetProperty("text").GetString(), r.GetProperty("outcome").GetProperty("tone").GetString())).ToList();
            Assert.Equal([
                ("Marriage leave", "2026-12-14", "2026-12-16", "3", "Waiting", "waiting"),
                ("Annual leave", "2026-10-05", "2026-10-09", "5", "Accepted", "done")], rows);

            // The start form asks the same way, before there is a process.
            var onStart = (await team.Member.Api.Post<JsonElement>($"api/Processes/{Process}/Commands/myLeaves", new PageCallRequest(null, null))).Ok();
            Assert.Equal(3, onStart.GetArrayLength());
        }

        private static async Task<Answer<ProcessStartedDto>> StartAsync(Person person, string? type, string start, string end)
        {
            var values = new Dictionary<Guid, object?> { [StartDate] = start, [EndDate] = end };
            if (type is not null)
                values[LeaveType] = Assert.Single((await person.Api.Post<List<LookupItemDto>>($"api/Processes/{Process}/Lookups/{LeaveType}",
                    new PageLookupRequest(type, null))).Ok()).Value;
            return await person.Api.Post<ProcessStartedDto>($"api/Processes/{Process}/Instances", new StartProcessRequest(values, Send));
        }

        private static async Task<TaskDto> PageAsync(Person person, Guid process)
        {
            var page = (await person.Api.Get<TaskDto>($"api/Tasks/Process?id={process}")).Ok();
            Assert.Null(page.PageProblem);
            return page;
        }

        private static Task<Answer<TaskActedDto>> ActAsync(Person person, TaskDto page, string action, string? note) =>
            person.Api.Post<TaskActedDto>($"api/Tasks/{page.StepId}/Actions",
                new ActOnTaskRequest(page.Actions.Single(a => a.Name == action).ActionId, note is null ? [] : new() { [CheckNote] = note }));

        private static string Text(IEnumerable<PageFieldDto> fields, Guid field) =>
            fields.Single(f => f.FieldId == field).Value?.ToString() ?? string.Empty;
    }

    /// <summary>An API per engine with the installation's own process code (App.Processes) and the sample's design in its database.</summary>
    public sealed class SampleHosts : IAsyncDisposable
    {
        private readonly ConcurrentDictionary<string, Lazy<Task<ApiHost>>> started = new();

        public Task<ApiHost> For(string engine)
        {
            if (TestServers.WhyNot(engine) is string why)
                Assert.Skip(why);
            var root = Path.GetDirectoryName(TestServers.FrontEndFolder())!;
            var design = Path.Combine(root, "db", "sample-leave-request.sql");
            if (!File.Exists(design) || !Directory.Exists(Path.Combine(root, "BackEnd", "App.Processes", "LeaveRequest")))
                Assert.Skip("The sample process is not in this installation.");
            return started.GetOrAdd(engine, e => new Lazy<Task<ApiHost>>(() => StartAsync(e, design))).Value;
        }

        private static async Task<ApiHost> StartAsync(string engine, string design)
        {
            var host = await ApiHost.StartAsync(engine, TestServers.For(engine)!, typeof(App.Processes.ProcessesAssembly).Assembly);
            await host.Admin();
            using var scope = host.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database;
            await database.OpenConnectionAsync();
            using (var command = database.GetDbConnection().CreateCommand())
            {
                command.CommandText = await File.ReadAllTextAsync(design);
                await command.ExecuteNonQueryAsync();
            }
            // What the API does at its next start: a process that is active and has no version gets its v1.
            Assert.Contains("Leave Request", await scope.ServiceProvider.GetRequiredService<IDesignVersions>().EnsureFirstVersionsAsync());
            return host;
        }

        public async ValueTask DisposeAsync()
        {
            foreach (var (engine, lazy) in started.Where(s => s.Value.IsValueCreated))
            {
                try
                {
                    await (await lazy.Value).DisposeAsync();
                }
                catch (Exception error)
                {
                    Console.Error.WriteLine($"A sample process {engine} test database could not be dropped: {error.Message}");
                }
            }
        }
    }
}
