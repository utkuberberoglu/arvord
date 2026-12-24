using App.Application.Features.Projects;
using App.Testing;
using System.Net;

namespace App.Tests.Features.WorkTracking
{
    /// <summary>
    /// The two project kinds (2026-11-06, the work tracking plan's P1b; BackEnd/CLAUDE.md "Ticket tracking"): a shared-setup project
    /// uses a company setup as it is - its types, workflows and fields - and its own settings do not change them; a change of
    /// the company setup reaches every project that shares it; a type leaves a shared setup only when no ticket of it is in
    /// the projects sharing it; an independent project (every project made so far) keeps its own setup.
    /// </summary>
    public sealed class ProjectKindTests
    {
        private static readonly Guid SoftwareWorkflow = Guid.Parse("4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f10");
        private static readonly Guid SimpleWorkflow = Guid.Parse("4f6b2a10-8c3d-4e5f-9a71-0b2c3d4e5f11");

        // A company setup of its own for the test: the company's "Task" type, following the simple workflow.
        private static async Task<(SetupSettingDto Setup, Guid Task)> NewSetupAsync(Person admin)
        {
            var settings = (await admin.Api.Get<TicketSettingsDto>("api/TicketSettings")).Ok();
            var task = settings.Types.First(t => t.Name == "Task").Id;
            var name = "Setup " + ApiHost.Unique()[..6];
            var saved = (await admin.Api.Put<TicketSettingsDto>("api/TicketSettings/Setups", new SaveSetupsRequest(
                [.. settings.Setups.Select(Keep), new SetupRequest(null, name, null, [new SetupTypeRequest(task, SimpleWorkflow)], null)]))).Ok();
            return (saved.Setups.Single(s => s.Name == name), task);
        }

        private static SetupRequest Keep(SetupSettingDto s) =>
            new(s.Id, s.Name, s.Description, s.Types.Select(t => new SetupTypeRequest(t.TypeId, t.WorkflowId)).ToList(),
                s.Fields.Select(f => new SetupFieldRequest(f.TypeId, f.FieldId, f.Required)).ToList());

        private static async Task<string> SharingAsync(Person admin, Guid setupId)
        {
            var code = "S" + ApiHost.Unique().ToUpperInvariant()[..5].Replace("-", "");
            return (await admin.Api.Post<ProjectCreatedDto>("api/Projects",
                new CreateProjectRequest("Shared " + code, code, admin.Id, null, null, null, SetupId: setupId))).Ok().Code;
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_shared_setup_project_uses_the_company_setup_and_does_not_change_it_itself(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var (setup, task) = await NewSetupAsync(admin);
            var code = await SharingAsync(admin, setup.Id);
            var board = (await admin.Api.Get<BoardDto>($"api/Projects/{code}/Board")).Ok();
            Assert.Equal(3, board.Columns.Count); // the simple workflow's statuses
            (await admin.Api.Post<TicketCreatedDto>($"api/Projects/{code}/Tickets", new CreateTicketRequest(task, "Shared work", null, null, null, null, null))).Ok();
            Assert.Equal(HttpStatusCode.Conflict, (await admin.Api.Put<ProjectSettingsDto>($"api/Projects/{code}/Types", new SaveProjectTypesRequest([task]))).Status);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_change_of_a_company_setup_reaches_every_project_sharing_it(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var (setup, task) = await NewSetupAsync(admin);
            var first = await SharingAsync(admin, setup.Id);
            var second = await SharingAsync(admin, setup.Id);
            var a = (await admin.Api.Post<TicketCreatedDto>($"api/Projects/{first}/Tickets", new CreateTicketRequest(task, "One", null, null, null, null, null))).Ok();
            var b = (await admin.Api.Post<TicketCreatedDto>($"api/Projects/{second}/Tickets", new CreateTicketRequest(task, "Two", null, null, null, null, null))).Ok();
            Assert.DoesNotContain((await admin.Api.Get<TicketDto>($"api/Tickets/{a.Key}")).Ok().Moves, m => m.Name == "In Review");

            // The setup's Task now follows the software workflow (In Review in it): both projects' tickets may go there.
            var settings = (await admin.Api.Get<TicketSettingsDto>("api/TicketSettings")).Ok();
            var changed = settings.Setups.Select(s => s.Id == setup.Id
                ? new SetupRequest(s.Id, s.Name, s.Description, [new SetupTypeRequest(task, SoftwareWorkflow)], null) : Keep(s)).ToList();
            (await admin.Api.Put<TicketSettingsDto>("api/TicketSettings/Setups", new SaveSetupsRequest(changed))).Ok();
            Assert.Contains((await admin.Api.Get<TicketDto>($"api/Tickets/{a.Key}")).Ok().Moves, m => m.Name == "In Review");
            Assert.Contains((await admin.Api.Get<TicketDto>($"api/Tickets/{b.Key}")).Ok().Moves, m => m.Name == "In Review");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_type_leaves_a_shared_setup_only_when_no_ticket_of_it_is_in_the_way(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var settings = (await admin.Api.Get<TicketSettingsDto>("api/TicketSettings")).Ok();
            var bug = settings.Types.First(t => t.Name == "Bug").Id;
            var (setup, task) = await NewSetupAsync(admin);
            // The setup gets Bug too; a project sharing it has a Task ticket.
            var withBug = (await admin.Api.Put<TicketSettingsDto>("api/TicketSettings/Setups", new SaveSetupsRequest(settings.Setups.Select(Keep)
                .Append(new SetupRequest(setup.Id, setup.Name, null, [new(task, SimpleWorkflow), new(bug, SimpleWorkflow)], null)).ToList()))).Ok();
            var code = await SharingAsync(admin, setup.Id);
            (await admin.Api.Post<TicketCreatedDto>($"api/Projects/{code}/Tickets", new CreateTicketRequest(task, "In the way", null, null, null, null, null))).Ok();
            var now = withBug.Setups;
            // Bug (no ticket) may leave; Task (one ticket) may not, and the setup shared by a project stays.
            (await admin.Api.Put<TicketSettingsDto>("api/TicketSettings/Setups", new SaveSetupsRequest(now.Select(s => s.Id == setup.Id
                ? new SetupRequest(s.Id, s.Name, null, [new(task, SimpleWorkflow)], null) : Keep(s)).ToList()))).Ok();
            Assert.False((await admin.Api.Put<TicketSettingsDto>("api/TicketSettings/Setups", new SaveSetupsRequest(now.Select(s => s.Id == setup.Id
                ? new SetupRequest(s.Id, s.Name, null, [new(bug, SimpleWorkflow)], null) : Keep(s)).ToList()))).IsSuccess, "a type with tickets stays");
            Assert.False((await admin.Api.Put<TicketSettingsDto>("api/TicketSettings/Setups",
                new SaveSetupsRequest(now.Where(s => s.Id != setup.Id).Select(Keep).ToList()))).IsSuccess, "a shared setup stays");
        }
    }
}
