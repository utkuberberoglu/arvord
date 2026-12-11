using App.Application.Features.Projects;
using App.Application.Features.Search;
using App.Testing;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.WorkTracking
{
    /// <summary>
    /// Work tracking (BackEnd/CLAUDE.md "Ticket tracking", phases 1-5): a new project's board has a column for each status of
    /// its workflow; project codes are capitals and taken once; tickets made at the same moment get numbers of their own; a
    /// ticket moves only along its workflow's transitions; who may see and work (the project's own work rule); the sprint's
    /// rules; the backlog order holds through many placements (the renumbering), and a place between neighbours someone has
    /// just put in the other order is a conflict; labels at most 20; watchers hear of comments, the one who comments does not;
    /// a watcher who has left blocks no change and drops out; a changed code still opens the old keys; a key is searched as
    /// that ticket.
    /// </summary>
    public sealed class WorkTrackingTests
    {
        private sealed record Project(string Code, Guid StandardType, Guid EpicType, Person Admin);

        private static async Task<Project> NewProjectAsync(ApiHost host, Guid? workersDepartment = null)
        {
            var admin = await host.Admin();
            var form = (await admin.Api.Get<NewProjectFormDto>("api/Projects/NewForm")).Ok();
            var code = "T" + ApiHost.Unique().ToUpperInvariant()[..5].Replace("-", "");
            var workers = workersDepartment is Guid d ? new List<App.Application.Features.Assignments.AssigneeRequest> { Who.Department(d) } : null;
            var made = (await admin.Api.Post<ProjectCreatedDto>("api/Projects",
                new CreateProjectRequest("Project " + code, code, admin.Id, form.Types.Select(t => t.Id).ToList(), form.Workflows[0].Id, workers))).Ok();
            Assert.Equal(code, made.Code);
            return new Project(code, form.Types.First(t => t.Kind == "Standard").Id, form.Types.First(t => t.Kind == "Epic").Id, admin);
        }

        private static async Task<TicketCreatedDto> NewTicketAsync(Person who, Project project, string title, Guid? type = null) =>
            (await who.Api.Post<TicketCreatedDto>($"api/Projects/{project.Code}/Tickets",
                new CreateTicketRequest(type ?? project.StandardType, title, null, null, null, null, null))).Ok();

        [Theory, ClassData(typeof(Engines))]
        public async Task A_new_projects_board_has_a_column_for_each_status_of_its_workflow(string engine)
        {
            var host = await Hosts.For(engine);
            var project = await NewProjectAsync(host);
            var board = (await project.Admin.Api.Get<BoardDto>($"api/Projects/{project.Code}/Board")).Ok();
            Assert.NotEmpty(board.Columns);
            Assert.All(board.Columns, c => Assert.Single(c.Statuses));
            Assert.Equal(board.Columns.Count, board.Columns.Select(c => c.Statuses[0].Id).Distinct().Count());
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_project_code_is_kept_in_capitals_and_taken_once(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var form = (await admin.Api.Get<NewProjectFormDto>("api/Projects/NewForm")).Ok();
            var code = "c" + ApiHost.Unique()[..5];
            var made = (await admin.Api.Post<ProjectCreatedDto>("api/Projects",
                new CreateProjectRequest("Lower " + code, code, admin.Id, [form.Types[0].Id], form.Workflows[0].Id, null))).Ok();
            Assert.Equal(code.ToUpperInvariant(), made.Code);
            Assert.False((await admin.Api.Post<ProjectCreatedDto>("api/Projects",
                new CreateProjectRequest("Again " + code, code.ToUpperInvariant(), admin.Id, [form.Types[0].Id], form.Workflows[0].Id, null))).IsSuccess,
                "a code is taken once");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Tickets_made_at_the_same_moment_get_a_number_each(string engine)
        {
            var host = await Hosts.For(engine);
            var project = await NewProjectAsync(host);
            var made = await Task.WhenAll(Enumerable.Range(1, 12).Select(i => NewTicketAsync(project.Admin, project, $"Parallel {i}")));
            var numbers = made.Select(t => TicketKeys.TryParse(t.Key, out _, out var n) ? n : 0).OrderBy(n => n).ToList();
            Assert.Equal(Enumerable.Range(1, 12), numbers);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_ticket_moves_only_along_its_workflow(string engine)
        {
            var host = await Hosts.For(engine);
            var project = await NewProjectAsync(host);
            var api = project.Admin.Api;
            // The project's own workflow, made strict: To Do -> In Progress -> In Review -> Done (the product's statuses).
            Guid toDo = Guid.Parse("4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f01"), inProgress = Guid.Parse("4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f02"),
                inReview = Guid.Parse("4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f03"), done = Guid.Parse("4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f04");
            var settings = (await api.Get<ProjectSettingsDto>($"api/Projects/{project.Code}/Settings")).Ok();
            var workflow = settings.Workflows.First();
            (await api.Put<ProjectSettingsDto>($"api/Projects/{project.Code}/Workflows/{workflow.Id}", new SaveWorkflowRequest(workflow.Name, toDo,
                [new WorkflowMoveRequest(toDo, inProgress, "Start work"), new WorkflowMoveRequest(inProgress, inReview, "Ask for review"),
                 new WorkflowMoveRequest(inReview, done, "Accept")]))).Ok();

            var walked = await NewTicketAsync(project.Admin, project, "Walks the flow");
            var fresh = await NewTicketAsync(project.Admin, project, "Stays at the start");
            var start = (await api.Get<TicketDto>($"api/Tickets/{walked.Key}")).Ok();
            Assert.Equal(["Start work"], start.Moves.Select(m => m.Name));
            var moved = (await api.Post<TicketDto>($"api/Tickets/{walked.Key}/Transitions/{start.Moves[0].TransitionId}")).Ok();
            Assert.Equal("In Progress", moved.Status);
            var review = Assert.Single(moved.Moves);

            Assert.False((await api.Post<TicketDto>($"api/Tickets/{fresh.Key}/Transitions/{review.TransitionId}")).IsSuccess,
                "a move from another status is refused");
            Assert.Equal("To Do", (await api.Get<TicketDto>($"api/Tickets/{fresh.Key}")).Ok().Status);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_projects_workers_work_in_it_and_someone_else_does_not(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Developers");
            var outsider = await host.NewPersonAsync(null, "Outsider");
            var project = await NewProjectAsync(host, team.Department.Id);
            var mine = await NewTicketAsync(team.Member, project, "From a worker");
            (await team.Member.Api.Post<TicketDto>($"api/Tickets/{mine.Key}/Comments", new SaveCommentRequest("Working on it"))).Ok();
            Assert.False((await outsider.Api.Post<TicketCreatedDto>($"api/Projects/{project.Code}/Tickets",
                new CreateTicketRequest(project.StandardType, "Not mine", null, null, null, null, null))).IsSuccess, "an outsider makes no ticket");
            Assert.False((await outsider.Api.Get<TicketDto>($"api/Tickets/{mine.Key}")).IsSuccess, "an outsider does not see the project's tickets");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_sprint_starts_once_alone_with_a_ticket_and_its_unfinished_tickets_go_back_when_it_ends(string engine)
        {
            var host = await Hosts.For(engine);
            var project = await NewProjectAsync(host);
            var api = project.Admin.Api;
            var ticket = await NewTicketAsync(project.Admin, project, "Plan me");
            var backlog = (await api.Post<BacklogDto>($"api/Projects/{project.Code}/Sprints")).Ok();
            var sprint = Assert.Single(backlog.Sprints);
            var end = DateTime.UtcNow.AddDays(14).ToString("yyyy-MM-dd");
            Assert.False((await api.Post<BacklogDto>($"api/Sprints/{sprint.Id}/Start", new SaveSprintRequest(sprint.Name, null, end))).IsSuccess,
                "an empty sprint does not start");

            (await api.Post<BacklogDto>($"api/Projects/{project.Code}/Backlog/Moves", new MoveBacklogTicketRequest(ticket.Id, sprint.Id, null, null))).Ok();
            (await api.Post<BacklogDto>($"api/Sprints/{sprint.Id}/Start", new SaveSprintRequest(sprint.Name, null, end))).Ok();
            var second = (await api.Post<BacklogDto>($"api/Projects/{project.Code}/Sprints")).Ok().Sprints.Single(s => s.Id != sprint.Id);
            var another = await NewTicketAsync(project.Admin, project, "Next one");
            (await api.Post<BacklogDto>($"api/Projects/{project.Code}/Backlog/Moves", new MoveBacklogTicketRequest(another.Id, second.Id, null, null))).Ok();
            Assert.False((await api.Post<BacklogDto>($"api/Sprints/{second.Id}/Start", new SaveSprintRequest(second.Name, null, end))).IsSuccess,
                "one sprint of a project runs at a time");

            var ended = (await api.Post<BacklogDto>($"api/Sprints/{sprint.Id}/Complete", new CompleteSprintRequest(null, false))).Ok();
            Assert.Contains(ended.Backlog, t => t.Id == ticket.Id);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Only_a_standard_ticket_takes_a_sprint(string engine)
        {
            var host = await Hosts.For(engine);
            var project = await NewProjectAsync(host);
            var api = project.Admin.Api;
            var epic = await NewTicketAsync(project.Admin, project, "Big theme", project.EpicType);
            var sprint = Assert.Single((await api.Post<BacklogDto>($"api/Projects/{project.Code}/Sprints")).Ok().Sprints);
            Assert.False((await api.Post<BacklogDto>($"api/Projects/{project.Code}/Backlog/Moves",
                new MoveBacklogTicketRequest(epic.Id, sprint.Id, null, null))).IsSuccess, "an epic is in no sprint");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_backlog_keeps_the_order_people_give_through_many_placements(string engine)
        {
            var host = await Hosts.For(engine);
            var project = await NewProjectAsync(host);
            var api = project.Admin.Api;
            var a = await NewTicketAsync(project.Admin, project, "A");
            var b = await NewTicketAsync(project.Admin, project, "B");
            var c = await NewTicketAsync(project.Admin, project, "C");
            // put C just under A, then B just under A, again and again: the room between A and the next runs out
            BacklogDto backlog = null!;
            for (var round = 0; round < 15; round++)
            {
                var moving = round % 2 == 0 ? c : b;
                var below = round % 2 == 0 ? b : c;
                backlog = (await api.Post<BacklogDto>($"api/Projects/{project.Code}/Backlog/Moves",
                    new MoveBacklogTicketRequest(moving.Id, null, a.Id, below.Id))).Ok();
            }
            var order = backlog.Backlog.Where(t => t.Id == a.Id || t.Id == b.Id || t.Id == c.Id).Select(t => t.Title).ToList();
            Assert.Equal(["A", "C", "B"], order); // the last move (round 14) put C between A and B
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_place_between_neighbours_now_in_the_other_order_is_a_conflict(string engine)
        {
            var host = await Hosts.For(engine);
            var project = await NewProjectAsync(host);
            var api = project.Admin.Api;
            var a = await NewTicketAsync(project.Admin, project, "A");
            var b = await NewTicketAsync(project.Admin, project, "B");
            var c = await NewTicketAsync(project.Admin, project, "C");
            // A page that still shows C above B puts A between them: the backlog and the board answer "reload", nothing moves.
            Assert.Equal(HttpStatusCode.Conflict, (await api.Post<BacklogDto>($"api/Projects/{project.Code}/Backlog/Moves",
                new MoveBacklogTicketRequest(a.Id, null, c.Id, b.Id))).Status);
            Assert.Equal(HttpStatusCode.Conflict, (await api.Post<BoardDto>($"api/Projects/{project.Code}/Board/Moves",
                new MoveCardRequest(a.Id, null, c.Id, b.Id))).Status);
            var order = (await api.Get<BacklogDto>($"api/Projects/{project.Code}/Backlog")).Ok().Backlog.Select(t => t.Title).ToList();
            Assert.Equal(["A", "B", "C"], order);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_ticket_takes_twenty_labels_at_most(string engine)
        {
            var host = await Hosts.For(engine);
            var project = await NewProjectAsync(host);
            var ticket = await NewTicketAsync(project.Admin, project, "Labelled");
            var labelled = (await project.Admin.Api.Put<TicketDto>($"api/Tickets/{ticket.Key}/Labels", new SetLabelsRequest(["backend", "urgent"]))).Ok();
            Assert.Equal(2, labelled.Labels.Count);
            Assert.False((await project.Admin.Api.Put<TicketDto>($"api/Tickets/{ticket.Key}/Labels",
                new SetLabelsRequest(Enumerable.Range(1, 21).Select(i => $"label{i}").ToList()))).IsSuccess, "21 labels are too many");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Watchers_hear_of_a_comment_and_the_one_who_comments_does_not(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Support");
            var project = await NewProjectAsync(host, team.Department.Id);
            var ticket = await NewTicketAsync(team.Manager, project, "Watch me");
            (await team.Manager.Api.Put<TicketDto>($"api/Tickets/{ticket.Key}/Watchers", new SetWatchersRequest([team.Member.Id]))).Ok();
            await using var watcherLive = await Live.OpenAsync(host, team.Member);
            await using var authorLive = await Live.OpenAsync(host, team.Manager);
            (await team.Manager.Api.Post<TicketDto>($"api/Tickets/{ticket.Key}/Comments", new SaveCommentRequest("An update"))).Ok();
            Assert.NotNull(await watcherLive.WaitForAsync("notice"));
            Assert.Null(await authorLive.WaitForAsync("notice", milliseconds: 1500));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_watcher_who_has_left_blocks_no_change_and_drops_out(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Followers");
            var leaver = await host.NewPersonAsync((await host.NewPositionAsync("Followers leaver", team.Department.Id, team.ManagerPosition.Id)).Id, "Leaver");
            var project = await NewProjectAsync(host, team.Department.Id);
            // Only the manager chooses who watches; the member may only watch for themselves.
            (await project.Admin.Api.Put<DetailedPermissionsDto>($"api/Projects/{project.Code}/Permissions/{TicketPermissions.Watchers}",
                new SetDetailedPermissionRequest([Who.Person(team.Manager.Id)]))).Ok();
            var first = await NewTicketAsync(team.Manager, project, "Followed");
            var second = await NewTicketAsync(team.Manager, project, "Followed too");
            foreach (var key in new[] { first.Key, second.Key })
                (await team.Manager.Api.Put<TicketDto>($"api/Tickets/{key}/Watchers", new SetWatchersRequest([leaver.Id]))).Ok();
            (await project.Admin.Api.Delete<JsonElement>($"api/Organization/Users/{leaver.Id}")).Ok();

            Assert.Empty((await team.Member.Api.Get<TicketDto>($"api/Tickets/{first.Key}")).Ok().Watchers);
            // Pages loaded before the removal still send them: the member's Watch and the manager's adding someone are not
            // refused, and the one who left is off the list.
            var watched = (await team.Member.Api.Put<TicketDto>($"api/Tickets/{first.Key}/Watchers", new SetWatchersRequest([leaver.Id, team.Member.Id]))).Ok();
            Assert.True(watched.Watching);
            Assert.Equal([team.Member.Id], watched.Watchers.Select(w => w.Id));
            var added = (await team.Manager.Api.Put<TicketDto>($"api/Tickets/{second.Key}/Watchers", new SetWatchersRequest([leaver.Id, team.Member.Id]))).Ok();
            Assert.Equal([team.Member.Id], added.Watchers.Select(w => w.Id));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_changed_project_code_still_opens_the_old_keys(string engine)
        {
            var host = await Hosts.For(engine);
            var project = await NewProjectAsync(host);
            var ticket = await NewTicketAsync(project.Admin, project, "Renamed home");
            var newCode = "N" + ApiHost.Unique().ToUpperInvariant()[..5];
            (await project.Admin.Api.Put<JsonElement>($"api/Projects/{project.Code}",
                new SaveProjectRequest("Project " + newCode, newCode, project.Admin.Id))).Ok();
            var opened = (await project.Admin.Api.Get<TicketDto>($"api/Tickets/{ticket.Key}")).Ok();
            Assert.Equal($"{newCode}-1", opened.Key);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_ticket_key_typed_in_search_finds_that_ticket(string engine)
        {
            var host = await Hosts.For(engine);
            var project = await NewProjectAsync(host);
            var ticket = await NewTicketAsync(project.Admin, project, "Find me by key");
            var found = (await project.Admin.Api.Get<SearchResultDto>($"api/Search?q={ticket.Key}")).Ok();
            Assert.Equal(ticket.Key, found.TicketKey);
            Assert.Contains(found.Tickets, t => t.Key == ticket.Key);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_ticket_list_search_ignores_case(string engine)
        {
            var host = await Hosts.For(engine);
            var project = await NewProjectAsync(host);
            await NewTicketAsync(project.Admin, project, "Login page is slow");
            await NewTicketAsync(project.Admin, project, "login button colour");
            await NewTicketAsync(project.Admin, project, "Search Turkish words");
            var listed = (await project.Admin.Api.Get<TicketListDto>($"api/Projects/{project.Code}/Tickets?q=LOGIN")).Ok();
            Assert.Equal(2, listed.Rows.Count);
        }
    }
}
