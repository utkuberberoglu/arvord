using App.Application.Features.Access;
using App.Application.Features.Settings;
using App.Testing;
using System.Net;

namespace App.Tests.Features.Settings
{
    /// <summary>
    /// The company's language is every test's: while a test has it in Turkish, the server's sentences other tests compare are Turkish
    /// too - so its tests run alone, after the others.
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class CompanyLanguageCollection
    {
        public const string Name = "Company language";
    }

    /// <summary>
    /// Administration → Company settings (2026-12-06; owner: the language is chosen in the administration and everybody uses it): the
    /// company's one settings row is made at start in English; only an administrator sees and changes it, to one of the languages
    /// there are; everybody's menu answer carries it (MeDto.Language), and the pages before signing in ask it without a session. The
    /// language is the company's one: the test puts English back.
    /// </summary>
    [Collection(CompanyLanguageCollection.Name)]
    public sealed class CompanySettingsTests
    {
        [Theory, ClassData(typeof(Engines))]
        public async Task The_language_an_administrator_chooses_is_everybodys(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var person = await host.NewPersonAsync(null);
            try
            {
                var settings = (await admin.Api.Get<CompanySettingsDto>("api/CompanySettings")).Ok();
                Assert.Equal("en", settings.Language);
                Assert.Equal(["en", "tr"], settings.Languages.Select(l => l.Code));

                // Only an administrator changes it, to a language there is.
                (await person.Api.Get<CompanySettingsDto>("api/CompanySettings")).Refused(HttpStatusCode.Forbidden);
                (await person.Api.Put<CompanySettingsDto>("api/CompanySettings/Language", new SaveLanguageRequest("tr"))).Refused(HttpStatusCode.Forbidden);
                Assert.Equal(["Choose one of the languages there are."],
                    (await admin.Api.Put<CompanySettingsDto>("api/CompanySettings/Language", new SaveLanguageRequest("xx"))).Refused(HttpStatusCode.BadRequest));

                Assert.Equal("tr", (await admin.Api.Put<CompanySettingsDto>("api/CompanySettings/Language", new SaveLanguageRequest("tr"))).Ok().Language);

                // Everybody's screens follow it: the menu's answer, and the pages shown before signing in; the server's sentences too.
                Assert.Equal("tr", (await person.Api.Get<MeDto>("api/Me")).Ok().Language);
                Assert.Equal("tr", (await host.Anonymous().Get<LanguageDto>("api/CompanySettings/Language")).Ok().Language);
                Assert.Equal(["Var olan dillerden birini seçin."],
                    (await admin.Api.Put<CompanySettingsDto>("api/CompanySettings/Language", new SaveLanguageRequest("xx"))).Refused(HttpStatusCode.BadRequest));
            }
            finally
            {
                (await admin.Api.Put<CompanySettingsDto>("api/CompanySettings/Language", new SaveLanguageRequest("en"))).Ok();
            }
        }
    }
}
