using App.Application.Contracts.Persistence;
using App.Application.Features.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Repositories;
using Microsoft.EntityFrameworkCore;

namespace App.Persistence.Auth
{
    /// <summary>
    /// The first administrator (IFirstAdministrator; the setup page, owner's decision 2026-12-10 - until then
    /// Setup:AdminEmail / AdminFirstName / AdminLastName in appsettings.json at start). An administrator is the person in
    /// the position the 'admin' rule names. While nobody sits there, the person typed on the setup page is placed there with
    /// their password: made if missing, brought back if removed, moved from another position. The Administrator position is
    /// made when there is none (in the root department if there is one) and given the rule. Later administrators come from
    /// the Organization screen.
    /// </summary>
    public sealed class FirstAdministratorStore(AppDbContext db, IAppLocks locks) : IFirstAdministrator
    {
        private const string LockKey = "first-administrator";

        public async Task<bool> NeededAsync() => !await HasAdministratorAsync(await AdminRuleAsync());

        public async Task<Guid?> PlaceAsync(NewAdministrator administrator)
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            await locks.TakeAsync(LockKey); // two setup pages at once: the second finds the first's administrator
            var admin = await AdminRuleAsync();
            if (await HasAdministratorAsync(admin))
                return null;

            var user = await db.Users.FirstOrDefaultAsync(u => u.Email == administrator.Email);
            if (user is null)
            {
                // The person's number comes from Actors.
                var id = Guid.NewGuid();
                db.Actors.Add(new Actor { Id = id, Actortype = ActorType.User });
                user = new User { Id = id, Email = administrator.Email, Firstname = administrator.FirstName, Lastname = administrator.LastName };
                db.Users.Add(user);
            }
            else
            {
                user.Isdeleted = false;
                user.Firstname = administrator.FirstName;
                user.Lastname = administrator.LastName;
            }
            user.Passwordhash = administrator.PasswordHash;
            user.Securitystamp = administrator.SecurityStamp;

            var position = await AdministratorPositionAsync(admin);
            if (position is null)
            {
                var root = await db.Departments.Where(d => d.Isroot && !d.Isdeleted).Select(d => (Guid?)d.Id).FirstOrDefaultAsync();
                var made = new Position { Id = Guid.NewGuid(), Name = "Administrator", Departmentid = root };
                db.Positions.Add(made);
                if (admin.Assignmentid is null)
                {
                    var assignment = new Assignment { Id = Guid.NewGuid() };
                    db.Assignments.Add(assignment);
                    admin.Assignmentid = assignment.Id;
                }
                db.Assignees.Add(new Assignee { Id = Guid.NewGuid(), Assignmentid = admin.Assignmentid.Value, Assigneetype = "Position", Positionid = made.Id });
                position = made.Id;
            }
            user.Positionid = position;
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return user.Id;
        }

        private async Task<Permission> AdminRuleAsync() =>
            await db.Permissions.FirstOrDefaultAsync(p => p.Code == "admin" && p.Templateworkflowid == null && p.Projectid == null)
            ?? throw new InvalidOperationException("The permission rule 'admin' is missing from the database.");

        private async Task<bool> HasAdministratorAsync(Permission admin) =>
            await AdministratorPositionAsync(admin) is Guid seat && await db.Users.AnyAsync(u => u.Positionid == seat && !u.Isdeleted);

        // The position the 'admin' rule names (a position that is not deleted, not left out); none when there is none.
        private Task<Guid?> AdministratorPositionAsync(Permission admin) =>
            admin.Assignmentid is Guid assignment
                ? (from a in db.Assignees
                   where a.Assignmentid == assignment && a.Assigneetype == "Position" && !a.Isexcluded
                   join p in db.Positions on a.Positionid equals p.Id
                   where !p.Isdeleted
                   orderby a.Createdat
                   select (Guid?)p.Id).FirstOrDefaultAsync()
                : Task.FromResult<Guid?>(null);
    }
}
