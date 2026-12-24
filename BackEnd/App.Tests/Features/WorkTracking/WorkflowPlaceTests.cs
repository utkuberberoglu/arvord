using App.Application.Features.Projects;
using App.Testing;

namespace App.Tests.Features.WorkTracking
{
    /// <summary>
    /// Where a workflow's boxes sit (owner's decision 2026-12-10, README "To do" 6 A; BackEnd/CLAUDE.md "Ticket tracking"):
    /// saved with the workflow; a save that names none keeps them; a status that leaves the workflow takes its place with
    /// it; a project made from a template gets the template's places. The tests' own templates are named to sort last and
    /// deleted at the end: other tests start their projects from the first template.
    /// </summary>
    public sealed class WorkflowPlaceTests
    {
        // The product's statuses (BaselineSql).
        private static readonly Guid ToDo = Guid.Parse("4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f01"), InProgress = Guid.Parse("4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f02"),
            Done = Guid.Parse("4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f04");

        [Theory, ClassData(typeof(Engines))]
        public async Task Places_are_saved_kept_and_go_with_a_status_that_leaves(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var name = "Zz places " + ApiHost.Unique();
            var template = (await admin.Api.Post<TicketSettingsDto>("api/TicketSettings/Workflows", new NewTemplateRequest(name))).Ok()
                .Workflows.Single(w => w.Name == name);
            try
            {
            WorkflowMoveRequest[] moves = [new(ToDo, InProgress, "Start"), new(InProgress, Done, "Finish")];

            SettingsWorkflowDto Saved(TicketSettingsDto page) => page.Workflows.Single(w => w.Id == template.Id);
            var saved = Saved((await admin.Api.Put<TicketSettingsDto>($"api/TicketSettings/Workflows/{template.Id}", new SaveWorkflowRequest(name, ToDo, [.. moves],
                [new WorkflowPlaceRequest(ToDo, 10, 20), new WorkflowPlaceRequest(InProgress, 300, 20), new WorkflowPlaceRequest(Done, 600, 140)]))).Ok());
            Assert.Equal((300, 20), saved.Places.Where(p => p.StatusId == InProgress).Select(p => (p.X, p.Y)).Single());

            // A save without places keeps them; one moving a box changes only that box.
            var kept = Saved((await admin.Api.Put<TicketSettingsDto>($"api/TicketSettings/Workflows/{template.Id}", new SaveWorkflowRequest(name, ToDo, [.. moves]))).Ok());
            Assert.Equal(3, kept.Places.Count);
            var moved = Saved((await admin.Api.Put<TicketSettingsDto>($"api/TicketSettings/Workflows/{template.Id}", new SaveWorkflowRequest(name, ToDo, [.. moves],
                [new WorkflowPlaceRequest(Done, 640, 160)]))).Ok());
            Assert.Equal((640, 160), moved.Places.Where(p => p.StatusId == Done).Select(p => (p.X, p.Y)).Single());
            Assert.Equal((10, 20), moved.Places.Where(p => p.StatusId == ToDo).Select(p => (p.X, p.Y)).Single());

            // Done leaves the workflow: its place goes with it.
            var shorter = Saved((await admin.Api.Put<TicketSettingsDto>($"api/TicketSettings/Workflows/{template.Id}", new SaveWorkflowRequest(name, ToDo,
                [new WorkflowMoveRequest(ToDo, InProgress, "Start")]))).Ok());
            Assert.DoesNotContain(shorter.Places, p => p.StatusId == Done);
            Assert.Equal(2, shorter.Places.Count);
            }
            finally
            {
                await admin.Api.Delete<TicketSettingsDto>($"api/TicketSettings/Workflows/{template.Id}");
            }
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_project_made_from_a_template_gets_its_places(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Placed");
            var admin = await host.Admin();
            var name = "Zz placed template " + ApiHost.Unique();
            var template = (await admin.Api.Post<TicketSettingsDto>("api/TicketSettings/Workflows", new NewTemplateRequest(name))).Ok()
                .Workflows.Single(w => w.Name == name);
            try
            {
            (await admin.Api.Put<TicketSettingsDto>($"api/TicketSettings/Workflows/{template.Id}", new SaveWorkflowRequest(name, ToDo,
                [new WorkflowMoveRequest(ToDo, Done, "Close")], [new WorkflowPlaceRequest(ToDo, 40, 60), new WorkflowPlaceRequest(Done, 420, 60)]))).Ok();

            var form = (await admin.Api.Get<NewProjectFormDto>("api/Projects/NewForm")).Ok();
            var code = "P" + ApiHost.Unique().ToUpperInvariant()[..5].Replace("-", "");
            var made = (await admin.Api.Post<ProjectCreatedDto>("api/Projects", new CreateProjectRequest("Project " + code, code, admin.Id,
                form.Types.Select(t => t.Id).ToList(), template.Id, [Who.Department(team.Department.Id)]))).Ok();
            var workflow = (await admin.Api.Get<ProjectSettingsDto>($"api/Projects/{made.Code}/Settings")).Ok().Workflows.First();
            Assert.Equal([(ToDo, 40, 60), (Done, 420, 60)], workflow.Places.OrderBy(p => p.X).Select(p => (p.StatusId, p.X, p.Y)));
            }
            finally
            {
                await admin.Api.Delete<TicketSettingsDto>($"api/TicketSettings/Workflows/{template.Id}");
            }
        }
    }
}
