using App.Application.Features.Engine;
using App.Application.Features.PageDesigner;
using App.Application.Features.ProcessStart;
using App.Application.Features.Tasks;
using App.Testing;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// Page design and forms (FrontEnd/CLAUDE.md "Pages", BackEnd/CLAUDE.md "Versions"): a new field is editable at Start and
    /// read-only on a task; its code comes from its label once and never changes; values given at the start reach the next
    /// step read-only, and a read-only field is not written whatever is sent; a field hidden on a step is never sent to it; a
    /// required field must be given; a mode set on one step leaves the others; the fields are part of the version - a running
    /// process keeps the form it started with.
    /// </summary>
    public sealed class FormTests
    {
        // Start (Send) -> Review (the reviewer: Approve) -> Archive (the reviewer: Done)
        private static async Task<(ProcessDesign Process, Person Reviewer)> ProcessAsync(ApiHost host)
        {
            var reviewer = await host.NewPersonAsync(null, "Reviewer");
            var process = await (await (await ProcessDesign.CreateAsync(await host.Admin(), "Purchase"))
                .AddActionAsync("Start", "Send"))
                .AddPathToNewStepAsync("Start", "Send", "Review", Who.Person(reviewer.Id));
            await process.AddActionAsync("Review", "Approve");
            await process.AddPathToNewStepAsync("Review", "Approve", "Archive", Who.Person(reviewer.Id));
            await process.AddActionAsync("Archive", "Done");
            return (process, reviewer);
        }

        private static async Task<PageDesignDto> AddFieldAsync(Person designer, ProcessDesign process, string label, string type = FieldDataTypes.Text) =>
            (await designer.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Fields", new SaveFieldRequest(label, type))).Ok();

        private static Task<PageDesignDto> SetModeAsync(Person designer, ProcessDesign process, string step, Guid field, string? mode) =>
            designer.Api.Put<PageDesignDto>($"api/PageDesign/{process.Id}/Modes",
                new SetModesRequest([new FieldModeChange(process.Step(step).TemplateStepId, field, mode)])).ContinueWith(t => t.Result.Ok());

        private static string? Mode(PageDesignDto page, ProcessDesign process, string step, Guid field) =>
            page.Modes.SingleOrDefault(m => m.StepId == process.Step(step).TemplateStepId && m.FieldId == field)?.Mode;

        private static string? Text(object? value) => value is JsonElement { ValueKind: JsonValueKind.String } e ? e.GetString() : value?.ToString();

        [Theory, ClassData(typeof(Engines))]
        public async Task A_new_field_is_editable_at_start_and_read_only_on_the_tasks(string engine)
        {
            var host = await Hosts.For(engine);
            var (process, _) = await ProcessAsync(host);
            var page = await AddFieldAsync(await host.Admin(), process, "Item");
            var field = page.Fields.Single(f => f.Label == "Item");
            Assert.Equal(FieldModes.Editable, Mode(page, process, "Start", field.Id));
            Assert.Equal(FieldModes.ReadOnly, Mode(page, process, "Review", field.Id));
            Assert.Equal(FieldModes.ReadOnly, Mode(page, process, "Archive", field.Id));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_fields_code_comes_from_its_label_once_and_stays(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var (process, _) = await ProcessAsync(host);
            var page = await AddFieldAsync(admin, process, "Total amount", FieldDataTypes.Decimal);
            var field = page.Fields.Single(f => f.Label == "Total amount");
            Assert.Equal("TotalAmount", field.Code);

            var renamed = (await admin.Api.Put<PageDesignDto>($"api/PageDesign/Fields/{field.Id}", new SaveFieldRequest("Grand total", FieldDataTypes.Decimal))).Ok();
            Assert.Equal("TotalAmount", renamed.Fields.Single(f => f.Id == field.Id).Code);

            var twin = (await AddFieldAsync(admin, process, "Total amount", FieldDataTypes.Decimal)).Fields.Single(f => f.Label == "Total amount");
            Assert.NotEqual(field.Code, twin.Code);
        }

        // A label may be up to 200 characters (the page designer's rule), whichever way the field is made; the code made
        // from it fits its own column.
        [Theory, ClassData(typeof(Engines))]
        public async Task A_label_of_the_longest_allowed_length_makes_a_field(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var (process, _) = await ProcessAsync(host);
            var label = "Delivery address " + new string('x', 200 - "Delivery address ".Length);
            var page = (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Fields", new SaveFieldRequest(label, FieldDataTypes.Text))).Ok();
            var field = page.Fields.Single(f => f.Label == label);
            Assert.StartsWith("DeliveryAddress", field.Code);
            var twin = (await AddFieldAsync(admin, process, label)).Fields.Single(f => f.Label == label && f.Id != field.Id);
            Assert.NotEqual(field.Code, twin.Code);

            var input = "Invoice address " + new string('y', 200 - "Invoice address ".Length);
            var dropped = (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Inputs", new AddInputRequest(input, FieldDataTypes.Text, null))).Ok();
            Assert.StartsWith("InvoiceAddress", dropped.Fields.Single(f => f.Label == input).Code);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_label_longer_than_allowed_is_refused_whichever_way_the_field_is_made(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var (process, _) = await ProcessAsync(host);
            var label = "Too long " + new string('z', 201 - "Too long ".Length);
            var refusals = new[]
            {
                await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Fields", new SaveFieldRequest(label, FieldDataTypes.Text)),
                await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Inputs", new AddInputRequest(label, FieldDataTypes.Text, null)),
                await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Pickers", new AddPickerRequest("Item", label, ["Name"], null)),
                await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Pickers",
                    new AddPickerRequest("Item", "Item", ["Name"], [new PickerFillRequest("Name", null, label)])),
            };
            foreach (var refused in refusals)
            {
                refused.Refused(HttpStatusCode.BadRequest);
                Assert.Contains("Field label can be at most 200 characters.", refused.Body);
            }
            var page = (await admin.Api.Get<PageDesignDto>($"api/PageDesign/{process.Id}")).Ok();
            Assert.DoesNotContain(page.Fields, f => f.Label == label);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_value_given_at_the_start_reaches_the_task_read_only_and_cannot_be_changed_there(string engine)
        {
            var host = await Hosts.For(engine);
            var (process, reviewer) = await ProcessAsync(host);
            var field = (await AddFieldAsync(await host.Admin(), process, "Item")).Fields.Single(f => f.Label == "Item");
            await process.GoLiveAsync();
            var started = await (await host.NewPersonAsync(null)).StartAsync(process, "Send", new() { [field.Id] = "Laptop" });

            var task = await reviewer.TaskAsync(started.InstanceId, "Review");
            var shown = (await reviewer.Api.Get<TaskDto>($"api/Tasks/{task.StepId}")).Ok().Fields.Single(f => f.FieldId == field.Id);
            Assert.Equal(FieldModes.ReadOnly, shown.Mode);
            Assert.Equal("Laptop", Text(shown.Value));

            (await reviewer.Api.Post<TaskActedDto>($"api/Tasks/{task.StepId}/Actions",
                new ActOnTaskRequest(process.Action("Review", "Approve").ActionId, new() { [field.Id] = "Changed on the way" }))).Ok();
            var next = await reviewer.TaskAsync(started.InstanceId, "Archive");
            var after = (await reviewer.Api.Get<TaskDto>($"api/Tasks/{next.StepId}")).Ok().Fields.Single(f => f.FieldId == field.Id);
            Assert.Equal("Laptop", Text(after.Value));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_field_hidden_on_a_step_is_never_sent_to_it(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var (process, reviewer) = await ProcessAsync(host);
            var field = (await AddFieldAsync(admin, process, "Salary")).Fields.Single(f => f.Label == "Salary");
            await SetModeAsync(admin, process, "Review", field.Id, null);
            await process.GoLiveAsync();
            var started = await (await host.NewPersonAsync(null)).StartAsync(process, "Send", new() { [field.Id] = "123456" });

            var task = (await reviewer.Api.Get<TaskDto>($"api/Tasks/{(await reviewer.TaskAsync(started.InstanceId, "Review")).StepId}")).Ok();
            Assert.DoesNotContain(task.Fields, f => f.FieldId == field.Id);
            Assert.DoesNotContain("123456", JsonSerializer.Serialize(task, Api.Json));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_required_field_must_be_given_at_the_start(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var (process, _) = await ProcessAsync(host);
            var field = (await AddFieldAsync(admin, process, "Reason")).Fields.Single(f => f.Label == "Reason");
            await SetModeAsync(admin, process, "Start", field.Id, FieldModes.Required);
            await process.GoLiveAsync();
            var person = await host.NewPersonAsync(null);

            var refused = await person.TryStartAsync(process, "Send");
            Assert.Equal(HttpStatusCode.BadRequest, refused.Status);
            Assert.NotEmpty(refused.Errors);
            await person.StartAsync(process, "Send", new() { [field.Id] = "Conference" });
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_mode_set_on_one_step_leaves_the_other_steps_as_they_were(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var (process, _) = await ProcessAsync(host);
            var field = (await AddFieldAsync(admin, process, "Notes")).Fields.Single(f => f.Label == "Notes");
            var page = await SetModeAsync(admin, process, "Review", field.Id, FieldModes.Editable);
            Assert.Equal(FieldModes.Editable, Mode(page, process, "Review", field.Id));
            Assert.Equal(FieldModes.ReadOnly, Mode(page, process, "Archive", field.Id));
            Assert.Equal(FieldModes.Editable, Mode(page, process, "Start", field.Id));
            Assert.Contains(field.Id, page.Steps.Single(s => s.StepId == process.Step("Review").TemplateStepId).ChangedFields);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_running_process_keeps_the_form_of_the_version_it_started_on(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var (process, reviewer) = await ProcessAsync(host);
            await process.GoLiveAsync();
            var person = await host.NewPersonAsync(null);
            var onFirst = await person.StartAsync(process, "Send");

            var field = (await AddFieldAsync(admin, process, "Added later")).Fields.Single(f => f.Label == "Added later");
            await process.GoLiveAsync();
            var startForm = (await person.Api.Get<StartFormDto>($"api/Processes/{process.Id}/StartForm")).Ok();
            Assert.Contains(startForm.Fields, f => f.FieldId == field.Id);

            var oldTask = (await reviewer.Api.Get<TaskDto>($"api/Tasks/{(await reviewer.TaskAsync(onFirst.InstanceId, "Review")).StepId}")).Ok();
            Assert.DoesNotContain(oldTask.Fields, f => f.FieldId == field.Id);
        }
    }
}
