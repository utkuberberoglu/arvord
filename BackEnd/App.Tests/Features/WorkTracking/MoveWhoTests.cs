using App.Application.Features.Projects;
using App.Testing;
using System.Net;

namespace App.Tests.Features.WorkTracking
{
    /// <summary>
    /// Who may take a ticket move (owner's decision 2026-12-10, README "To do" 5; BackEnd/CLAUDE.md "Ticket tracking"): a move
    /// may name who takes it - people, positions, departments, a denied row winning - on top of the project's permission to
    /// move tickets; without a list everyone who may move tickets takes it; an administrator takes every move. The ticket page
    /// offers only the moves the person may take and a move not theirs is refused; the editor shows each move's list; a
    /// project made from a template gets the template's lists, as its own. The test's own template is named to sort last and
    /// deleted at the end: other tests start their projects from the first template.
    /// </summary>
    public sealed class MoveWhoTests
    {
        // The product's statuses (BaselineSql).
        private static readonly Guid ToDo = Guid.Parse("4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f01"), InProgress = Guid.Parse("4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f02"),
            Done = Guid.Parse("4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f04");

        private sealed record Made(string Code, Guid Standard, Person Admin, SettingsWorkflowDto Workflow);

        private static async Task<Made> NewProjectAsync(ApiHost host, Guid workers, Guid? workflowId = null)
        {
            var admin = await host.Admin();
            var form = (await admin.Api.Get<NewProjectFormDto>("api/Projects/NewForm")).Ok();
            var code = "W" + ApiHost.Unique().ToUpperInvariant()[..5].Replace("-", "");
            var made = (await admin.Api.Post<ProjectCreatedDto>("api/Projects", new CreateProjectRequest("Project " + code, code, admin.Id,
                form.Types.Select(t => t.Id).ToList(), workflowId ?? form.Workflows[0].Id, [Who.Department(workers)]))).Ok();
            var settings = (await admin.Api.Get<ProjectSettingsDto>($"api/Projects/{made.Code}/Settings")).Ok();
            return new Made(made.Code, form.Types.First(t => t.Kind == "Standard").Id, admin, settings.Workflows.First());
        }

        private static async Task<ProjectSettingsDto> SaveAsync(Made project, params WorkflowMoveRequest[] moves) =>
            (await project.Admin.Api.Put<ProjectSettingsDto>($"api/Projects/{project.Code}/Workflows/{project.Workflow.Id}",
                new SaveWorkflowRequest(project.Workflow.Name, ToDo, [.. moves]))).Ok();

        private static async Task<string> TicketAsync(Person who, Made project) =>
            (await who.Api.Post<TicketCreatedDto>($"api/Projects/{project.Code}/Tickets",
                new CreateTicketRequest(project.Standard, "Moves " + ApiHost.Unique(), null, null, null, null, null))).Ok().Key;

        [Theory, ClassData(typeof(Engines))]
        public async Task Only_the_people_a_move_names_see_it_and_take_it(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Movers");
            var project = await NewProjectAsync(host, team.Department.Id);
            var saved = await SaveAsync(project,
                new WorkflowMoveRequest(ToDo, InProgress, "Start work", [Who.Position(team.ManagerPosition.Id)]),
                new WorkflowMoveRequest(InProgress, Done, "Finish"));
            // The editor shows the list; a move without one shows none.
            var moves = saved.Workflows.Single(w => w.Id == project.Workflow.Id).Moves;
            Assert.Equal(team.ManagerPosition.Id, Assert.Single(moves.Single(m => m.Name == "Start work").Who).PositionId);
            Assert.Empty(moves.Single(m => m.Name == "Finish").Who);

            var key = await TicketAsync(team.Member, project);
            Assert.Empty((await team.Member.Api.Get<TicketDto>($"api/Tickets/{key}")).Ok().Moves); // not offered to the member
            var start = Assert.Single((await team.Manager.Api.Get<TicketDto>($"api/Tickets/{key}")).Ok().Moves);
            Assert.Equal("Start work", start.Name);
            (await team.Member.Api.Post<TicketDto>($"api/Tickets/{key}/Transitions/{start.TransitionId}")).Refused(HttpStatusCode.Forbidden);
            var moved = (await team.Manager.Api.Post<TicketDto>($"api/Tickets/{key}/Transitions/{start.TransitionId}")).Ok();
            Assert.Equal("In Progress", moved.Status);
            // A move without a list: everyone who may move tickets.
            var finish = Assert.Single((await team.Member.Api.Get<TicketDto>($"api/Tickets/{key}")).Ok().Moves);
            Assert.Equal("Done", (await team.Member.Api.Post<TicketDto>($"api/Tickets/{key}/Transitions/{finish.TransitionId}")).Ok().Status);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_denied_row_wins_and_an_administrator_takes_every_move(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Deniers");
            var project = await NewProjectAsync(host, team.Department.Id);
            await SaveAsync(project, new WorkflowMoveRequest(ToDo, InProgress, "Start work",
                [Who.Department(team.Department.Id), Who.Position(team.MemberPosition.Id, excluded: true)]));

            var key = await TicketAsync(team.Member, project);
            var start = Assert.Single((await team.Manager.Api.Get<TicketDto>($"api/Tickets/{key}")).Ok().Moves);
            Assert.Empty((await team.Member.Api.Get<TicketDto>($"api/Tickets/{key}")).Ok().Moves); // in the department, but denied
            (await team.Member.Api.Post<TicketDto>($"api/Tickets/{key}/Transitions/{start.TransitionId}")).Refused(HttpStatusCode.Forbidden);
            Assert.Equal("In Progress", (await project.Admin.Api.Post<TicketDto>($"api/Tickets/{key}/Transitions/{start.TransitionId}")).Ok().Status);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_project_made_from_a_template_gets_its_moves_lists_as_its_own(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Templated");
            var admin = await host.Admin();
            var name = "Zz who template " + ApiHost.Unique();
            var added = (await admin.Api.Post<TicketSettingsDto>("api/TicketSettings/Workflows", new NewTemplateRequest(name))).Ok();
            var template = added.Workflows.Single(w => w.Name == name);
            try
            {
            (await admin.Api.Put<TicketSettingsDto>($"api/TicketSettings/Workflows/{template.Id}", new SaveWorkflowRequest(name, ToDo,
                [new WorkflowMoveRequest(ToDo, Done, "Close", [Who.Position(team.ManagerPosition.Id)])]))).Ok();

            var project = await NewProjectAsync(host, team.Department.Id, template.Id);
            var close = Assert.Single(project.Workflow.Moves);
            Assert.Equal(team.ManagerPosition.Id, Assert.Single(close.Who).PositionId);

            // The template's list changes; the project's copy keeps its own.
            (await admin.Api.Put<TicketSettingsDto>($"api/TicketSettings/Workflows/{template.Id}", new SaveWorkflowRequest(name, ToDo,
                [new WorkflowMoveRequest(ToDo, Done, "Close", [])]))).Ok();
            var again = (await admin.Api.Get<ProjectSettingsDto>($"api/Projects/{project.Code}/Settings")).Ok().Workflows.First();
            Assert.Equal(team.ManagerPosition.Id, Assert.Single(Assert.Single(again.Moves).Who).PositionId);
            }
            finally
            {
                await admin.Api.Delete<TicketSettingsDto>($"api/TicketSettings/Workflows/{template.Id}");
            }
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_move_sent_without_a_list_keeps_the_one_it_has(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Keepers");
            var project = await NewProjectAsync(host, team.Department.Id);
            await SaveAsync(project, new WorkflowMoveRequest(ToDo, InProgress, "Start work", [Who.Position(team.ManagerPosition.Id)]));
            var renamed = await SaveAsync(project, new WorkflowMoveRequest(ToDo, InProgress, "Begin"));
            var begin = Assert.Single(renamed.Workflows.Single(w => w.Id == project.Workflow.Id).Moves);
            Assert.Equal("Begin", begin.Name);
            Assert.Single(begin.Who);
            var cleared = await SaveAsync(project, new WorkflowMoveRequest(ToDo, InProgress, "Begin", []));
            Assert.Empty(Assert.Single(cleared.Workflows.Single(w => w.Id == project.Workflow.Id).Moves).Who);
        }
    }
}
