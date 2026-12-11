using App.Application.Features.Access;
using App.Application.Features.TemplateWorkflowSteps.Create;
using App.Application.Features.TemplateWorkflowSteps.Dto;
using App.Application.Features.TemplateWorkflows.Dto;
using App.Testing;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.Designer
{
    /// <summary>
    /// The design tables' own endpoints (BackEnd/CLAUDE.md "Always at least one admin" - enforcement points): they stay, for
    /// who may design only - a row by the process it belongs to (its own rule, else the general one; an administrator
    /// always), a list holds only those processes, everyone else gets 403 - and a delete keeps the designer's rules (a step a
    /// saved version has, the start step, stay). Each process here has its own rule, so the general one stays as it is.
    /// </summary>
    public sealed class DesignTablesTests
    {
        private static async Task<ProcessDesign> ProcessDesignedByAsync(ApiHost host, Person? designer)
        {
            var admin = await host.Admin();
            var process = await ProcessDesign.CreateAsync(admin, "Tables");
            (await admin.Api.Post<JsonElement>("api/Permissions/Rule/Own", new RuleKey(PermissionCodes.WorkflowDesign, process.Id))).Ok();
            if (designer is not null)
                (await admin.Api.Put<JsonElement>("api/Permissions/Rule/Exceptions",
                    new SetRuleExceptionRequest(PermissionCodes.WorkflowDesign, process.Id, "User", designer.Id, true))).Ok();
            return process;
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Only_who_may_design_a_process_reads_or_changes_its_rows_and_a_list_holds_only_those(string engine)
        {
            var host = await Hosts.For(engine);
            var designer = await host.NewPersonAsync(null, "Designer");
            var outsider = await host.NewPersonAsync(null, "Outsider");
            var mine = await ProcessDesignedByAsync(host, designer);
            var other = await ProcessDesignedByAsync(host, null);

            // Someone who may design nothing: no list, no row, no change.
            (await outsider.Api.Get<JsonElement>("api/TemplateWorkflows")).Refused(HttpStatusCode.Forbidden);
            (await outsider.Api.Get<JsonElement>("api/TemplateWorkflowSteps")).Refused(HttpStatusCode.Forbidden);
            (await outsider.Api.Get<JsonElement>($"api/TemplateWorkflows/{mine.Id}")).Refused(HttpStatusCode.Forbidden);
            (await outsider.Api.Get<JsonElement>($"api/TemplateWorkflowSteps/{mine.Start.TemplateStepId}")).Refused(HttpStatusCode.Forbidden);
            (await outsider.Api.Delete<JsonElement>($"api/TemplateWorkflows/{mine.Id}")).Refused(HttpStatusCode.Forbidden);
            (await outsider.Api.Post<JsonElement>("api/TemplateWorkflowSteps",
                new CreateTemplateWorkflowStepRequest(Guid.NewGuid(), mine.Id, "Sneaked in", "Task", 9, DateTime.UtcNow))).Refused(HttpStatusCode.Forbidden);
            Assert.DoesNotContain((await mine.ReloadAsync()).Design.Nodes, n => n.Name == "Sneaked in");

            // The designer of one process: its rows, not the other's.
            (await designer.Api.Get<TemplateWorkflowDto>($"api/TemplateWorkflows/{mine.Id}")).Ok();
            (await designer.Api.Get<TemplateWorkflowStepDto>($"api/TemplateWorkflowSteps/{mine.Start.TemplateStepId}")).Ok();
            (await designer.Api.Get<JsonElement>($"api/TemplateWorkflows/{other.Id}")).Refused(HttpStatusCode.Forbidden);
            (await designer.Api.Get<JsonElement>($"api/TemplateWorkflowSteps/{other.Start.TemplateStepId}")).Refused(HttpStatusCode.Forbidden);
            var processes = (await designer.Api.Get<List<TemplateWorkflowDto>>("api/TemplateWorkflows")).Ok();
            Assert.Contains(processes, p => p.Id == mine.Id);
            Assert.DoesNotContain(processes, p => p.Id == other.Id);
            var steps = (await designer.Api.Get<List<TemplateWorkflowStepDto>>("api/TemplateWorkflowSteps")).Ok();
            Assert.Contains(steps, s => s.Id == mine.Start.TemplateStepId);
            Assert.DoesNotContain(steps, s => s.Id == other.Start.TemplateStepId);

            // A row may not be moved into a process its designer may not design.
            (await designer.Api.Post<JsonElement>("api/TemplateWorkflowSteps",
                new CreateTemplateWorkflowStepRequest(Guid.NewGuid(), other.Id, "Moved in", "Task", 9, DateTime.UtcNow))).Refused(HttpStatusCode.Forbidden);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_delete_keeps_the_designers_rules(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var process = await (await (await ProcessDesign.CreateAsync(admin, "Kept rows")).AddActionAsync("Start", "Send"))
                .AddPathToNewStepAsync("Start", "Send", "Review", Who.Initiator);
            await process.AddActionAsync("Review", "Approve");
            await process.GoLiveAsync();
            var review = process.Step("Review").TemplateStepId;
            var path = process.Design.Edges.Single(e => e.ToStepId == review).TransitionId;

            Assert.False((await admin.Api.Delete<JsonElement>($"api/TemplateWorkflowSteps/{review}")).IsSuccess, "a step in a version stays");
            Assert.False((await admin.Api.Delete<JsonElement>($"api/TemplateWorkflowSteps/{process.Start.TemplateStepId}")).IsSuccess, "the start step stays");
            Assert.False((await admin.Api.Delete<JsonElement>($"api/TemplateWorkflowTransitions/{path}")).IsSuccess, "a path in a version stays");
            Assert.False((await admin.Api.Delete<JsonElement>($"api/TemplateWorkflowStepActions/{process.Action("Review", "Approve").ActionId}")).IsSuccess,
                "an action in a version stays");
            await process.ReloadAsync();
            Assert.Contains(process.Design.Nodes, n => n.TemplateStepId == review);
            Assert.Contains(process.Design.Edges, e => e.TransitionId == path);

            // One no version has goes, with the designer's own delete.
            await process.AddActionAsync("Review", "Escalate");
            await process.AddPathToNewStepAsync("Review", "Escalate", "Extra", Who.Initiator);
            Assert.Equal(HttpStatusCode.NoContent, (await admin.Api.Delete<JsonElement>($"api/TemplateWorkflowSteps/{process.Step("Extra").TemplateStepId}")).Status);
            Assert.DoesNotContain((await process.ReloadAsync()).Design.Nodes, n => n.Name == "Extra");
        }
    }
}
