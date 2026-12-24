using App.Application.Features.Settings;
using App.Application.Texts;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// Every request's sentences in the company's language (2026-12-06): Text.Language is set from the company's settings before the
    /// request runs (the language is read from the database at most every half minute, CompanyLanguageCache). After the pages and
    /// static files, which need none.
    /// </summary>
    public static class CompanyLanguageExtensions
    {
        /// <summary>
        /// The company's language for a background job (a timer's or a schedule's problem, the assistant's "not available" answer, the
        /// notifications a timer's step sends): its loop writes <c>Text.Language = await scopes.CompanyLanguageAsync();</c> before each
        /// round or item. The loop sets it itself: an AsyncLocal set inside an awaited method does not come back to its caller.
        /// </summary>
        public static async Task<string> CompanyLanguageAsync(this IServiceScopeFactory scopes)
        {
            using var scope = scopes.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<ICompanySettingsService>().LanguageAsync();
        }

        public static WebApplication UseCompanyLanguage(this WebApplication app)
        {
            app.Use(async (context, next) =>
            {
                Text.Language = await context.RequestServices.GetRequiredService<ICompanySettingsService>().LanguageAsync();
                await next();
            });
            return app;
        }
    }
}
