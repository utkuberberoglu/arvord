using App.Application.Features.Access;
using App.Application.Features.Designer;
using App.Testing;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.Organization
{
    /// <summary>
    /// Permissions (BackEnd/CLAUDE.md "Permission model"): a rule starts from nobody - whoever is on its list, plus
    /// administrators always; a process's own rule replaces the general one for it; a person, position or department
    /// allowed, and denial always wins; a department does not pass to its sub-departments, a department tree does; the
    /// process's rule also decides who reads its versions.
    /// Each test gives its own process its own rule, so the company's general rule stays as it is for the other tests.
    /// </summary>
    public sealed class PermissionTests
    {
        private const string Design = PermissionCodes.WorkflowDesign;

        private static async Task<ProcessDesign> ProcessWithItsOwnRuleAsync(ApiHost host)
        {
            var admin = await host.Admin();
            var process = await ProcessDesign.CreateAsync(admin, "Rules");
            (await admin.Api.Post<JsonElement>("api/Permissions/Rule/Own", new RuleKey(Design, process.Id))).Ok();
            return process;
        }

        private static async Task Name(ApiHost host, ProcessDesign process, string level, Guid id, bool allow) =>
            (await (await host.Admin()).Api.Put<JsonElement>("api/Permissions/Rule/Exceptions",
                new SetRuleExceptionRequest(Design, process.Id, level, id, allow))).Ok();

        private static async Task<HttpStatusCode> OpensDesignerAsync(Person person, ProcessDesign process) =>
            (await person.Api.Get<DesignDto>($"api/Design/Processes/{process.Id}")).Status;

        [Theory, ClassData(typeof(Engines))]
        public async Task A_process_rule_lets_in_only_its_list_and_the_administrators(string engine)
        {
            var host = await Hosts.For(engine);
            var process = await ProcessWithItsOwnRuleAsync(host);
            var team = await host.NewTeamAsync("Designers");
            var outsider = await host.NewPersonAsync(null);
            Assert.Equal(HttpStatusCode.Forbidden, await OpensDesignerAsync(team.Member, process)); // a new rule starts from nobody

            await Name(host, process, "Department", team.Department.Id, allow: true);
            Assert.Equal(HttpStatusCode.OK, await OpensDesignerAsync(team.Member, process));
            Assert.Equal(HttpStatusCode.OK, await OpensDesignerAsync(team.Manager, process));
            Assert.Equal(HttpStatusCode.Forbidden, await OpensDesignerAsync(outsider, process));
            Assert.Equal(HttpStatusCode.OK, await OpensDesignerAsync(await host.Admin(), process));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Denying_a_person_wins_over_their_allowed_department(string engine)
        {
            var host = await Hosts.For(engine);
            var process = await ProcessWithItsOwnRuleAsync(host);
            var team = await host.NewTeamAsync("Designers");
            await Name(host, process, "Department", team.Department.Id, allow: true);
            await Name(host, process, "User", team.Member.Id, allow: false);

            Assert.Equal(HttpStatusCode.Forbidden, await OpensDesignerAsync(team.Member, process));
            Assert.Equal(HttpStatusCode.OK, await OpensDesignerAsync(team.Manager, process));
            var check = (await (await host.Admin()).Api.Get<PermissionCheckDto>(
                $"api/Permissions/Check?userId={team.Member.Id}&code={Design}&process={process.Id}")).Ok();
            Assert.False(check.Allowed);
            Assert.False(string.IsNullOrWhiteSpace(check.Reason), "Check a person says why");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Denying_a_position_wins_over_an_allowed_person(string engine)
        {
            var host = await Hosts.For(engine);
            var process = await ProcessWithItsOwnRuleAsync(host);
            var team = await host.NewTeamAsync("Designers");
            await Name(host, process, "User", team.Member.Id, allow: true);
            await Name(host, process, "Position", team.MemberPosition.Id, allow: false);
            Assert.Equal(HttpStatusCode.Forbidden, await OpensDesignerAsync(team.Member, process));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_department_does_not_pass_to_its_sub_departments_but_a_department_tree_does(string engine)
        {
            var host = await Hosts.For(engine);
            var process = await ProcessWithItsOwnRuleAsync(host);
            var top = await host.NewDepartmentAsync("Engineering");
            var sub = await host.NewDepartmentAsync("Platform", top.Id);
            var inSub = await host.NewPersonAsync((await host.NewPositionAsync("Platform engineer", sub.Id)).Id);

            await Name(host, process, "Department", top.Id, allow: true);
            Assert.Equal(HttpStatusCode.Forbidden, await OpensDesignerAsync(inSub, process));
            await Name(host, process, "DepartmentTree", top.Id, allow: true);
            Assert.Equal(HttpStatusCode.OK, await OpensDesignerAsync(inSub, process));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_process_rule_decides_who_reads_its_versions_too(string engine)
        {
            var host = await Hosts.For(engine);
            var process = await ProcessWithItsOwnRuleAsync(host);
            var team = await host.NewTeamAsync("Designers");
            await Name(host, process, "Department", team.Department.Id, allow: true);
            await Name(host, process, "User", team.Member.Id, allow: false);

            (await team.Manager.Api.Get<JsonElement>($"api/Versions/Process/{process.Id}")).Ok();
            (await team.Member.Api.Get<JsonElement>($"api/Versions/Process/{process.Id}")).Refused(HttpStatusCode.Forbidden);
            (await (await host.NewPersonAsync(null)).Api.Get<JsonElement>($"api/Versions/Process/{process.Id}")).Refused(HttpStatusCode.Forbidden);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Nobody_but_an_administrator_creates_processes_while_the_general_rule_names_nobody(string engine)
        {
            var host = await Hosts.For(engine);
            var person = await host.NewPersonAsync(null);
            (await person.Api.Post<DesignDto>("api/Design/Processes", new SaveProcessRequest("Not mine " + ApiHost.Unique()))).Refused(HttpStatusCode.Forbidden);
            (await (await host.Admin()).Api.Post<DesignDto>("api/Design/Processes", new SaveProcessRequest("Mine " + ApiHost.Unique()))).Ok();
        }
    }
}
