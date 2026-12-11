using App.Application.Features.Notifications;
using App.Application.Features.Projects;
using App.Testing;
using System.Net;

namespace App.Tests.Features.WorkTracking
{
    /// <summary>
    /// A status's settings and the change notifications (owner, 2026-12-10; BackEnd/CLAUDE.md "Ticket tracking", "Notifications"):
    /// an administrator makes a status from a workflow editor and gives it a list of who hears a ticket moved into it; a ticket moved
    /// is heard by its people (who reported it, has it, watches it) and by the new status's list, a ticket changed by its people with
    /// the fields that changed - never by the one who did it, and the one it was given to hears Assigned instead; a passive status
    /// takes no ticket any more (not offered, refused) while the tickets in it may leave, is never a workflow's start, and is not
    /// added to a workflow anew. The statuses the test makes are named to sort last; the scratch database goes at the end.
    /// </summary>
    public sealed class StatusSettingsTests
    {
        // The product's statuses (BaselineSql).
        private static readonly Guid ToDo = Guid.Parse("4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f01"), Done = Guid.Parse("4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f04");

        private sealed record Made(string Code, Guid Standard, Person Admin, SettingsWorkflowDto Workflow);

        private static async Task<Made> NewProjectAsync(ApiHost host, Guid workers)
        {
            var admin = await host.Admin();
            var form = (await admin.Api.Get<NewProjectFormDto>("api/Projects/NewForm")).Ok();
            var code = "S" + ApiHost.Unique().ToUpperInvariant()[..5].Replace("-", "");
            var made = (await admin.Api.Post<ProjectCreatedDto>("api/Projects", new CreateProjectRequest("Project " + code, code, admin.Id,
                form.Types.Select(t => t.Id).ToList(), form.Workflows[0].Id, [Who.Department(workers)]))).Ok();
            var settings = (await admin.Api.Get<ProjectSettingsDto>($"api/Projects/{made.Code}/Settings")).Ok();
            Assert.True(settings.CanAddStatus);
            return new Made(made.Code, form.Types.First(t => t.Kind == "Standard").Id, admin, settings.Workflows.First());
        }

        // The company's statuses saved whole, this one's settings changed.
        private static Task<Answer<TicketSettingsDto>> SaveStatusAsync(Person admin, TicketSettingsDto settings, Guid statusId, bool? passive = null,
            List<App.Application.Features.Assignments.AssigneeRequest>? notify = null) =>
            admin.Api.Put<TicketSettingsDto>("api/TicketSettings/Statuses", new SaveDefinitionsRequest([.. settings.Statuses.Select(s =>
                s.Id == statusId ? new DefinitionItemRequest(s.Id, s.Name, s.Detail, null, passive, notify) : new DefinitionItemRequest(s.Id, s.Name, s.Detail))]));

        private static async Task<List<NotificationDto>> HeardAsync(Person who, string key) =>
            (await who.Api.Get<NotificationsDto>("api/Notifications")).Ok().Items.Where(n => n.TicketKey == key).ToList();

        [Theory, ClassData(typeof(Engines))]
        public async Task A_status_made_in_the_editor_tells_its_list_and_changes_tell_the_ticket_s_people(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Notified");
            var project = await NewProjectAsync(host, team.Department.Id);
            var admin = project.Admin;
            var qaName = "Zz QA " + ApiHost.Unique();
            var qa = (await admin.Api.Post<SettingsStatusDto>("api/TicketSettings/Statuses", new NewStatusRequest(qaName, "InProgress"))).Ok();
            Assert.Equal(("InProgress", false), (qa.Category, qa.IsPassive));
            (await team.Member.Api.Post<SettingsStatusDto>("api/TicketSettings/Statuses", new NewStatusRequest("Zz mine", "ToDo"))).Refused(HttpStatusCode.Forbidden);
            (await admin.Api.Post<SettingsStatusDto>("api/TicketSettings/Statuses", new NewStatusRequest(qaName, "Done"))).Refused(HttpStatusCode.BadRequest);

            // The managers hear a ticket moved into it.
            var settings = (await admin.Api.Get<TicketSettingsDto>("api/TicketSettings")).Ok();
            var saved = (await SaveStatusAsync(admin, settings, qa.Id, notify: [Who.Position(team.ManagerPosition.Id)])).Ok();
            Assert.Equal(team.ManagerPosition.Id, Assert.Single(saved.Statuses.Single(s => s.Id == qa.Id).Notify).PositionId);
            (await admin.Api.Put<ProjectSettingsDto>($"api/Projects/{project.Code}/Workflows/{project.Workflow.Id}", new SaveWorkflowRequest(project.Workflow.Name, ToDo,
                [new WorkflowMoveRequest(ToDo, qa.Id, "Review"), new WorkflowMoveRequest(qa.Id, Done, "Approve"), new WorkflowMoveRequest(ToDo, Done, "Close")]))).Ok();

            var key = (await team.Member.Api.Post<TicketCreatedDto>($"api/Projects/{project.Code}/Tickets",
                new CreateTicketRequest(project.Standard, "Checked", null, null, null, null, null))).Ok().Key;
            var review = (await team.Member.Api.Get<TicketDto>($"api/Tickets/{key}")).Ok().Moves.Single(m => m.Name == "Review");
            (await team.Member.Api.Post<TicketDto>($"api/Tickets/{key}/Transitions/{review.TransitionId}")).Ok();
            var moved = Assert.Single(await HeardAsync(team.Manager, key));
            Assert.Equal(("Moved", team.Member.Id), (moved.Kind, moved.ActorId));
            Assert.EndsWith("→ " + qaName, moved.Text);
            Assert.Empty(await HeardAsync(team.Member, key)); // their own move

            // The manager watches it and changes its title: the reporter hears the change, with what changed.
            (await team.Manager.Api.Put<TicketDto>($"api/Tickets/{key}/Watchers", new SetWatchersRequest([team.Manager.Id]))).Ok();
            (await team.Manager.Api.Put<TicketDto>($"api/Tickets/{key}", new SetTicketFieldRequest("title", "Checked twice"))).Ok();
            var changed = Assert.Single(await HeardAsync(team.Member, key));
            Assert.Equal(("Changed", "Title"), (changed.Kind, changed.Text));
            // Given to the member: Assigned is theirs, not a change.
            (await team.Manager.Api.Put<TicketDto>($"api/Tickets/{key}", new SetTicketFieldRequest("owner", team.Member.Id.ToString()))).Ok();
            Assert.Equal(["Assigned", "Changed"], (await HeardAsync(team.Member, key)).Select(n => n.Kind).ToList());
            // The member, the reporter, moves it on: the manager hears it as its watcher.
            var approve = (await team.Member.Api.Get<TicketDto>($"api/Tickets/{key}")).Ok().Moves.Single(m => m.Name == "Approve");
            (await team.Member.Api.Post<TicketDto>($"api/Tickets/{key}/Transitions/{approve.TransitionId}")).Ok();
            Assert.Equal(2, (await HeardAsync(team.Manager, key)).Count(n => n.Kind == "Moved"));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_passive_status_takes_no_ticket_but_its_tickets_may_leave(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Retired");
            var project = await NewProjectAsync(host, team.Department.Id);
            var admin = project.Admin;
            var old = (await admin.Api.Post<SettingsStatusDto>("api/TicketSettings/Statuses", new NewStatusRequest("Zz old " + ApiHost.Unique(), "InProgress"))).Ok();
            (await admin.Api.Put<ProjectSettingsDto>($"api/Projects/{project.Code}/Workflows/{project.Workflow.Id}", new SaveWorkflowRequest(project.Workflow.Name, ToDo,
                [new WorkflowMoveRequest(ToDo, old.Id, "Hold"), new WorkflowMoveRequest(old.Id, Done, "Finish")]))).Ok();
            async Task<string> TicketAsync() => (await team.Member.Api.Post<TicketCreatedDto>($"api/Projects/{project.Code}/Tickets",
                new CreateTicketRequest(project.Standard, "Held " + ApiHost.Unique(), null, null, null, null, null))).Ok().Key;
            var inside = await TicketAsync();
            var waiting = await TicketAsync();
            var hold = (await team.Member.Api.Get<TicketDto>($"api/Tickets/{inside}")).Ok().Moves.Single(m => m.Name == "Hold");
            (await team.Member.Api.Post<TicketDto>($"api/Tickets/{inside}/Transitions/{hold.TransitionId}")).Ok();

            var settings = (await admin.Api.Get<TicketSettingsDto>("api/TicketSettings")).Ok();
            // The start of every workflow cannot be passive.
            (await SaveStatusAsync(admin, settings, ToDo, passive: true)).Refused(HttpStatusCode.BadRequest);
            Assert.True((await SaveStatusAsync(admin, settings, old.Id, passive: true)).Ok().Statuses.Single(s => s.Id == old.Id).IsPassive);

            Assert.DoesNotContain((await team.Member.Api.Get<TicketDto>($"api/Tickets/{waiting}")).Ok().Moves, m => m.Name == "Hold");
            (await team.Member.Api.Post<TicketDto>($"api/Tickets/{waiting}/Transitions/{hold.TransitionId}")).Refused(HttpStatusCode.Conflict);
            var finish = (await team.Member.Api.Get<TicketDto>($"api/Tickets/{inside}")).Ok().Moves.Single(m => m.Name == "Finish");
            Assert.Equal("Done", (await team.Member.Api.Post<TicketDto>($"api/Tickets/{inside}/Transitions/{finish.TransitionId}")).Ok().Category);

            // Kept where it is, but not added anew nor made a start.
            var other = (await admin.Api.Get<ProjectSettingsDto>($"api/Projects/{project.Code}/Settings")).Ok().Workflows.First();
            Assert.True((await admin.Api.Get<ProjectSettingsDto>($"api/Projects/{project.Code}/Settings")).Ok().Statuses.Single(s => s.Id == old.Id).IsPassive);
            (await admin.Api.Put<ProjectSettingsDto>($"api/Projects/{project.Code}/Workflows/{other.Id}", new SaveWorkflowRequest(other.Name, old.Id,
                [new WorkflowMoveRequest(old.Id, Done, "Finish")]))).Refused(HttpStatusCode.BadRequest);
            (await admin.Api.Put<ProjectSettingsDto>($"api/Projects/{project.Code}/Workflows/{other.Id}", new SaveWorkflowRequest(other.Name, ToDo,
                [new WorkflowMoveRequest(ToDo, old.Id, "Hold"), new WorkflowMoveRequest(old.Id, Done, "Finish"), new WorkflowMoveRequest(ToDo, Done, "Close")]))).Ok();
            var fresh = (await admin.Api.Post<SettingsStatusDto>("api/TicketSettings/Statuses", new NewStatusRequest("Zz new " + ApiHost.Unique(), "InProgress"))).Ok();
            var again = (await admin.Api.Get<TicketSettingsDto>("api/TicketSettings")).Ok();
            (await SaveStatusAsync(admin, again, fresh.Id, passive: true)).Ok();
            (await admin.Api.Put<ProjectSettingsDto>($"api/Projects/{project.Code}/Workflows/{other.Id}", new SaveWorkflowRequest(other.Name, ToDo,
                [new WorkflowMoveRequest(ToDo, fresh.Id, "Park")]))).Refused(HttpStatusCode.BadRequest);
        }
    }
}
