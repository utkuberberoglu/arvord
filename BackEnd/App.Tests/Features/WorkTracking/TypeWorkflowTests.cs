using App.Application.Features.Projects;
using App.Testing;
using System.Net;

namespace App.Tests.Features.WorkTracking
{
    /// <summary>
    /// Each ticket type its own workflow, as in Jira (owner, 2026-12-10; BackEnd/CLAUDE.md "Ticket tracking"): an independent project
    /// adds workflows of its own (each starting in the first "to do" status, names unique in the project) and gives a type one of
    /// them; the type's tickets then offer that workflow's moves; a type is not given a workflow missing a status its tickets are
    /// in; a workflow a type follows is not removed, one none follows is.
    /// </summary>
    public sealed class TypeWorkflowTests
    {
        private static readonly Guid ToDo = Guid.Parse("4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f01"), Done = Guid.Parse("4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f04");

        [Theory, ClassData(typeof(Engines))]
        public async Task A_type_follows_a_workflow_of_its_own(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Typed");
            var admin = await host.Admin();
            var form = (await admin.Api.Get<NewProjectFormDto>("api/Projects/NewForm")).Ok();
            var code = "T" + ApiHost.Unique().ToUpperInvariant()[..5].Replace("-", "");
            var project = (await admin.Api.Post<ProjectCreatedDto>("api/Projects", new CreateProjectRequest("Project " + code, code, admin.Id,
                form.Types.Select(t => t.Id).ToList(), form.Workflows[0].Id, [Who.Department(team.Department.Id)]))).Ok().Code;
            var standard = form.Types.First(t => t.Kind == "Standard").Id;
            var main = (await admin.Api.Get<ProjectSettingsDto>($"api/Projects/{project}/Settings")).Ok().Workflows.Single();

            var added = (await admin.Api.Post<ProjectSettingsDto>($"api/Projects/{project}/Workflows", new NewTemplateRequest("Bugs"))).Ok();
            var bugs = added.Workflows.Single(w => w.Name == "Bugs");
            Assert.Empty(bugs.Types); // nobody follows it yet
            (await admin.Api.Post<ProjectSettingsDto>($"api/Projects/{project}/Workflows", new NewTemplateRequest("Bugs"))).Refused(HttpStatusCode.BadRequest);
            (await team.Member.Api.Post<ProjectSettingsDto>($"api/Projects/{project}/Workflows", new NewTemplateRequest("Mine"))).Refused(HttpStatusCode.Forbidden);
            (await admin.Api.Put<ProjectSettingsDto>($"api/Projects/{project}/Workflows/{bugs.Id}",
                new SaveWorkflowRequest("Bugs", ToDo, [new WorkflowMoveRequest(ToDo, Done, "Fix")]))).Ok();

            // A ticket in progress under the main workflow: the type cannot follow Bugs, which has no such status.
            var key = (await team.Member.Api.Post<TicketCreatedDto>($"api/Projects/{project}/Tickets",
                new CreateTicketRequest(standard, "In the middle", null, null, null, null, null))).Ok().Key;
            var start = (await team.Member.Api.Get<TicketDto>($"api/Tickets/{key}")).Ok().Moves.First(m => m.ToCategory == "InProgress");
            (await team.Member.Api.Post<TicketDto>($"api/Tickets/{key}/Transitions/{start.TransitionId}")).Ok();
            (await admin.Api.Put<ProjectSettingsDto>($"api/Projects/{project}/Types/{standard}/Workflow", new SetTypeWorkflowRequest(bugs.Id))).Refused(HttpStatusCode.BadRequest);
            // Walked on to done (To Do and Done are both in Bugs).
            var ticket = (await team.Member.Api.Get<TicketDto>($"api/Tickets/{key}")).Ok();
            for (var i = 0; i < 6 && ticket.Category != "Done"; i++)
            {
                var move = ticket.Moves.FirstOrDefault(m => m.ToCategory == "Done") ?? ticket.Moves.First(m => m.ToCategory != ticket.Category);
                ticket = (await team.Member.Api.Post<TicketDto>($"api/Tickets/{key}/Transitions/{move.TransitionId}")).Ok();
            }
            Assert.Equal("Done", ticket.Category);

            var given = (await admin.Api.Put<ProjectSettingsDto>($"api/Projects/{project}/Types/{standard}/Workflow", new SetTypeWorkflowRequest(bugs.Id))).Ok();
            Assert.Equal(bugs.Id, given.Types.Single(t => t.Id == standard).WorkflowId);
            Assert.NotEmpty(given.Workflows.Single(w => w.Id == bugs.Id).Types);
            var fresh = (await team.Member.Api.Post<TicketCreatedDto>($"api/Projects/{project}/Tickets",
                new CreateTicketRequest(standard, "A bug", null, null, null, null, null))).Ok().Key;
            Assert.Equal("Fix", Assert.Single((await team.Member.Api.Get<TicketDto>($"api/Tickets/{fresh}")).Ok().Moves).Name);

            // A workflow a type follows stays; one none follows goes.
            (await admin.Api.Delete<ProjectSettingsDto>($"api/Projects/{project}/Workflows/{bugs.Id}")).Refused(HttpStatusCode.BadRequest);
            var spare = (await admin.Api.Post<ProjectSettingsDto>($"api/Projects/{project}/Workflows", new NewTemplateRequest("Spare"))).Ok()
                .Workflows.Single(w => w.Name == "Spare");
            var left = (await admin.Api.Delete<ProjectSettingsDto>($"api/Projects/{project}/Workflows/{spare.Id}")).Ok();
            Assert.DoesNotContain(left.Workflows, w => w.Id == spare.Id);
            Assert.Contains(left.Workflows, w => w.Id == main.Id);
        }
    }
}
