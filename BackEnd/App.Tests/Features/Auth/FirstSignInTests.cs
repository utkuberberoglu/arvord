using App.Application.Features.Auth;
using App.Testing;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.Auth
{
    /// <summary>
    /// A new installation (README "Quick start", BackEnd/CLAUDE.md "Sign-in"): the API makes its empty database itself;
    /// the first administrator is made on the setup page with a name, an e-mail and a password, and is signed in; then the
    /// setup page is closed; every endpoint needs a signed-in person unless it is anonymous; a wrong password is refused
    /// and the right one still works.
    /// </summary>
    public sealed class FirstSignInTests
    {
        [Theory, ClassData(typeof(Engines))]
        public async Task The_api_makes_its_own_database_and_answers(string engine)
        {
            var host = await Hosts.For(engine);
            Assert.StartsWith(ScratchDatabase.Prefix, host.Database);
            (await host.Anonymous().Get<JsonElement>("api/Info")).Ok();
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_first_administrator_is_made_on_the_setup_page(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var me = (await admin.Api.Get<JsonElement>("api/Me")).Ok();
            Assert.True(me.GetProperty("isAdmin").GetBoolean(), "the first administrator is an administrator");
            Assert.Equal(ApiHost.AdminEmail, me.GetProperty("email").GetString());
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_setup_page_is_closed_once_there_is_an_administrator(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var info = (await host.Anonymous().Get<JsonElement>("api/Info")).Ok();
            Assert.False(info.GetProperty("needsAdministrator").GetBoolean(), "the sign-in page no longer opens the setup page");
            var again = await host.Anonymous().Post<JsonElement>("api/Auth/FirstAdministrator", new FirstAdministratorRequest
            {
                FirstName = "Someone",
                LastName = "Else",
                Email = "someone.else@example.com",
                Password = "Another-pass-123"
            });
            again.Refused(HttpStatusCode.Conflict);
            var me = (await admin.Api.Get<JsonElement>("api/Me")).Ok();
            Assert.Equal(ApiHost.AdminEmail, me.GetProperty("email").GetString());
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Nobody_signed_in_gets_401_from_a_screen(string engine)
        {
            var host = await Hosts.For(engine);
            foreach (var path in new[] { "api/Me", "api/Organization", "api/Chat", "api/Projects", "api/Dashboard" })
                (await host.Anonymous().Get<JsonElement>(path)).Refused(HttpStatusCode.Unauthorized);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_forged_token_gets_401(string engine)
        {
            var host = await Hosts.For(engine);
            var forged = new Api(host.CreateClient(), "CfDJ8-not-a-token-of-ours");
            (await forged.Get<JsonElement>("api/Me")).Refused(HttpStatusCode.Unauthorized);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_wrong_password_is_refused_and_the_right_one_still_works(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var refused = await host.Anonymous().Post<JsonElement>("api/Auth/SignIn",
                new SignInRequest { Email = admin.Email, Password = admin.Password + "x", App = true });
            Assert.False(refused.IsSuccess, "a wrong password does not sign in");
            Assert.NotEmpty(refused.Errors);
            var again = await host.SignInAsync(admin.Email, admin.Password);
            Assert.Equal(admin.Id, again.Id);
        }
    }

    /// <summary>
    /// The setup page of an installation nobody has set up yet (BackEnd/CLAUDE.md "Sign-in"; on a host of its own): it is open,
    /// asks nothing but the person, and makes one administrator even when two people send it at the same moment; from then on
    /// it is closed, also for the next start.
    /// </summary>
    public sealed class NewInstallationTests(PrivateHosts hosts) : IClassFixture<PrivateHosts>
    {
        [Theory, ClassData(typeof(Engines))]
        public async Task The_setup_page_makes_one_administrator_and_closes(string engine)
        {
            var host = await hosts.For(engine);
            async Task<bool> Open() => (await host.Anonymous().Get<JsonElement>("api/Info")).Ok().GetProperty("needsAdministrator").GetBoolean();
            Task<Answer<JsonElement>> Send(string name) => host.Anonymous().Post<JsonElement>("api/Auth/FirstAdministrator", new FirstAdministratorRequest
            {
                FirstName = name, LastName = "First", Email = $"{name.ToLowerInvariant()}@example.com", Password = "A-long-pass-123"
            });
            Assert.True(await Open(), "nobody is an administrator: the sign-in page opens the setup page");

            var answers = await Task.WhenAll(Send("Ada"), Send("Can"));

            Assert.Single(answers, a => a.IsSuccess);
            answers.Single(a => !a.IsSuccess).Refused(HttpStatusCode.Conflict);
            Assert.False(await Open(), "the setup page is closed");
            using var scope = host.Services.CreateScope();
            Assert.False(await scope.ServiceProvider.GetRequiredService<IFirstAdministrator>().NeededAsync(), "the next start does not open it again");
        }
    }
}
