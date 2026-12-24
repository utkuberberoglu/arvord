using App.Application.Features.Projects;
using App.Testing;
using System.Net;

namespace App.Tests.Features.WorkTracking
{
    /// <summary>
    /// Project templates and features (2026-11-06, the work tracking plan's P1a; BackEnd/CLAUDE.md "Ticket tracking"): a project
    /// starts from a template - Kanban has no sprints and its board shows every ticket, Scrum plans in sprints with story
    /// points; sprints are planned in the backlog and go off only when none runs, and turning them off hides no ticket and
    /// rewrites nothing; story points only with estimation; an archived project is read only (no watching, no link to its
    /// tickets) and out of the list, and comes back; a removed project waits in the trash; templates and categories are the
    /// administration's.
    /// </summary>
    public sealed class ProjectTemplateTests
    {
        private sealed record Made(string Code, Guid StandardType, Person Admin);

        private static async Task<Made> FromTemplateAsync(ApiHost host, string template, Guid? workers = null)
        {
            var admin = await host.Admin();
            var form = (await admin.Api.Get<NewProjectFormDto>("api/Projects/NewForm")).Ok();
            var chosen = form.Templates.Single(t => t.Name == template);
            var code = "P" + ApiHost.Unique().ToUpperInvariant()[..5].Replace("-", "");
            var made = (await admin.Api.Post<ProjectCreatedDto>("api/Projects",
                new CreateProjectRequest("Project " + code, code, admin.Id, null, null,
                    workers is Guid d ? [Who.Department(d)] : null, TemplateId: chosen.Id))).Ok();
            var standard = form.Types.First(t => t.Kind == "Standard" && chosen.Types.Contains(t.Name)).Id;
            return new Made(made.Code, standard, admin);
        }

        private static async Task<TicketCreatedDto> NewTicketAsync(Person who, Made project, string title) =>
            (await who.Api.Post<TicketCreatedDto>($"api/Projects/{project.Code}/Tickets",
                new CreateTicketRequest(project.StandardType, title, null, null, null, null, null))).Ok();

        [Theory, ClassData(typeof(Engines))]
        public async Task A_Kanban_project_has_no_sprints_and_its_board_shows_every_ticket(string engine)
        {
            var host = await Hosts.For(engine);
            var project = await FromTemplateAsync(host, "Kanban");
            var api = project.Admin.Api;
            var ticket = await NewTicketAsync(project.Admin, project, "On the board at once");
            var board = (await api.Get<BoardDto>($"api/Projects/{project.Code}/Board")).Ok();
            Assert.Null(board.Sprint);
            Assert.Empty(board.Project!.Features);
            Assert.Contains(board.Columns.SelectMany(c => c.Cards), c => c.Key == ticket.Key);
            Assert.Equal(HttpStatusCode.BadRequest, (await api.Get<BacklogDto>($"api/Projects/{project.Code}/Backlog")).Status);
            Assert.False((await api.Post<BacklogDto>($"api/Projects/{project.Code}/Sprints")).IsSuccess, "no sprint in a project without sprints");
            Assert.False((await api.Put<TicketDto>($"api/Tickets/{ticket.Key}", new SetTicketFieldRequest("points", "3"))).IsSuccess,
                "no story points without estimation");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_Scrum_project_plans_in_sprints_with_story_points(string engine)
        {
            var host = await Hosts.For(engine);
            var project = await FromTemplateAsync(host, "Scrum");
            var api = project.Admin.Api;
            var ticket = await NewTicketAsync(project.Admin, project, "Planned");
            var backlog = (await api.Post<BacklogDto>($"api/Projects/{project.Code}/Sprints")).Ok();
            Assert.Equal(["Backlog", "Sprints", "Estimation"], backlog.Project!.Features);
            (await api.Put<TicketDto>($"api/Tickets/{ticket.Key}", new SetTicketFieldRequest("points", "3"))).Ok();
            (await api.Put<TicketDto>($"api/Tickets/{ticket.Key}", new SetTicketFieldRequest("sprint", backlog.Sprints[0].Id.ToString()))).Ok();
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Sprints_are_planned_in_the_backlog_and_go_off_only_when_none_runs(string engine)
        {
            var host = await Hosts.For(engine);
            var project = await FromTemplateAsync(host, "Scrum");
            var api = project.Admin.Api;
            Assert.False((await api.Put<ProjectSettingsDto>($"api/Projects/{project.Code}/Features", new SaveFeaturesRequest(["Sprints"]))).IsSuccess,
                "sprints need the backlog");
            var ticket = await NewTicketAsync(project.Admin, project, "In the running sprint");
            var sprint = (await api.Post<BacklogDto>($"api/Projects/{project.Code}/Sprints")).Ok().Sprints[0];
            (await api.Put<TicketDto>($"api/Tickets/{ticket.Key}", new SetTicketFieldRequest("sprint", sprint.Id.ToString()))).Ok();
            (await api.Post<BacklogDto>($"api/Sprints/{sprint.Id}/Start", new SaveSprintRequest(sprint.Name, null, DateTime.UtcNow.AddDays(14).ToString("yyyy-MM-dd")))).Ok();
            Assert.False((await api.Put<ProjectSettingsDto>($"api/Projects/{project.Code}/Features", new SaveFeaturesRequest(["Backlog", "Estimation"]))).IsSuccess,
                "sprints stay on while one runs");
            // Kanban once nothing runs: the board shows every ticket again.
            (await api.Post<BacklogDto>($"api/Sprints/{sprint.Id}/Complete", new CompleteSprintRequest(null, false))).Ok();
            var settings = (await api.Put<ProjectSettingsDto>($"api/Projects/{project.Code}/Features", new SaveFeaturesRequest(["Backlog"]))).Ok();
            Assert.Equal(["Backlog"], settings.Project.Features);
            Assert.Null((await api.Get<BoardDto>($"api/Projects/{project.Code}/Board")).Ok().Sprint);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Without_sprints_the_backlog_shows_their_tickets_and_the_sprints_come_back_as_they_were(string engine)
        {
            var host = await Hosts.For(engine);
            var project = await FromTemplateAsync(host, "Scrum");
            var api = project.Admin.Api;
            var planned = await NewTicketAsync(project.Admin, project, "In a sprint not started");
            var loose = await NewTicketAsync(project.Admin, project, "In the backlog");
            var sprint = (await api.Post<BacklogDto>($"api/Projects/{project.Code}/Sprints")).Ok().Sprints[0];
            (await api.Put<TicketDto>($"api/Tickets/{planned.Key}", new SetTicketFieldRequest("sprint", sprint.Id.ToString()))).Ok();

            (await api.Put<ProjectSettingsDto>($"api/Projects/{project.Code}/Features", new SaveFeaturesRequest(["Backlog", "Estimation"]))).Ok();
            var kanban = (await api.Get<BacklogDto>($"api/Projects/{project.Code}/Backlog")).Ok();
            Assert.Empty(kanban.Sprints);
            Assert.Contains(kanban.Backlog, t => t.Id == planned.Id);
            // Ordering it there leaves it in its sprint.
            (await api.Post<BacklogDto>($"api/Projects/{project.Code}/Backlog/Moves", new MoveBacklogTicketRequest(planned.Id, null, loose.Id, null))).Ok();

            (await api.Put<ProjectSettingsDto>($"api/Projects/{project.Code}/Features", new SaveFeaturesRequest(["Backlog", "Sprints", "Estimation"]))).Ok();
            var scrum = (await api.Get<BacklogDto>($"api/Projects/{project.Code}/Backlog")).Ok();
            Assert.Contains(scrum.Sprints.Single(s => s.Id == sprint.Id).Tickets, t => t.Id == planned.Id);
            Assert.DoesNotContain(scrum.Backlog, t => t.Id == planned.Id);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task An_archived_projects_ticket_is_neither_watched_nor_linked_to(string engine)
        {
            var host = await Hosts.For(engine);
            var archived = await FromTemplateAsync(host, "Task tracking");
            var active = await FromTemplateAsync(host, "Task tracking");
            var api = archived.Admin.Api;
            var old = await NewTicketAsync(archived.Admin, archived, "Kept as it was");
            var current = await NewTicketAsync(active.Admin, active, "Still going");
            (await api.Put<ProjectSettingsDto>($"api/Projects/{archived.Code}/Archived", new SetArchivedRequest(true))).Ok();

            Assert.Equal(HttpStatusCode.Forbidden, (await api.Put<TicketDto>($"api/Tickets/{old.Key}/Watchers", new SetWatchersRequest([archived.Admin.Id]))).Status);
            var linkType = (await api.Get<TicketDto>($"api/Tickets/{current.Key}")).Ok().LinkTypes.First().Id;
            Assert.Equal(HttpStatusCode.Forbidden, (await api.Post<TicketDto>($"api/Tickets/{current.Key}/Links", new AddLinkRequest(linkType, old.Key, true))).Status);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task An_archived_project_is_read_only_and_out_of_the_list_and_comes_back(string engine)
        {
            var host = await Hosts.For(engine);
            var project = await FromTemplateAsync(host, "Task tracking");
            var api = project.Admin.Api;
            var ticket = await NewTicketAsync(project.Admin, project, "Before the archive");
            (await api.Put<ProjectSettingsDto>($"api/Projects/{project.Code}/Archived", new SetArchivedRequest(true))).Ok();

            Assert.DoesNotContain((await api.Get<ProjectsDto>("api/Projects")).Ok().Projects, p => p.Code == project.Code);
            Assert.Contains((await api.Get<ProjectsDto>("api/Projects?archived=true")).Ok().Projects, p => p.Code == project.Code);
            var opened = (await api.Get<TicketDto>($"api/Tickets/{ticket.Key}")).Ok();
            Assert.True(opened.Project!.IsArchived);
            Assert.Equal(HttpStatusCode.Forbidden, (await api.Put<TicketDto>($"api/Tickets/{ticket.Key}", new SetTicketFieldRequest("title", "Changed"))).Status);
            Assert.False((await api.Post<TicketCreatedDto>($"api/Projects/{project.Code}/Tickets",
                new CreateTicketRequest(project.StandardType, "New", null, null, null, null, null))).IsSuccess, "no new ticket in an archived project");

            (await api.Put<ProjectSettingsDto>($"api/Projects/{project.Code}/Archived", new SetArchivedRequest(false))).Ok();
            (await api.Put<TicketDto>($"api/Tickets/{ticket.Key}", new SetTicketFieldRequest("title", "Changed again"))).Ok();
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_removed_project_waits_in_the_trash_and_comes_back(string engine)
        {
            var host = await Hosts.For(engine);
            var project = await FromTemplateAsync(host, "Bug tracking");
            var api = project.Admin.Api;
            var id = (await api.Get<ProjectsDto>("api/Projects")).Ok().Projects.Single(p => p.Code == project.Code).Id;
            (await api.Delete<ProjectDeletedDto>($"api/Projects/{project.Code}")).Ok();
            Assert.Contains((await api.Get<List<TrashedProjectDto>>("api/Projects/Trash")).Ok(), p => p.Id == id);
            (await api.Post<List<TrashedProjectDto>>($"api/Projects/Trash/{id}/Restore")).Ok();
            Assert.Contains((await api.Get<ProjectsDto>("api/Projects")).Ok().Projects, p => p.Id == id);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Templates_and_categories_are_the_administrations(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var someone = await host.NewPersonAsync(null, "Someone");
            var settings = (await admin.Api.Get<TicketSettingsDto>("api/TicketSettings")).Ok();
            var name = "Category " + ApiHost.Unique()[..6];
            var saved = (await admin.Api.Put<TicketSettingsDto>("api/TicketSettings/Categories",
                new SaveDefinitionsRequest([.. settings.Categories.Select(c => new DefinitionItemRequest(c.Id, c.Name, c.Detail)), new(null, name, "Our own")]))).Ok();
            Assert.Contains(saved.Categories, c => c.Name == name);
            Assert.Equal(HttpStatusCode.Forbidden, (await someone.Api.Put<TicketSettingsDto>("api/TicketSettings/Categories",
                new SaveDefinitionsRequest([new(null, "Mine", null)]))).Status);
            // A template with sprints but no backlog is refused.
            var scrum = saved.ProjectTemplates.First(t => t.Name == "Scrum");
            var broken = saved.ProjectTemplates.Select(t => new ProjectTemplateRequest(t.Id, t.Name, t.Description, t.Family, t.WorkflowId, t.TypeIds,
                t.Id == scrum.Id ? ["Sprints"] : t.Features)).ToList();
            Assert.False((await admin.Api.Put<TicketSettingsDto>("api/TicketSettings/ProjectTemplates", new SaveProjectTemplatesRequest(broken))).IsSuccess);
        }
    }
}
