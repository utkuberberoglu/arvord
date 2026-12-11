using App.Application.Features.Engine;
using App.Application.Features.Pages;
using App.Application.Features.Tasks;
using App.Domain.Entities;
using App.Repositories;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.Signoffs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

namespace App.Tests.Features.Engine
{
    /// <summary>
    /// The person pieces running (owner's request 2026-12-02; docs/processes/choices-and-values.md "Who started and who acts", the
    /// code as the page designer writes it - the tests' process Code/Signoffs.cs): Started by holds who started on every step;
    /// Acting person shows whoever opens the open step, and what a step's action saves is who took it - that step's Post-work
    /// writes it into a column that points to User. A timer is no person: its action writes no Id of its own - the field keeps
    /// the person it had, and the row takes that person's.
    /// </summary>
    public sealed class PersonPieceRunTests
    {
        private static readonly Guid StartedBy = Guid.Parse(SignoffsProcess.StartedById);
        private static readonly Guid ActingPerson = Guid.Parse(SignoffsProcess.ActingPersonId);

        private static async Task<SignoffRow> RowAsync(Person person, Guid process) =>
            (await person.Api.Post<SignoffRow>($"api/Processes/{SignoffsProcess.Id}/Commands/row",
                new PageCallRequest(null, new Dictionary<string, JsonElement> { ["process"] = JsonSerializer.SerializeToElement(process.ToString()) }))).Ok();

        // The person a step's page shows in a person piece: its Id (null: empty).
        private static Guid? PersonOn(TaskDto page, Guid field) =>
            page.Fields.Single(f => f.FieldId == field).Value is JsonElement { ValueKind: JsonValueKind.Object } chosen ? chosen.GetProperty("id").GetGuid() : null;

        [Theory, ClassData(typeof(Engines))]
        public async Task Started_by_is_the_starter_on_every_step_and_acting_person_saves_who_acted(string engine)
        {
            var host = await Hosts.For(engine);
            var (signoffs, approver) = await CodedDesigns.SignoffsAsync(host);
            var initiator = await host.NewPersonAsync(null);

            var started = await initiator.StartAsync(signoffs, "Send");

            // Start's Post-work wrote who started into EmployeeId; nobody has approved yet.
            Assert.Equal(new SignoffRow(initiator.Id, null), await RowAsync(initiator, started.InstanceId));
            // On the open Check: Started by is still who started; Acting person is whoever opens the page - the approver here.
            var check = await approver.TaskAsync(started.InstanceId, "Check");
            var open = (await approver.Api.Get<TaskDto>($"api/Tasks/{check.StepId}")).Ok();
            Assert.Equal(initiator.Id, PersonOn(open, StartedBy));
            Assert.Equal(approver.Id, PersonOn(open, ActingPerson));
            Assert.All(open.Fields.Where(f => f.FieldId == StartedBy || f.FieldId == ActingPerson), f => Assert.Equal(FieldModes.ReadOnly, f.Mode));

            await approver.ActAsync(check.StepId, "Approve");

            // Check's Post-work wrote who took the action; the done step keeps both people, whoever looks at it.
            Assert.Equal(new SignoffRow(initiator.Id, approver.Id), await RowAsync(initiator, started.InstanceId));
            var done = (await initiator.Api.Get<TaskDto>($"api/Tasks/{check.StepId}")).Ok();
            Assert.Equal(initiator.Id, PersonOn(done, StartedBy));
            Assert.Equal(approver.Id, PersonOn(done, ActingPerson));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_timers_action_writes_no_id_of_its_own(string engine)
        {
            var host = await Hosts.For(engine);
            var (signoffs, approver) = await CodedDesigns.SignoffsAsync(host);
            var initiator = await host.NewPersonAsync(null);
            var started = await initiator.StartAsync(signoffs, "Send");
            var check = (await approver.TaskAsync(started.InstanceId, "Check")).StepId;

            // Check's timer is due (opened an hour ago) and takes "Approve" itself.
            using (var scope = host.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var row = await db.Set<WorkflowStep>().SingleAsync(r => r.Id == check);
                row.Createdat = DateTime.UtcNow.AddHours(-1);
                await db.SaveChangesAsync();
            }
            using (var scope = host.Services.CreateScope())
            {
                var acted = await scope.ServiceProvider.GetRequiredService<IWorkflowEngine>().TimerActAsync(check);
                Assert.True(acted.Succeeded, acted.Error);
            }

            // The timer is no person: Acting person kept the person it had - who sent it on Start - and Check's Post-work wrote that
            // person's Id, never the timer's (a User column would refuse it and the timer's action would fail).
            Assert.Equal(new SignoffRow(initiator.Id, initiator.Id), await RowAsync(initiator, started.InstanceId));
            var done = (await initiator.Api.Get<TaskDto>($"api/Tasks/{check}")).Ok();
            Assert.Equal(initiator.Id, PersonOn(done, ActingPerson));
        }
    }
}
