using App.Application.Features.Organization;
using App.Application.Features.Organization.Dto;
using App.Application.Features.Users.Update;
using App.Testing;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.Organization
{
    /// <summary>
    /// The organization (db/README.md "Departments and positions", BackEnd/CLAUDE.md, FrontEnd/CLAUDE.md "Organization
    /// screen"): names unique among the rows not deleted, whatever their case (the collation), and a deleted name free again;
    /// one root, a department without a parent waits outside the chart; no department under itself; a person's department
    /// comes from their position; only an administrator opens it; admin = the person in the Administrator position; the
    /// organization tables' own endpoints (api/Users, Positions, Departments) delete as the screen does.
    /// </summary>
    public sealed class OrganizationTests
    {
        [Theory, ClassData(typeof(Engines))]
        public async Task A_department_name_is_unique_whatever_its_case(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var name = "Finance " + ApiHost.Unique();
            (await admin.Api.Post<OrganizationDto>("api/Organization/Departments", new SaveDepartmentRequest(name, await host.RootDepartmentAsync(), null))).Ok();
            var again = await admin.Api.Post<OrganizationDto>("api/Organization/Departments", new SaveDepartmentRequest(name.ToUpperInvariant(), await host.RootDepartmentAsync(), null));
            Assert.Equal(HttpStatusCode.BadRequest, again.Status);
            Assert.NotEmpty(again.Errors);
            var org = (await admin.Api.Get<OrganizationDto>("api/Organization")).Ok();
            Assert.Single(org.Departments, d => !d.IsDeleted && string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_position_name_is_unique_whatever_its_case(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var department = await host.NewDepartmentAsync("Sales");
            var name = "Account manager " + ApiHost.Unique();
            (await admin.Api.Post<OrganizationDto>("api/Organization/Positions", new SavePositionRequest(name, department.Id, null))).Ok();
            var again = await admin.Api.Post<OrganizationDto>("api/Organization/Positions", new SavePositionRequest(name.ToLowerInvariant(), department.Id, null));
            Assert.Equal(HttpStatusCode.BadRequest, again.Status);
            Assert.NotEmpty(again.Errors);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_name_of_a_deleted_department_can_be_used_again(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var first = await host.NewDepartmentAsync("Archive");
            (await admin.Api.Delete<OrganizationDto>($"api/Organization/Departments/{first.Id}")).Ok();
            var org = (await admin.Api.Post<OrganizationDto>("api/Organization/Departments",
                new SaveDepartmentRequest(first.Name, await host.RootDepartmentAsync(), null))).Ok();
            Assert.Single(org.Departments, d => !d.IsDeleted && d.Name == first.Name);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_department_made_without_a_parent_waits_outside_the_chart(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            await host.RootDepartmentAsync();
            var name = "Loose " + ApiHost.Unique();
            var org = (await admin.Api.Post<OrganizationDto>("api/Organization/Departments", new SaveDepartmentRequest(name, null, null))).Ok();
            var loose = org.Departments.Single(d => d.Name == name);
            Assert.False(loose.IsRoot, "there is one root");
            Assert.False(loose.InChart, "without a parent it is not in the chart");
            Assert.Single(org.Departments, d => d.IsRoot && !d.IsDeleted);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_department_cannot_go_under_itself_or_one_of_its_own(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var top = await host.NewDepartmentAsync("Operations");
            var below = await host.NewDepartmentAsync("Logistics", top.Id);
            Assert.False((await admin.Api.Put<OrganizationDto>($"api/Organization/Departments/{top.Id}",
                new SaveDepartmentRequest(top.Name, below.Id, null))).IsSuccess, "not under its own sub-department");
            Assert.False((await admin.Api.Put<OrganizationDto>($"api/Organization/Departments/{top.Id}",
                new SaveDepartmentRequest(top.Name, top.Id, null))).IsSuccess, "not under itself");
            var org = (await admin.Api.Get<OrganizationDto>("api/Organization")).Ok();
            Assert.Equal(await host.RootDepartmentAsync(), org.Departments.Single(d => d.Id == top.Id).ParentDepartmentId);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_persons_department_comes_from_their_position(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Quality");
            var me = (await team.Member.Api.Get<JsonElement>("api/Me")).Ok();
            Assert.Equal(team.Department.Name, me.GetProperty("departmentName").GetString());
            Assert.Equal(team.MemberPosition.Name, me.GetProperty("positionName").GetString());
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Only_an_administrator_opens_the_administration_pages(string engine)
        {
            var host = await Hosts.For(engine);
            var person = await host.NewPersonAsync(null);
            foreach (var path in new[] { "api/Organization", "api/ProcessMonitor", "api/Audit", "api/SignIns", "api/Permissions", "api/TicketSettings" })
                (await person.Api.Get<JsonElement>(path)).Refused(HttpStatusCode.Forbidden);
            var admin = await host.Admin();
            foreach (var path in new[] { "api/Organization", "api/ProcessMonitor", "api/Audit", "api/SignIns", "api/Permissions", "api/TicketSettings" })
                (await admin.Api.Get<JsonElement>(path)).Ok();
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_person_put_in_the_administrator_position_is_an_administrator_and_stops_being_one_when_moved_out(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var team = await host.NewTeamAsync("Board");
            var org = (await admin.Api.Get<OrganizationDto>("api/Organization")).Ok();
            var administrator = org.Positions.Single(p => p.IsAdministrator && !p.IsDeleted);

            org = (await admin.Api.Put<OrganizationDto>($"api/Organization/Users/{team.Member.Id}/Position", new MoveUserRequest(administrator.Id))).Ok();
            Assert.True(org.Users.Single(u => u.Id == team.Member.Id).IsAdmin);
            (await team.Member.Api.Get<JsonElement>("api/Organization")).Ok();

            org = (await admin.Api.Put<OrganizationDto>($"api/Organization/Users/{team.Member.Id}/Position", new MoveUserRequest(team.MemberPosition.Id))).Ok();
            Assert.False(org.Users.Single(u => u.Id == team.Member.Id).IsAdmin);
            (await team.Member.Api.Get<JsonElement>("api/Organization")).Refused(HttpStatusCode.Forbidden);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_organization_tables_own_endpoints_delete_as_the_organization_screen_does(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var assignee = await host.NewPersonAsync(null, "Assignee");
            var leaving = await host.NewPersonAsync(null, "Leaving");
            await (await (await ProcessDesign.CreateAsync(admin, "Needs someone")).AddActionAsync("Start", "Send"))
                .AddPathToNewStepAsync("Start", "Send", "Review", Who.Person(assignee.Id));

            // A person a step is assigned to stays, as on the Organization screen.
            Assert.False((await admin.Api.Delete<JsonElement>($"api/Users/{assignee.Id}")).IsSuccess, "the assignee of a step stays");
            // Anyone else is deleted the screen's way: kept, marked deleted.
            Assert.Equal(HttpStatusCode.NoContent, (await admin.Api.Delete<JsonElement>($"api/Users/{leaving.Id}")).Status);
            var org = (await admin.Api.Get<OrganizationDto>("api/Organization")).Ok();
            Assert.False(org.Users.Single(u => u.Id == assignee.Id).IsDeleted);
            Assert.True(org.Users.Single(u => u.Id == leaving.Id).IsDeleted);
        }
    }

    /// <summary>
    /// Always at least one administrator (BackEnd/CLAUDE.md "Always at least one admin", AdminGuard): the last one can
    /// neither leave the Administrator position nor be deleted, and the position itself stays - through the organization
    /// tables' own endpoints too. On hosts of its own: if the product let the last administrator go, the shared hosts
    /// would lose theirs.
    /// </summary>
    public sealed class LastAdministratorTests(PrivateHosts hosts) : IClassFixture<PrivateHosts>
    {
        [Theory, ClassData(typeof(Engines))]
        public async Task The_last_administrator_cannot_leave_be_deleted_or_lose_the_position(string engine)
        {
            var host = await hosts.For(engine);
            var admin = await host.Admin();
            var other = await host.NewPositionAsync("Clerk", await host.RootDepartmentAsync());
            var org = (await admin.Api.Get<OrganizationDto>("api/Organization")).Ok();
            var administrator = org.Positions.Single(p => p.IsAdministrator && !p.IsDeleted);

            Assert.False((await admin.Api.Put<OrganizationDto>($"api/Organization/Users/{admin.Id}/Position", new MoveUserRequest(other.Id))).IsSuccess,
                "the last administrator cannot move out");
            Assert.False((await admin.Api.Delete<OrganizationDto>($"api/Organization/Users/{admin.Id}")).IsSuccess,
                "the last administrator cannot be deleted");
            Assert.False((await admin.Api.Delete<OrganizationDto>($"api/Organization/Positions/{administrator.Id}")).IsSuccess,
                "the Administrator position cannot be deleted");

            org = (await admin.Api.Get<OrganizationDto>("api/Organization")).Ok();
            Assert.True(org.Users.Single(u => u.Id == admin.Id).IsAdmin, "still the administrator");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_organization_tables_own_endpoints_keep_the_last_administrator_too(string engine)
        {
            var host = await hosts.For(engine);
            var admin = await host.Admin();
            var other = await host.NewPositionAsync("Clerk", await host.RootDepartmentAsync());
            var org = (await admin.Api.Get<OrganizationDto>("api/Organization")).Ok();
            var administrator = org.Positions.Single(p => p.IsAdministrator && !p.IsDeleted);
            var me = org.Users.Single(u => u.Id == admin.Id);

            Assert.False((await admin.Api.Put<JsonElement>($"api/Users/{admin.Id}",
                new UpdateUserRequest(me.Email, me.FirstName, me.LastName, other.Id, false, DateTime.UtcNow, DateTime.UtcNow))).IsSuccess,
                "the last administrator cannot move out");
            Assert.False((await admin.Api.Put<JsonElement>($"api/Users/{admin.Id}",
                new UpdateUserRequest(me.Email, me.FirstName, me.LastName, administrator.Id, true, DateTime.UtcNow, DateTime.UtcNow))).IsSuccess,
                "the last administrator cannot be deleted by a change");
            Assert.False((await admin.Api.Delete<JsonElement>($"api/Users/{admin.Id}")).IsSuccess, "the last administrator cannot be deleted");
            Assert.False((await admin.Api.Delete<JsonElement>($"api/Positions/{administrator.Id}")).IsSuccess, "the Administrator position cannot be deleted");

            org = (await admin.Api.Get<OrganizationDto>("api/Organization")).Ok();
            Assert.True(org.Users.Single(u => u.Id == admin.Id).IsAdmin, "still the administrator");
            Assert.False(org.Positions.Single(p => p.Id == administrator.Id).IsDeleted);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task With_a_second_administrator_the_first_may_leave(string engine)
        {
            var host = await hosts.For(engine);
            var admin = await host.Admin();
            var clerk = await host.NewPositionAsync("Clerk", await host.RootDepartmentAsync()); // the chart first, as on a new installation
            var org = (await admin.Api.Get<OrganizationDto>("api/Organization")).Ok();
            var administrator = org.Positions.Single(p => p.IsAdministrator && !p.IsDeleted);
            var second = await host.NewPersonAsync(administrator.Id, "Deputy");

            org = (await second.Api.Put<OrganizationDto>($"api/Organization/Users/{second.Id}/Position", new MoveUserRequest(clerk.Id))).Ok();
            Assert.False(org.Users.Single(u => u.Id == second.Id).IsAdmin);
            Assert.True(org.Users.Single(u => u.Id == admin.Id).IsAdmin);
        }
    }

    /// <summary>
    /// A new installation (BackEnd/CLAUDE.md "Permission model": the first start opens the Administrator position and puts it
    /// under the root department, or the first root department made takes it in). On hosts of its own: the shared hosts'
    /// root is made by whichever test comes first.
    /// </summary>
    public sealed class NewInstallationTests(PrivateHosts hosts) : IClassFixture<PrivateHosts>
    {
        [Theory, ClassData(typeof(Engines))]
        public async Task The_first_root_department_takes_in_the_Administrator_position(string engine)
        {
            var host = await hosts.For(engine);
            var admin = await host.Admin();
            var org = (await admin.Api.Get<OrganizationDto>("api/Organization")).Ok();
            Assert.DoesNotContain(org.Departments, d => d.IsRoot && !d.IsDeleted);
            Assert.False(org.Positions.Single(p => p.IsAdministrator && !p.IsDeleted).InChart, "no chart yet: the position waits outside it");

            org = (await admin.Api.Post<OrganizationDto>("api/Organization/Departments", new SaveDepartmentRequest("Company " + ApiHost.Unique(), null, null))).Ok();
            var root = org.Departments.Single(d => d.IsRoot && !d.IsDeleted);
            var administrator = org.Positions.Single(p => p.IsAdministrator && !p.IsDeleted);
            Assert.True(administrator.InChart);
            Assert.Equal(root.Id, administrator.DepartmentId);

            // So the administrator can name a second one at once, by moving a person into the position.
            var deputy = await host.NewPersonAsync(administrator.Id, "Deputy");
            org = (await admin.Api.Get<OrganizationDto>("api/Organization")).Ok();
            Assert.True(org.Users.Single(u => u.Id == deputy.Id).IsAdmin);
        }
    }
}
