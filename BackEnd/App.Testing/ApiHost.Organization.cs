using App.Application.Features.Auth;
using App.Application.Features.Organization;
using App.Application.Features.Organization.Dto;

namespace App.Testing
{
    /// <summary>A small team of a test's own: a department in the chart, its manager's position and a member's under it.</summary>
    public sealed record Team(OrgDepartmentDto Department, OrgPositionDto ManagerPosition, OrgPositionDto MemberPosition, Person Manager, Person Member);

    public sealed partial class ApiHost
    {
        private readonly SemaphoreSlim rootLock = new(1, 1);
        private Guid? root;

        /// <summary>A short mark that makes a test's names its own (tests share the host's database).</summary>
        public static string Unique() => Guid.NewGuid().ToString("N")[..6];

        /// <summary>
        /// The chart's root department (the first department made becomes it, and takes in the Administrator position the
        /// first start made): made once per host.
        /// </summary>
        public async Task<Guid> RootDepartmentAsync()
        {
            await rootLock.WaitAsync();
            try
            {
                if (root is null)
                {
                    var admin = await Admin();
                    var org = (await admin.Api.Get<OrganizationDto>("api/Organization")).Ok();
                    root = org.Departments.FirstOrDefault(d => d.IsRoot && !d.IsDeleted)?.Id
                        ?? (await admin.Api.Post<OrganizationDto>("api/Organization/Departments", new SaveDepartmentRequest("Company", null, null)))
                            .Ok().Departments.Single(d => d.IsRoot).Id;
                }
                return root.Value;
            }
            finally
            {
                rootLock.Release();
            }
        }

        /// <summary>A department under the given one (the root when none), named name + a unique mark.</summary>
        public async Task<OrgDepartmentDto> NewDepartmentAsync(string name, Guid? parent = null)
        {
            var full = $"{name} {Unique()}";
            var org = (await (await Admin()).Api.Post<OrganizationDto>("api/Organization/Departments",
                new SaveDepartmentRequest(full, parent ?? await RootDepartmentAsync(), null))).Ok();
            return org.Departments.Single(d => d.Name == full && !d.IsDeleted);
        }

        public async Task<OrgPositionDto> NewPositionAsync(string name, Guid departmentId, Guid? reportsTo = null)
        {
            var full = $"{name} {Unique()}";
            var org = (await (await Admin()).Api.Post<OrganizationDto>("api/Organization/Positions",
                new SavePositionRequest(full, departmentId, reportsTo))).Ok();
            return org.Positions.Single(p => p.Name == full && !p.IsDeleted);
        }

        /// <summary>A new person in the position (or none), with an e-mail of their own, who has opened their link and signed in.</summary>
        public async Task<Person> NewPersonAsync(Guid? positionId, string firstName = "Test")
        {
            var mark = Unique();
            var email = $"{firstName.ToLowerInvariant()}.{mark}@arvord.test";
            var admin = await Admin();
            var org = (await admin.Api.Post<OrganizationDto>("api/Organization/Users",
                new SaveUserRequest(firstName, "Person " + mark, email, positionId))).Ok();
            var user = org.Users.Single(u => u.Email == email);
            var link = (await admin.Api.Post<PasswordLinkDto>($"api/SignIns/People/{user.Id}/Link")).Ok();
            return await TakeLinkAsync(link.Link, email);
        }

        /// <summary>A department with a manager and a member reporting to them, both signed in.</summary>
        public async Task<Team> NewTeamAsync(string label = "Team")
        {
            var department = await NewDepartmentAsync(label);
            var managerPosition = await NewPositionAsync($"{label} manager", department.Id);
            var memberPosition = await NewPositionAsync($"{label} member", department.Id, managerPosition.Id);
            var manager = await NewPersonAsync(managerPosition.Id, "Manager");
            var member = await NewPersonAsync(memberPosition.Id, "Member");
            return new Team(department, managerPosition, memberPosition, manager, member);
        }
    }
}
