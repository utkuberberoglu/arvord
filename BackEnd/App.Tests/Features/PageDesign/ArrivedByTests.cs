using App.Application.Features.Engine;
using App.Application.Features.ProcessStart;
using App.Application.Features.Tasks;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.Arrivals;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// A page rule may read the action that brought the process to its step (IFlowContext.ArrivedBy, SDK 1.10; BackEnd/CLAUDE.md
    /// "Arriving action": the engine and the page rules see the same value). It sees the same ArrivedBy when the step's action
    /// is taken as when the step is shown: a field the rules show only after an arrival is checked and kept when the action is
    /// taken, and a value the rules work out from the arrival is the one kept. On the first step it is null both ways.
    /// </summary>
    public sealed class ArrivedByTests
    {
        private static readonly Guid Note = Guid.Parse(ArrivalsProcess.NoteId);
        private static readonly Guid CameBy = Guid.Parse(ArrivalsProcess.CameById);

        private static string? Text(object? value) => value is JsonElement { ValueKind: JsonValueKind.String } e ? e.GetString() : value?.ToString();

        [Theory, ClassData(typeof(Engines))]
        public async Task A_page_rule_sees_the_same_arrival_when_the_step_s_action_is_taken_as_when_the_step_is_shown(string engine)
        {
            var host = await Hosts.For(engine);
            var arrivals = await CodedDesigns.ArrivalsAsync(host);
            var person = await host.NewPersonAsync(null);

            // The first step: no arrival, shown or taken - Note is hidden, so Send needs none.
            var form = (await person.Api.Get<StartFormDto>($"api/Processes/{arrivals.Id}/StartForm")).Ok();
            Assert.DoesNotContain(form.Fields, f => f.FieldId == Note);
            var started = await person.StartAsync(arrivals, "Send");

            // Shown: it arrived by Send - Note is asked for, Came by says Send.
            var check = await person.TaskAsync(started.InstanceId, "Check");
            var page = (await person.Api.Get<TaskDto>($"api/Tasks/{check.StepId}")).Ok();
            Assert.Equal(FieldModes.Required, page.Fields.Single(f => f.FieldId == Note).Mode);
            Assert.Equal("Send", Text(page.Fields.Single(f => f.FieldId == CameBy).Value));

            // Taken: the same arrival - Note is still required, and what is typed into it is kept with Came by.
            var done = arrivals.Action("Check", "Done").ActionId;
            var refused = await person.Api.Post<TaskActedDto>($"api/Tasks/{check.StepId}/Actions", new ActOnTaskRequest(done, new()));
            Assert.Contains(refused.Refused(HttpStatusCode.BadRequest), e => e.Contains("\"Note\" is required.", StringComparison.Ordinal));
            (await person.Api.Post<TaskActedDto>($"api/Tasks/{check.StepId}/Actions",
                new ActOnTaskRequest(done, new() { [Note] = "Looked at" }))).Ok();
            var kept = (await person.Api.Get<TaskDto>($"api/Tasks/{check.StepId}")).Ok();
            Assert.Equal("Looked at", Text(kept.Fields.Single(f => f.FieldId == Note).Value));
            Assert.Equal("Send", Text(kept.Fields.Single(f => f.FieldId == CameBy).Value));
        }
    }
}
