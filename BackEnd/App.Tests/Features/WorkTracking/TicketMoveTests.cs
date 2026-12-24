using App.Application.Features.Projects;
using App.Application.Features.Search;
using App.Testing;
using System.Net;

namespace App.Tests.Features.WorkTracking
{
    /// <summary>
    /// Moving a ticket to another project (2026-11-06, the work tracking plan's P3; BackEnd/CLAUDE.md "Ticket tracking"): it takes
    /// the next number there, its old key still opens it and that number is never given again in the old project; its
    /// sub-tasks move with it; a sub-task does not move alone and an epic with tickets under it does not move; whoever may
    /// not create tickets in the other project cannot move one there. A project someone cannot browse is never shown to them
    /// through another: not by a link (nor one to a project in the trash), not by a moved ticket's history, not by an old
    /// key in search; a moved ticket's watchers who cannot browse the project there drop out (2026-11-11).
    /// </summary>
    public sealed class TicketMoveTests
    {
        private sealed record Made(string Code, Guid Standard, Guid SubTask, Person Admin);

        private static async Task<Made> NewProjectAsync(ApiHost host, Guid workers)
        {
            var admin = await host.Admin();
            var form = (await admin.Api.Get<NewProjectFormDto>("api/Projects/NewForm")).Ok();
            var code = "M" + ApiHost.Unique().ToUpperInvariant()[..5].Replace("-", "");
            var made = (await admin.Api.Post<ProjectCreatedDto>("api/Projects", new CreateProjectRequest("Project " + code, code, admin.Id,
                form.Types.Select(t => t.Id).ToList(), form.Workflows[0].Id, [Who.Department(workers)]))).Ok();
            return new Made(made.Code, form.Types.First(t => t.Kind == "Standard").Id, form.Types.First(t => t.Kind == "SubTask").Id, admin);
        }

        private static async Task<TicketCreatedDto> TicketAsync(Person who, Made project, string title, Guid? type = null, Guid? parent = null) =>
            (await who.Api.Post<TicketCreatedDto>($"api/Projects/{project.Code}/Tickets",
                new CreateTicketRequest(type ?? project.Standard, title, null, null, null, parent, null))).Ok();

        private static async Task<TicketDto> MoveAsync(Person who, string key, Made to)
        {
            var form = (await who.Api.Get<TicketMoveFormDto>($"api/Tickets/{key}/MoveForm")).Ok();
            var target = form.Projects.Single(p => p.Code == to.Code).Types.First();
            return (await who.Api.Post<TicketDto>($"api/Tickets/{key}/Move", new MoveTicketRequest(to.Code, target.Id, target.Statuses[0].Id))).Ok();
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_moved_ticket_keeps_its_old_key_and_its_number_is_not_given_again(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Movers");
            var from = await NewProjectAsync(host, team.Department.Id);
            var to = await NewProjectAsync(host, team.Department.Id);
            var ticket = await TicketAsync(team.Member, from, "Belongs elsewhere");
            var sub = await TicketAsync(team.Member, from, "Its part", from.SubTask, ticket.Id);

            var moved = await MoveAsync(team.Member, ticket.Key, to);
            Assert.StartsWith(to.Code + "-", moved.Key);
            Assert.Equal(moved.Key, (await team.Member.Api.Get<TicketDto>($"api/Tickets/{ticket.Key}")).Ok().Key); // the old key opens it
            var child = Assert.Single(moved.Children);
            Assert.StartsWith(to.Code + "-", child.Key);
            Assert.Equal(child.Key, (await team.Member.Api.Get<TicketDto>($"api/Tickets/{sub.Key}")).Ok().Key);

            // The old project goes on numbering after the numbers it gave.
            var next = await TicketAsync(team.Member, from, "Next one");
            Assert.True(int.Parse(next.Key.Split('-')[1]) > int.Parse(sub.Key.Split('-')[1]));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_sub_task_or_an_epic_with_tickets_does_not_move_alone(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Holders");
            var from = await NewProjectAsync(host, team.Department.Id);
            var to = await NewProjectAsync(host, team.Department.Id);
            var form = (await from.Admin.Api.Get<NewProjectFormDto>("api/Projects/NewForm")).Ok();
            var epic = await TicketAsync(team.Member, from, "Big", form.Types.First(t => t.Kind == "Epic").Id);
            var story = await TicketAsync(team.Member, from, "Under it", null, epic.Id);
            var sub = await TicketAsync(team.Member, from, "Part", from.SubTask, story.Id);
            Assert.NotNull((await team.Member.Api.Get<TicketMoveFormDto>($"api/Tickets/{epic.Key}/MoveForm")).Ok().Problem);
            Assert.NotNull((await team.Member.Api.Get<TicketMoveFormDto>($"api/Tickets/{sub.Key}/MoveForm")).Ok().Problem);
            // The story moves (its sub-task with it) and leaves its epic behind.
            var moved = await MoveAsync(team.Member, story.Key, to);
            Assert.Null(moved.ParentId);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Whoever_may_not_create_tickets_there_cannot_move_one_there(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Outsiders");
            var others = await host.NewTeamAsync("Insiders");
            var from = await NewProjectAsync(host, team.Department.Id);
            var to = await NewProjectAsync(host, others.Department.Id);
            var ticket = await TicketAsync(team.Member, from, "Stays");
            Assert.DoesNotContain((await team.Member.Api.Get<TicketMoveFormDto>($"api/Tickets/{ticket.Key}/MoveForm")).Ok().Projects, p => p.Code == to.Code);
            var types = (await to.Admin.Api.Get<TicketMoveFormDto>($"api/Tickets/{ticket.Key}/MoveForm")).Ok().Projects.Single(p => p.Code == to.Code).Types.First();
            Assert.Equal(HttpStatusCode.Forbidden, (await team.Member.Api.Post<TicketDto>($"api/Tickets/{ticket.Key}/Move",
                new MoveTicketRequest(to.Code, types.Id, types.Statuses[0].Id))).Status);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_project_one_cannot_browse_is_not_shown_through_a_link_or_a_moved_tickets_history(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Front");
            var others = await host.NewTeamAsync("Back office");
            var open = await NewProjectAsync(host, team.Department.Id);
            var closed = await NewProjectAsync(host, others.Department.Id);
            var admin = open.Admin;
            var mine = await TicketAsync(team.Member, open, "Ours");
            var theirs = await TicketAsync(others.Member, closed, "Theirs");

            // An administrator, who sees both, links them: who sees only the first sees no link there, nor can remove it.
            var linkType = (await admin.Api.Get<TicketDto>($"api/Tickets/{mine.Key}")).Ok().LinkTypes.First().Id;
            var link = Assert.Single((await admin.Api.Post<TicketDto>($"api/Tickets/{mine.Key}/Links", new AddLinkRequest(linkType, theirs.Key, true))).Ok().Links);
            Assert.Empty((await team.Member.Api.Get<TicketDto>($"api/Tickets/{mine.Key}")).Ok().Links);
            Assert.Equal(HttpStatusCode.NotFound, (await team.Member.Api.Delete<TicketDto>($"api/Tickets/{mine.Key}/Links/{link.Id}")).Status);
            Assert.Single((await admin.Api.Get<TicketDto>($"api/Tickets/{mine.Key}")).Ok().Links);

            // A ticket moved over from the other project: its history does not name that project to them.
            var came = await TicketAsync(others.Member, closed, "Came over");
            var moved = await MoveAsync(admin, came.Key, open);
            static TicketHistoryItemDto ProjectChange(TicketDto ticket) => ticket.History.SelectMany(h => h.Items).Single(i => i.Field == "Project");
            Assert.Equal("another project", ProjectChange((await team.Member.Api.Get<TicketDto>($"api/Tickets/{moved.Key}")).Ok()).From);
            Assert.Equal("Project " + closed.Code, ProjectChange((await admin.Api.Get<TicketDto>($"api/Tickets/{moved.Key}")).Ok()).From);

            // A link to a ticket of a project in the trash is shown to nobody.
            (await admin.Api.Delete<ProjectDeletedDto>($"api/Projects/{closed.Code}")).Ok();
            Assert.Empty((await admin.Api.Get<TicketDto>($"api/Tickets/{mine.Key}")).Ok().Links);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task An_old_key_tells_the_new_one_only_to_who_may_browse_where_the_ticket_is_now(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Senders");
            var others = await host.NewTeamAsync("Receivers");
            var from = await NewProjectAsync(host, team.Department.Id);
            var to = await NewProjectAsync(host, others.Department.Id);
            var ticket = await TicketAsync(team.Member, from, "Handed over");
            var moved = await MoveAsync(from.Admin, ticket.Key, to);

            // As for a number no ticket has: the key asked, nothing found.
            var outside = (await team.Member.Api.Get<SearchResultDto>($"api/Search?q={ticket.Key}")).Ok();
            Assert.Equal(ticket.Key, outside.TicketKey);
            Assert.Empty(outside.Tickets);
            var inside = (await others.Member.Api.Get<SearchResultDto>($"api/Search?q={ticket.Key}")).Ok();
            Assert.Equal(moved.Key, inside.TicketKey);
            Assert.Equal(moved.Key, Assert.Single(inside.Tickets).Key);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_moved_ticket_loses_the_watchers_who_cannot_browse_the_project_there(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Stayers");
            var others = await host.NewTeamAsync("Hosts");
            var from = await NewProjectAsync(host, team.Department.Id);
            var to = await NewProjectAsync(host, others.Department.Id);
            var ticket = await TicketAsync(team.Member, from, "Watched");
            Assert.True((await team.Member.Api.Put<TicketDto>($"api/Tickets/{ticket.Key}/Watchers", new SetWatchersRequest([team.Member.Id]))).Ok().Watching);

            // There and back, by an administrator: the watcher who could not browse the other project is off the list for good.
            var moved = await MoveAsync(from.Admin, ticket.Key, to);
            var back = await MoveAsync(from.Admin, moved.Key, from);
            Assert.False((await team.Member.Api.Get<TicketDto>($"api/Tickets/{back.Key}")).Ok().Watching);
        }
    }
}
