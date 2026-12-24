using App.Application.Features.Projects;
using App.Testing;
using System.Net;

namespace App.Tests.Features.WorkTracking
{
    /// <summary>
    /// A project's work reports (README "To do" 6 C-F; BackEnd/CLAUDE.md "Ticket tracking"): a version's page counts its tickets
    /// by category and lists what it shipped by type; the components report counts each component's tickets and time, and the
    /// tickets without one; the time report sums the work logged in the period by the group asked for, one person's too; the
    /// performance report counts each person's done tickets and logged time; the flow report counts the tickets opened and
    /// resolved each day and the cycle of the ones done; a period of more than a year, or backwards, is refused; the Tickets list
    /// filters by component.
    /// </summary>
    public sealed class WorkReportTests
    {
        private sealed record Made(string Code, Guid Standard, Person Admin);

        private static async Task<Made> NewProjectAsync(ApiHost host, Guid workers)
        {
            var admin = await host.Admin();
            var form = (await admin.Api.Get<NewProjectFormDto>("api/Projects/NewForm")).Ok();
            var code = "R" + ApiHost.Unique().ToUpperInvariant()[..5].Replace("-", "");
            var made = (await admin.Api.Post<ProjectCreatedDto>("api/Projects", new CreateProjectRequest("Project " + code, code, admin.Id,
                form.Types.Select(t => t.Id).ToList(), form.Workflows[0].Id, [Who.Department(workers)]))).Ok();
            return new Made(made.Code, form.Types.First(t => t.Kind == "Standard").Id, admin);
        }

        private static async Task<string> TicketAsync(Person who, Made project, string title) =>
            (await who.Api.Post<TicketCreatedDto>($"api/Projects/{project.Code}/Tickets",
                new CreateTicketRequest(project.Standard, title, null, null, null, null, null))).Ok().Key;

        // Walks the ticket to a done status through its workflow.
        private static async Task FinishAsync(Person who, string key)
        {
            var ticket = (await who.Api.Get<TicketDto>($"api/Tickets/{key}")).Ok();
            for (var i = 0; i < 6 && ticket.Category != "Done"; i++)
            {
                var move = ticket.Moves.FirstOrDefault(m => m.ToCategory == "Done") ?? ticket.Moves.First(m => m.ToCategory != ticket.Category);
                ticket = (await who.Api.Post<TicketDto>($"api/Tickets/{key}/Transitions/{move.TransitionId}")).Ok();
            }
            Assert.Equal("Done", ticket.Category);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_reports_count_versions_components_time_people_and_flow(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Reported");
            var project = await NewProjectAsync(host, team.Department.Id);
            var admin = project.Admin;
            var releases = (await admin.Api.Put<ProjectReleasesDto>($"api/Projects/{project.Code}/Versions",
                new SaveVersionsRequest([new VersionRequest(null, "1.0", null, null, null, false)]))).Ok();
            var version = releases.Versions.Single(v => v.Name == "1.0").Id;
            var parts = (await admin.Api.Put<ProjectReleasesDto>($"api/Projects/{project.Code}/Components",
                new SaveComponentsRequest([new ComponentRequest(null, "Billing", null, null)]))).Ok();
            var billing = parts.Components.Single(c => c.Name == "Billing").Id;

            var shipped = await TicketAsync(team.Member, project, "Shipped");
            var open = await TicketAsync(team.Member, project, "Still open");
            var loose = await TicketAsync(team.Member, project, "No component");
            foreach (var key in new[] { shipped, open })
            {
                (await team.Member.Api.Put<TicketDto>($"api/Tickets/{key}/Versions", new SetTicketVersionsRequest("Fix", [version]))).Ok();
                (await team.Member.Api.Put<TicketDto>($"api/Tickets/{key}/Components", new SetTicketIdsRequest([billing]))).Ok();
                (await team.Member.Api.Put<TicketDto>($"api/Tickets/{key}", new SetTicketFieldRequest("owner", team.Member.Id.ToString()))).Ok();
            }
            (await team.Member.Api.Post<TicketDto>($"api/Tickets/{shipped}/Worklogs", new LogWorkRequest(null, "2h", null))).Ok();
            (await team.Manager.Api.Post<TicketDto>($"api/Tickets/{open}/Worklogs", new LogWorkRequest(null, "30m", null))).Ok();
            await FinishAsync(team.Member, shipped);

            var page = (await admin.Api.Get<VersionReportDto>($"api/Projects/{project.Code}/Reports/Version?version={version}")).Ok();
            Assert.Equal(2, page.Tickets.Count);
            Assert.Equal(1, page.Done);
            Assert.Equal(shipped, Assert.Single(Assert.Single(page.Shipped).Tickets).Key);
            Assert.NotEmpty(page.Burndown);
            Assert.Equal(1, page.Burndown[^1].Open);

            var components = (await admin.Api.Get<ComponentReportDto>($"api/Projects/{project.Code}/Reports/Components")).Ok();
            var row = components.Rows.Single(r => r.ComponentId == billing);
            Assert.Equal((2, 1, 1, 150), (row.Total, row.Open, row.Done, row.SpentMinutes));
            Assert.Equal(1, components.Rows.Single(r => r.ComponentId is null).Total);

            var byPerson = (await admin.Api.Get<TimeReportDto>($"api/Projects/{project.Code}/Reports/Time?group=person")).Ok();
            Assert.Equal(150, byPerson.TotalMinutes);
            Assert.Equal(2, byPerson.Rows.Count);
            var mine = (await admin.Api.Get<TimeReportDto>($"api/Projects/{project.Code}/Reports/Time?group=ticket&person={team.Member.Id}")).Ok();
            Assert.Equal(120, Assert.Single(mine.Rows).Minutes);
            Assert.Equal(150, Assert.Single((await admin.Api.Get<TimeReportDto>($"api/Projects/{project.Code}/Reports/Time?group=component")).Ok().Rows).Minutes);

            var people = (await admin.Api.Get<PerformanceReportDto>($"api/Projects/{project.Code}/Reports/Performance")).Ok();
            var member = people.Rows.Single(r => r.PersonId == team.Member.Id);
            Assert.Equal((1, 120), (member.Done, member.LoggedMinutes));
            Assert.Equal(30, people.Rows.Single(r => r.PersonId == team.Manager.Id).LoggedMinutes);

            var flow = (await admin.Api.Get<FlowReportDto>($"api/Projects/{project.Code}/Reports/Flow")).Ok();
            Assert.Equal(3, flow.Days[^1].Created);
            Assert.Equal(1, flow.Days[^1].Resolved);
            Assert.Equal(shipped, Assert.Single(flow.Cycle).Key);
            Assert.Equal(3, flow.Days[^1].InStatus.Sum());

            var filtered = (await admin.Api.Get<TicketListDto>($"api/Projects/{project.Code}/Tickets?component={billing}")).Ok();
            Assert.Equal(2, filtered.Total);
            Assert.Equal(loose, Assert.Single((await admin.Api.Get<TicketListDto>($"api/Projects/{project.Code}/Tickets?component=none")).Ok().Rows).Key);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_period_backwards_or_longer_than_a_year_is_refused(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Periods");
            var project = await NewProjectAsync(host, team.Department.Id);
            (await project.Admin.Api.Get<FlowReportDto>($"api/Projects/{project.Code}/Reports/Flow?from=2026-05-02&to=2026-05-01")).Refused(HttpStatusCode.BadRequest);
            (await project.Admin.Api.Get<TimeReportDto>($"api/Projects/{project.Code}/Reports/Time?from=2024-01-01&to=2026-01-01")).Refused(HttpStatusCode.BadRequest);
        }
    }
}
