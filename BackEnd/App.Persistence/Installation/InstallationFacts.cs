using App.Application.Features.Installation;
using App.Persistence.Engines;
using App.Repositories;
using Microsoft.EntityFrameworkCore;

namespace App.Persistence.Installation
{
    /// <summary>What the installation report takes from the database (IInstallationFacts): the database product and two counts.</summary>
    public sealed class InstallationFacts(AppDbContext db, DatabaseEngine engine) : IInstallationFacts
    {
        public string Database => engine.Name;

        public async Task<(int People, int WithPassword)> CountPeopleAsync() =>
            (await db.Users.CountAsync(u => !u.Isdeleted),
             await db.Users.CountAsync(u => !u.Isdeleted && u.Passwordhash != null));
    }
}
