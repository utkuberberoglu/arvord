using App.Domain.Entities;
using App.Repositories;
using Microsoft.Extensions.Logging;

namespace App.Persistence.Settings
{
    /// <summary>
    /// The company's settings row is made at start when it is missing (2026-12-06), in English; Administration → Company settings
    /// changes it. Every screen reads the language from it (MeDto.Language, and before signing in api/CompanySettings/Language).
    /// </summary>
    public static class CompanySettingsSetup
    {
        public static void Ensure(AppDbContext db, ILogger logger)
        {
            if (db.CompanySettings.Any(s => s.Id == CompanySetting.CompanyId))
                return;
            db.CompanySettings.Add(new CompanySetting { Id = CompanySetting.CompanyId, Language = Languages.English });
            db.SaveChanges();
            logger.LogInformation("Company settings: made, in English (Administration → Company settings changes the language).");
        }
    }
}
