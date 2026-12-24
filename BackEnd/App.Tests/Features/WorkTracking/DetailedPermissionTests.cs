using App.Application.Features.Assignments;
using App.Application.Features.Projects;
using App.Testing;
using System.Net;

namespace App.Tests.Features.WorkTracking
{
    /// <summary>
    /// A project's detailed permissions (2026-11-06, the work tracking plan's P1c; BackEnd/CLAUDE.md "Ticket tracking"): each one
    /// follows its base right (Work, Admin) until a rule is written; a project's own rule decides for that project, the
    /// company default for every project without its own; a rule can take a permission away from people who work in the
    /// project; the project's lead may do everything; a rule never reaches someone who cannot browse the project (2026-11-11).
    /// </summary>
    public sealed class DetailedPermissionTests
    {
        private sealed record Made(string Code, Guid Standard, Person Admin);

        private static async Task<Made> NewProjectAsync(ApiHost host, Guid workers)
        {
            var admin = await host.Admin();
            var form = (await admin.Api.Get<NewProjectFormDto>("api/Projects/NewForm")).Ok();
            var code = "D" + ApiHost.Unique().ToUpperInvariant()[..5].Replace("-", "");
            var made = (await admin.Api.Post<ProjectCreatedDto>("api/Projects", new CreateProjectRequest("Project " + code, code, admin.Id,
                form.Types.Select(t => t.Id).ToList(), form.Workflows[0].Id, [Who.Department(workers)]))).Ok();
            return new Made(made.Code, form.Types.First(t => t.Kind == "Standard").Id, admin);
        }

        private static async Task<TicketCreatedDto> TicketAsync(Person who, Made project, string title) =>
            (await who.Api.Post<TicketCreatedDto>($"api/Projects/{project.Code}/Tickets",
                new CreateTicketRequest(project.Standard, title, null, null, null, null, null))).Ok();

        private static AssigneeRequest Person(Person p) => new("User", p.Id, null, null);

        [Theory, ClassData(typeof(Engines))]
        public async Task A_permission_follows_its_base_right_until_a_rule_gives_it(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Deleters");
            var project = await NewProjectAsync(host, team.Department.Id);
            var ticket = await TicketAsync(team.Member, project, "To be removed");
            // Delete tickets follows Admin: a worker may not.
            Assert.Equal(HttpStatusCode.Forbidden, (await team.Member.Api.Delete<TicketDeletedDto>($"api/Tickets/{ticket.Key}")).Status);
            var rules = (await project.Admin.Api.Put<DetailedPermissionsDto>($"api/Projects/{project.Code}/Permissions/{TicketPermissions.Delete}",
                new SetDetailedPermissionRequest([Person(team.Member)]))).Ok();
            Assert.Equal("Project", rules.Permissions.Single(p => p.Code == TicketPermissions.Delete).Source);
            (await team.Member.Api.Delete<TicketDeletedDto>($"api/Tickets/{ticket.Key}")).Ok();
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_rule_takes_a_permission_away_from_the_workers(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Quiet");
            var project = await NewProjectAsync(host, team.Department.Id);
            var ticket = await TicketAsync(team.Member, project, "No comments here");
            (await project.Admin.Api.Put<DetailedPermissionsDto>($"api/Projects/{project.Code}/Permissions/{TicketPermissions.CommentAdd}",
                new SetDetailedPermissionRequest([Person(team.Manager)]))).Ok();
            Assert.Equal(HttpStatusCode.Forbidden, (await team.Member.Api.Post<TicketDto>($"api/Tickets/{ticket.Key}/Comments", new SaveCommentRequest("Hi"))).Status);
            (await team.Manager.Api.Post<TicketDto>($"api/Tickets/{ticket.Key}/Comments", new SaveCommentRequest("Hi"))).Ok();
            // The rest of the work stays.
            (await team.Member.Api.Put<TicketDto>($"api/Tickets/{ticket.Key}", new SetTicketFieldRequest("title", "Still editable"))).Ok();
            var shown = (await team.Member.Api.Get<TicketDto>($"api/Tickets/{ticket.Key}")).Ok();
            Assert.DoesNotContain(TicketPermissions.CommentAdd, shown.Project.Allowed);
            Assert.Contains(TicketPermissions.Edit, shown.Project.Allowed);
            // Back to the default: the workers comment again.
            (await project.Admin.Api.Put<DetailedPermissionsDto>($"api/Projects/{project.Code}/Permissions/{TicketPermissions.CommentAdd}",
                new SetDetailedPermissionRequest(null, UseDefault: true))).Ok();
            (await team.Member.Api.Post<TicketDto>($"api/Tickets/{ticket.Key}/Comments", new SaveCommentRequest("Back"))).Ok();
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Removing_anyone_s_covers_one_s_own(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Loggers");
            var project = await NewProjectAsync(host, team.Department.Id);
            var ticket = await TicketAsync(team.Member, project, "Timed");
            // Nobody has "Delete own work logs"; the member has "Delete all work logs".
            (await project.Admin.Api.Put<DetailedPermissionsDto>($"api/Projects/{project.Code}/Permissions/{TicketPermissions.WorklogDeleteOwn}",
                new SetDetailedPermissionRequest([]))).Ok();
            (await project.Admin.Api.Put<DetailedPermissionsDto>($"api/Projects/{project.Code}/Permissions/{TicketPermissions.WorklogDeleteAll}",
                new SetDetailedPermissionRequest([Person(team.Member)]))).Ok();
            var logged = (await team.Member.Api.Post<TicketDto>($"api/Tickets/{ticket.Key}/Worklogs", new LogWorkRequest(null, "1h", null))).Ok();
            var log = Assert.Single(logged.Worklogs);
            Assert.True(log.CanRemove);
            Assert.Empty((await team.Member.Api.Delete<TicketDto>($"api/Tickets/{ticket.Key}/Worklogs/{log.Id}")).Ok().Worklogs);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_rule_for_everyone_gives_nothing_in_a_project_one_cannot_browse(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Outside");
            var others = await host.NewTeamAsync("Private");
            var mine = await NewProjectAsync(host, team.Department.Id);
            var hidden = await NewProjectAsync(host, others.Department.Id);
            // The private project's own rules: everyone may create tickets and be given one there - browsing it stays its team's.
            foreach (var permission in new[] { TicketPermissions.Create, TicketPermissions.Assignable })
                (await hidden.Admin.Api.Put<DetailedPermissionsDto>($"api/Projects/{hidden.Code}/Permissions/{permission}",
                    new SetDetailedPermissionRequest([Who.Everyone]))).Ok();

            // Not offered to move a ticket into, nor moved into.
            var ticket = await TicketAsync(team.Member, mine, "Stays mine");
            Assert.DoesNotContain((await team.Member.Api.Get<TicketMoveFormDto>($"api/Tickets/{ticket.Key}/MoveForm")).Ok().Projects, p => p.Code == hidden.Code);
            var target = (await hidden.Admin.Api.Get<TicketMoveFormDto>($"api/Tickets/{ticket.Key}/MoveForm")).Ok().Projects.Single(p => p.Code == hidden.Code).Types.First();
            Assert.Equal(HttpStatusCode.Forbidden, (await team.Member.Api.Post<TicketDto>($"api/Tickets/{ticket.Key}/Move",
                new MoveTicketRequest(hidden.Code, target.Id, target.Statuses[0].Id))).Status);

            // Nor is a ticket there given to them.
            var theirs = await TicketAsync(others.Member, hidden, "Theirs");
            Assert.DoesNotContain((await others.Member.Api.Get<TicketDto>($"api/Tickets/{theirs.Key}")).Ok().People, p => p.Id == team.Member.Id);
            Assert.Equal(HttpStatusCode.BadRequest, (await others.Member.Api.Put<TicketDto>($"api/Tickets/{theirs.Key}",
                new SetTicketFieldRequest("owner", team.Member.Id.ToString()))).Status);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_company_default_applies_where_a_project_has_no_rule_of_its_own(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Company");
            var first = await NewProjectAsync(host, team.Department.Id);
            var second = await NewProjectAsync(host, team.Department.Id);
            var admin = first.Admin;
            // The company default of Edit all comments: the team's manager (a worker otherwise lacks it: it follows Admin).
            (await admin.Api.Put<DetailedPermissionsDto>($"api/TicketSettings/Permissions/{TicketPermissions.CommentEditAll}",
                new SetDetailedPermissionRequest([Person(team.Manager)]))).Ok();
            try
            {
                var a = await TicketAsync(team.Member, first, "First");
                var b = await TicketAsync(team.Member, second, "Second");
                var ca = (await team.Member.Api.Post<TicketDto>($"api/Tickets/{a.Key}/Comments", new SaveCommentRequest("Mine"))).Ok().Comments.Single();
                var cb = (await team.Member.Api.Post<TicketDto>($"api/Tickets/{b.Key}/Comments", new SaveCommentRequest("Mine"))).Ok().Comments.Single();
                (await team.Manager.Api.Put<TicketDto>($"api/Tickets/Comments/{ca.Id}", new SaveCommentRequest("Edited by the manager"))).Ok();
                // The second project's own rule: nobody (but its lead and the administrators).
                (await admin.Api.Put<DetailedPermissionsDto>($"api/Projects/{second.Code}/Permissions/{TicketPermissions.CommentEditAll}",
                    new SetDetailedPermissionRequest([]))).Ok();
                Assert.Equal(HttpStatusCode.Forbidden, (await team.Manager.Api.Put<TicketDto>($"api/Tickets/Comments/{cb.Id}", new SaveCommentRequest("No"))).Status);
            }
            finally
            {
                (await admin.Api.Put<DetailedPermissionsDto>($"api/TicketSettings/Permissions/{TicketPermissions.CommentEditAll}",
                    new SetDetailedPermissionRequest(null, UseDefault: true))).Ok();
            }
        }
    }
}
