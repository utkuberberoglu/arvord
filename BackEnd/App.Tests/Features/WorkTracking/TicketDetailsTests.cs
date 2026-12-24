using App.Application.Features.Chat;
using App.Application.Features.Projects;
using App.Testing;
using System.Net;

namespace App.Tests.Features.WorkTracking
{
    /// <summary>
    /// A ticket's details (2026-11-06, the work tracking plan's P3; BackEnd/CLAUDE.md "Ticket tracking"): a ticket gets a resolution
    /// when it enters a Done status and loses it when it leaves - none can be given while it is not done; releasing a version
    /// moves its unfinished tickets to the version chosen and leaves the done ones; an archived version takes no new ticket;
    /// a removed version leaves its tickets; a vote and a reaction are one per person (the same again takes it back); a web
    /// link is an http or https address.
    /// </summary>
    public sealed class TicketDetailsTests
    {
        private sealed record Made(string Code, Guid Standard, Person Admin);

        private static async Task<Made> NewProjectAsync(ApiHost host, Guid workers)
        {
            var admin = await host.Admin();
            var form = (await admin.Api.Get<NewProjectFormDto>("api/Projects/NewForm")).Ok();
            var code = "T" + ApiHost.Unique().ToUpperInvariant()[..5].Replace("-", "");
            var made = (await admin.Api.Post<ProjectCreatedDto>("api/Projects", new CreateProjectRequest("Project " + code, code, admin.Id,
                form.Types.Select(t => t.Id).ToList(), form.Workflows[0].Id, [Who.Department(workers)]))).Ok();
            return new Made(made.Code, form.Types.First(t => t.Kind == "Standard").Id, admin);
        }

        private static async Task<TicketCreatedDto> TicketAsync(Person who, Made project, string title) =>
            (await who.Api.Post<TicketCreatedDto>($"api/Projects/{project.Code}/Tickets",
                new CreateTicketRequest(project.Standard, title, null, null, null, null, null))).Ok();

        // Walks the ticket's workflow until it is in a status of the category wanted (or out of Done when away is set).
        private static async Task<TicketDto> WalkAsync(Person who, string key, bool toDone)
        {
            var ticket = (await who.Api.Get<TicketDto>($"api/Tickets/{key}")).Ok();
            for (var i = 0; i < 6 && (ticket.Category == "Done") != toDone; i++)
            {
                var move = toDone
                    ? ticket.Moves.FirstOrDefault(m => m.ToCategory == "Done") ?? ticket.Moves.First(m => m.ToCategory != ticket.Category)
                    : ticket.Moves.First(m => m.ToCategory != "Done");
                ticket = (await who.Api.Post<TicketDto>($"api/Tickets/{key}/Transitions/{move.TransitionId}")).Ok();
            }
            Assert.Equal(toDone, ticket.Category == "Done");
            return ticket;
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_ticket_is_resolved_when_done_and_unresolved_when_it_leaves(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Resolvers");
            var project = await NewProjectAsync(host, team.Department.Id);
            var ticket = await TicketAsync(team.Member, project, "To finish");
            var open = (await team.Member.Api.Get<TicketDto>($"api/Tickets/{ticket.Key}")).Ok();
            Assert.Null(open.ResolutionId);
            var anyResolution = open.Resolutions.First().Id.ToString();
            Assert.Equal(HttpStatusCode.BadRequest, (await team.Member.Api.Put<TicketDto>($"api/Tickets/{ticket.Key}",
                new SetTicketFieldRequest("resolution", anyResolution))).Status);

            var done = await WalkAsync(team.Member, ticket.Key, toDone: true);
            Assert.Equal(done.Resolutions.First().Id, done.ResolutionId); // the first of the list, when nobody chose
            Assert.NotNull(done.ResolvedAt);
            var other = done.Resolutions.Last().Id;
            Assert.Equal(other, (await team.Member.Api.Put<TicketDto>($"api/Tickets/{ticket.Key}", new SetTicketFieldRequest("resolution", other.ToString()))).Ok().ResolutionId);

            var reopened = await WalkAsync(team.Member, ticket.Key, toDone: false);
            Assert.Null(reopened.ResolutionId);
            Assert.Null(reopened.ResolvedAt);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Releasing_a_version_moves_its_unfinished_tickets_on(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Shippers");
            var project = await NewProjectAsync(host, team.Department.Id);
            var saved = (await project.Admin.Api.Put<ProjectReleasesDto>($"api/Projects/{project.Code}/Versions", new SaveVersionsRequest([
                new VersionRequest(null, "1.0", null, "2026-01-01", "2026-02-01", false),
                new VersionRequest(null, "1.1", null, null, null, false)]))).Ok();
            var first = saved.Versions.Single(v => v.Name == "1.0").Id;
            var next = saved.Versions.Single(v => v.Name == "1.1").Id;
            var finished = await TicketAsync(team.Member, project, "Shipped");
            var unfinished = await TicketAsync(team.Member, project, "Not yet");
            foreach (var key in new[] { finished.Key, unfinished.Key })
                (await team.Member.Api.Put<TicketDto>($"api/Tickets/{key}/Versions", new SetTicketVersionsRequest("Fix", [first]))).Ok();
            await WalkAsync(team.Member, finished.Key, toDone: true);

            var before = (await team.Member.Api.Get<ProjectReleasesDto>($"api/Projects/{project.Code}/Releases")).Ok().Versions.Single(v => v.Id == first);
            Assert.Equal((2, 1), (before.Tickets, before.Done));
            Assert.Equal(HttpStatusCode.Forbidden, (await team.Member.Api.Put<ProjectReleasesDto>($"api/Projects/{project.Code}/Versions/{first}/Released",
                new ReleaseRequest(true, null, next))).Status);
            var released = (await project.Admin.Api.Put<ProjectReleasesDto>($"api/Projects/{project.Code}/Versions/{first}/Released",
                new ReleaseRequest(true, null, next))).Ok();
            Assert.True(released.Versions.Single(v => v.Id == first).IsReleased);
            Assert.Equal(next, Assert.Single((await team.Member.Api.Get<TicketDto>($"api/Tickets/{unfinished.Key}")).Ok().FixVersions).Id);
            Assert.Equal(first, Assert.Single((await team.Member.Api.Get<TicketDto>($"api/Tickets/{finished.Key}")).Ok().FixVersions).Id);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task An_archived_version_takes_no_new_ticket_and_a_removed_one_leaves_its_tickets(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Archivists");
            var project = await NewProjectAsync(host, team.Department.Id);
            var saved = (await project.Admin.Api.Put<ProjectReleasesDto>($"api/Projects/{project.Code}/Versions", new SaveVersionsRequest([
                new VersionRequest(null, "Old", null, null, null, true),
                new VersionRequest(null, "Current", null, null, null, false)]))).Ok();
            var old = saved.Versions.Single(v => v.Name == "Old").Id;
            var current = saved.Versions.Single(v => v.Name == "Current").Id;
            var ticket = await TicketAsync(team.Member, project, "Versioned");
            Assert.Equal(HttpStatusCode.BadRequest, (await team.Member.Api.Put<TicketDto>($"api/Tickets/{ticket.Key}/Versions",
                new SetTicketVersionsRequest("Affects", [old]))).Status);
            (await team.Member.Api.Put<TicketDto>($"api/Tickets/{ticket.Key}/Versions", new SetTicketVersionsRequest("Affects", [current]))).Ok();
            // Removed: the list without it.
            (await project.Admin.Api.Put<ProjectReleasesDto>($"api/Projects/{project.Code}/Versions", new SaveVersionsRequest([
                new VersionRequest(old, "Old", null, null, null, true)]))).Ok();
            Assert.Empty((await team.Member.Api.Get<TicketDto>($"api/Tickets/{ticket.Key}")).Ok().AffectsVersions);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_vote_and_a_reaction_are_one_per_person_and_a_web_link_is_a_web_address(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Voters");
            var project = await NewProjectAsync(host, team.Department.Id);
            var ticket = await TicketAsync(team.Member, project, "Wanted");
            (await team.Member.Api.Put<TicketDto>($"api/Tickets/{ticket.Key}/Vote", new VoteRequest(true))).Ok();
            var twice = (await team.Member.Api.Put<TicketDto>($"api/Tickets/{ticket.Key}/Vote", new VoteRequest(true))).Ok();
            Assert.Equal(1, twice.Votes);
            Assert.True(twice.Voted);
            Assert.Equal(2, (await team.Manager.Api.Put<TicketDto>($"api/Tickets/{ticket.Key}/Vote", new VoteRequest(true))).Ok().Votes);
            Assert.Equal(1, (await team.Member.Api.Put<TicketDto>($"api/Tickets/{ticket.Key}/Vote", new VoteRequest(false))).Ok().Votes);

            var comment = (await team.Member.Api.Post<TicketDto>($"api/Tickets/{ticket.Key}/Comments", new SaveCommentRequest("Nice"))).Ok().Comments.Single();
            var reacted = (await team.Manager.Api.Post<TicketDto>($"api/Tickets/Comments/{comment.Id}/Reactions", new ReactRequest("👍"))).Ok();
            Assert.Equal(1, reacted.Comments.Single().Reactions.Single(r => r.Emoji == "👍").Count);
            var taken = (await team.Manager.Api.Post<TicketDto>($"api/Tickets/Comments/{comment.Id}/Reactions", new ReactRequest("👍"))).Ok();
            Assert.Empty(taken.Comments.Single().Reactions);
            Assert.Equal(HttpStatusCode.BadRequest, (await team.Manager.Api.Post<TicketDto>($"api/Tickets/Comments/{comment.Id}/Reactions", new ReactRequest("nice"))).Status);

            Assert.Equal(HttpStatusCode.BadRequest, (await team.Member.Api.Post<TicketDto>($"api/Tickets/{ticket.Key}/WebLinks",
                new AddWebLinkRequest("javascript:alert(1)", "Bad"))).Status);
            var linked = (await team.Member.Api.Post<TicketDto>($"api/Tickets/{ticket.Key}/WebLinks", new AddWebLinkRequest("https://example.com/spec", null))).Ok();
            Assert.Equal("https://example.com/spec", Assert.Single(linked.WebLinks).Title);
        }
    }
}
