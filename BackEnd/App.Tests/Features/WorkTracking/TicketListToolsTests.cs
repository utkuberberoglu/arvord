using App.Application.Features.Projects;
using App.Testing;
using System.Net;

namespace App.Tests.Features.WorkTracking
{
    /// <summary>
    /// The Tickets list's and the board's tools (2026-11-06; BackEnd/CLAUDE.md "Ticket tracking"): a saved filter is its
    /// owner's unless shared, and only its owner changes it; the board's quick filters are made by who administers the
    /// project and let through exactly the cards the same filter lists; a column over its limit is a warning, never a
    /// refusal; a bulk change changes each ticket on its own and says why one was not changed, 100 at most, and asks the
    /// permission the same change asks on the ticket page.
    /// </summary>
    public sealed class TicketListToolsTests
    {
        private sealed record Made(string Code, Guid Standard, Person Admin);

        private static readonly TicketListQuery All = new(null, null, null, null, null, null, null, null, null, null);

        private static async Task<Made> NewProjectAsync(ApiHost host, Guid workers)
        {
            var admin = await host.Admin();
            var form = (await admin.Api.Get<NewProjectFormDto>("api/Projects/NewForm")).Ok();
            var code = "L" + ApiHost.Unique().ToUpperInvariant()[..5].Replace("-", "");
            var made = (await admin.Api.Post<ProjectCreatedDto>("api/Projects", new CreateProjectRequest("Project " + code, code, admin.Id,
                form.Types.Select(t => t.Id).ToList(), form.Workflows[0].Id, [Who.Department(workers)]))).Ok();
            return new Made(made.Code, form.Types.First(t => t.Kind == "Standard").Id, admin);
        }

        private static async Task<TicketCreatedDto> TicketAsync(Person who, Made project, string title) =>
            (await who.Api.Post<TicketCreatedDto>($"api/Projects/{project.Code}/Tickets",
                new CreateTicketRequest(project.Standard, title, null, null, null, null, null))).Ok();

        [Theory, ClassData(typeof(Engines))]
        public async Task A_saved_filter_is_its_owner_s_unless_shared_and_only_its_owner_changes_it(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Filterers");
            var outsider = await host.NewPersonAsync(null, "Outsider");
            var project = await NewProjectAsync(host, team.Department.Id);
            var mine = (await team.Member.Api.Post<TicketFiltersDto>($"api/Projects/{project.Code}/Filters",
                new SaveTicketFilterRequest("My open ones", All with { Owner = TicketFilter.Me, HideDone = true }))).Ok().Filters.Single();
            Assert.True(mine.IsMine);
            Assert.DoesNotContain((await team.Manager.Api.Get<TicketListDto>($"api/Projects/{project.Code}/Tickets")).Ok().Filters, f => f.Id == mine.Id);
            Assert.Equal(HttpStatusCode.BadRequest, (await team.Member.Api.Post<TicketFiltersDto>($"api/Projects/{project.Code}/Filters",
                new SaveTicketFilterRequest("My open ones", All))).Status);

            (await team.Member.Api.Put<TicketFiltersDto>($"api/Projects/{project.Code}/Filters/{mine.Id}",
                new SaveTicketFilterRequest("My open ones", mine.Query, Shared: true))).Ok();
            var seen = (await team.Manager.Api.Get<TicketListDto>($"api/Projects/{project.Code}/Tickets")).Ok().Filters.Single(f => f.Id == mine.Id);
            Assert.False(seen.CanChange);
            Assert.Equal(TicketFilter.Me, seen.Query.Owner); // "me" stays "me": each person their own tickets
            Assert.Equal(HttpStatusCode.Forbidden, (await team.Manager.Api.Delete<TicketFiltersDto>($"api/Projects/{project.Code}/Filters/{mine.Id}")).Status);
            Assert.Equal(HttpStatusCode.Forbidden, (await outsider.Api.Post<TicketFiltersDto>($"api/Projects/{project.Code}/Filters",
                new SaveTicketFilterRequest("Peek", All))).Status);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_board_s_quick_filters_and_limits_are_the_administrators_and_a_limit_only_warns(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Boarders");
            var project = await NewProjectAsync(host, team.Department.Id);
            var word = "amber" + ApiHost.Unique().Replace("-", "")[..6];
            var marked = await TicketAsync(team.Member, project, $"Has {word}");
            await TicketAsync(team.Member, project, "Plain one");

            Assert.Equal(HttpStatusCode.Forbidden, (await team.Member.Api.Post<TicketFiltersDto>($"api/Projects/{project.Code}/Filters",
                new SaveTicketFilterRequest("Marked", All with { Q = word }, ForBoard: true))).Status);
            var quick = (await project.Admin.Api.Post<TicketFiltersDto>($"api/Projects/{project.Code}/Filters",
                new SaveTicketFilterRequest("Marked", All with { Q = word }, ForBoard: true))).Ok().Filters.Single(f => f.IsBoard);

            // A limit of one on the column the new tickets are in.
            var settings = (await project.Admin.Api.Get<ProjectSettingsDto>($"api/Projects/{project.Code}/Settings")).Ok();
            var board = (await team.Member.Api.Get<BoardDto>($"api/Projects/{project.Code}/Board")).Ok();
            var full = board.Columns.First(c => c.Cards.Count >= 2);
            var columns = settings.Columns.Select(c => new BoardColumnRequest(c.Id, c.Name, c.StatusIds, c.Id == full.Id ? 1 : null)).ToList();
            Assert.Equal(HttpStatusCode.BadRequest, (await project.Admin.Api.Put<ProjectSettingsDto>($"api/Projects/{project.Code}/Board",
                new SaveBoardRequest(settings.Columns.Select(c => new BoardColumnRequest(c.Id, c.Name, c.StatusIds, 0)).ToList()))).Status);
            (await project.Admin.Api.Put<ProjectSettingsDto>($"api/Projects/{project.Code}/Board", new SaveBoardRequest(columns))).Ok();

            board = (await team.Member.Api.Get<BoardDto>($"api/Projects/{project.Code}/Board")).Ok();
            var column = board.Columns.Single(c => c.Id == full.Id);
            Assert.Equal(1, column.WipLimit);
            Assert.True(column.IsOverLimit);
            Assert.Equal(new[] { marked.Id }, board.QuickFilters.Single(f => f.Id == quick.Id).Cards);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_bulk_change_changes_each_ticket_on_its_own_and_asks_the_same_permission(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Bulkers");
            var project = await NewProjectAsync(host, team.Department.Id);
            var other = await NewProjectAsync(host, team.Department.Id);
            var a = await TicketAsync(team.Member, project, "First");
            var b = await TicketAsync(team.Member, project, "Second");
            var elsewhere = await TicketAsync(team.Member, other, "Elsewhere");
            var list = (await team.Member.Api.Get<TicketListDto>($"api/Projects/{project.Code}/Tickets")).Ok();
            var priority = list.Priorities.First().Id.ToString();

            var done = (await team.Member.Api.Post<TicketBulkDto>($"api/Projects/{project.Code}/Tickets/Bulk",
                new TicketBulkRequest([a.Id, b.Id, elsewhere.Id], "priority", priority))).Ok();
            Assert.Equal(2, done.Changed);
            Assert.NotNull(done.Results.Single(r => r.TicketId == elsewhere.Id).Problem);
            foreach (var key in new[] { a.Key, b.Key })
            {
                var ticket = (await team.Member.Api.Get<TicketDto>($"api/Tickets/{key}")).Ok();
                Assert.Equal(priority, ticket.PriorityId.ToString());
                Assert.Contains(ticket.History, h => h.Items.Any(i => i.Field == "Priority"));
            }

            Assert.Equal(HttpStatusCode.BadRequest, (await team.Member.Api.Post<TicketBulkDto>($"api/Projects/{project.Code}/Tickets/Bulk",
                new TicketBulkRequest(Enumerable.Range(0, TicketBulkService.Most + 1).Select(_ => Guid.NewGuid()).ToList(), "priority", priority))).Status);
            // Removing tickets follows "Delete tickets" (an administrator's by default).
            Assert.Equal(HttpStatusCode.Forbidden, (await team.Member.Api.Post<TicketBulkDto>($"api/Projects/{project.Code}/Tickets/Bulk",
                new TicketBulkRequest([a.Id], "delete", null))).Status);
            Assert.Equal(1, (await project.Admin.Api.Post<TicketBulkDto>($"api/Projects/{project.Code}/Tickets/Bulk",
                new TicketBulkRequest([a.Id], "delete", null))).Ok().Changed);
        }
    }
}
