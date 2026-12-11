using App.Application.Features.Auth;
using App.Testing;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.Auth
{
    /// <summary>
    /// Sign-in as people live it (BackEnd/CLAUDE.md "Sign-in", release note "Sign-in"): a link sets the password once; 4 wrong
    /// passwords lock for a while and an administrator can unlock; two-step sign-in with an authenticator code or a one-time
    /// recovery code; signing out everywhere or changing the password ends the other sessions (the stamp); a removed person
    /// is out at once.
    /// </summary>
    public sealed class SignInTests
    {
        private static Task<Answer<SignInDto>> SignIn(ApiHost host, string email, string password) =>
            host.Anonymous().Post<SignInDto>("api/Auth/SignIn", new SignInRequest { Email = email, Password = password, App = true });

        [Theory, ClassData(typeof(Engines))]
        public async Task A_sign_in_link_sets_the_password_only_once(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var person = await host.NewPersonAsync(null);
            var link = (await admin.Api.Post<PasswordLinkDto>($"api/SignIns/People/{person.Id}/Link")).Ok();
            var token = Uri.UnescapeDataString(link.Link[(link.Link.IndexOf("token=", StringComparison.Ordinal) + 6)..]);
            (await host.Anonymous().Post<JsonElement>("api/Auth/Link", new SetPasswordRequest { Token = token, Password = "Second-password-1" })).Ok();
            var again = await host.Anonymous().Post<JsonElement>("api/Auth/Link", new SetPasswordRequest { Token = token, Password = "Third-password-1" });
            Assert.False(again.IsSuccess, "a used link sets no password again");
            (await SignIn(host, person.Email, "Second-password-1")).Ok();
            Assert.False((await SignIn(host, person.Email, "Third-password-1")).IsSuccess);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_password_shorter_than_ten_characters_is_refused(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var person = await host.NewPersonAsync(null);
            var link = (await admin.Api.Post<PasswordLinkDto>($"api/SignIns/People/{person.Id}/Link")).Ok();
            var token = Uri.UnescapeDataString(link.Link[(link.Link.IndexOf("token=", StringComparison.Ordinal) + 6)..]);
            var refused = await host.Anonymous().Post<JsonElement>("api/Auth/Link", new SetPasswordRequest { Token = token, Password = "short1" });
            Assert.Equal(HttpStatusCode.BadRequest, refused.Status);
            Assert.NotEmpty(refused.Errors);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Four_wrong_passwords_lock_the_person_and_an_administrator_can_unlock(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var person = await host.NewPersonAsync(null);
            for (var attempt = 1; attempt <= 4; attempt++)
                Assert.False((await SignIn(host, person.Email, "wrong-password-" + attempt)).IsSuccess);

            var locked = await SignIn(host, person.Email, person.Password);
            Assert.False(locked.IsSuccess, "the right password does not sign in while locked");
            var state = (await admin.Api.Get<PersonSignInDto>($"api/SignIns/People/{person.Id}")).Ok();
            Assert.Equal("Locked", state.State);
            Assert.NotNull(state.LockedUntil);
            Assert.InRange(state.LockedUntil!.Value, DateTime.UtcNow.AddMinutes(13), DateTime.UtcNow.AddMinutes(16));

            (await admin.Api.Post<PersonSignInDto>($"api/SignIns/People/{person.Id}/Unlock")).Ok();
            (await SignIn(host, person.Email, person.Password)).Ok();
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Three_wrong_passwords_then_the_right_one_signs_in_and_starts_the_count_again(string engine)
        {
            var host = await Hosts.For(engine);
            var person = await host.NewPersonAsync(null);
            for (var attempt = 1; attempt <= 3; attempt++)
                Assert.False((await SignIn(host, person.Email, "wrong-password-" + attempt)).IsSuccess);
            (await SignIn(host, person.Email, person.Password)).Ok();
            for (var attempt = 1; attempt <= 3; attempt++)
                Assert.False((await SignIn(host, person.Email, "wrong-again-" + attempt)).IsSuccess);
            (await SignIn(host, person.Email, person.Password)).Ok();
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Signing_out_everywhere_ends_every_session_of_the_person(string engine)
        {
            var host = await Hosts.For(engine);
            var person = await host.NewPersonAsync(null);
            var other = await host.SignInAsync(person.Email, person.Password);
            (await person.Api.Get<JsonElement>("api/Me")).Ok();
            (await other.Api.Post<JsonElement>("api/Auth/SignOutEverywhere")).Ok();
            (await person.Api.Get<JsonElement>("api/Me")).Refused(HttpStatusCode.Unauthorized);
            (await other.Api.Get<JsonElement>("api/Me")).Refused(HttpStatusCode.Unauthorized);
            (await SignIn(host, person.Email, person.Password)).Ok(); // the password itself still works
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Changing_the_password_ends_the_other_sessions_and_the_old_password(string engine)
        {
            var host = await Hosts.For(engine);
            var person = await host.NewPersonAsync(null);
            var other = await host.SignInAsync(person.Email, person.Password);
            var renewed = (await person.Api.Put<SignInDto>("api/Auth/Password",
                new ChangePasswordRequest { CurrentPassword = person.Password, NewPassword = "Brand-new-password-1" })).Ok();
            (await other.Api.Get<JsonElement>("api/Me")).Refused(HttpStatusCode.Unauthorized);
            Assert.False(string.IsNullOrEmpty(renewed.AccessToken), "the one who changed it keeps a session");
            (await new Api(host.CreateClient(), renewed.AccessToken).Get<JsonElement>("api/Me")).Ok();
            Assert.False((await SignIn(host, person.Email, person.Password)).IsSuccess, "the old password no longer works");
            (await SignIn(host, person.Email, "Brand-new-password-1")).Ok();
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Changing_the_password_needs_the_current_one(string engine)
        {
            var host = await Hosts.For(engine);
            var person = await host.NewPersonAsync(null);
            var refused = await person.Api.Put<SignInDto>("api/Auth/Password",
                new ChangePasswordRequest { CurrentPassword = "not-my-password", NewPassword = "Brand-new-password-1" });
            Assert.False(refused.IsSuccess);
            (await SignIn(host, person.Email, person.Password)).Ok();
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_removed_person_is_out_at_once_and_cannot_sign_in(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var person = await host.NewPersonAsync(null);
            (await admin.Api.Delete<JsonElement>($"api/Organization/Users/{person.Id}")).Ok();
            (await person.Api.Get<JsonElement>("api/Me")).Refused(HttpStatusCode.Unauthorized);
            Assert.False((await SignIn(host, person.Email, person.Password)).IsSuccess);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Two_step_sign_in_asks_for_the_authenticator_code(string engine)
        {
            var host = await Hosts.For(engine);
            var person = await host.NewPersonAsync(null);
            var setup = (await person.Api.Post<TwoFactorSetupDto>("api/Auth/TwoFactor/Setup")).Ok();
            Assert.StartsWith("otpauth://totp/", setup.AppLink);
            var enabled = (await person.Api.Post<RecoveryCodesDto>("api/Auth/TwoFactor/Enable",
                new EnableTwoFactorRequest { Key = setup.Key, Code = Totp.Code(setup.Key, DateTime.UtcNow), Password = person.Password })).Ok();
            Assert.Equal(10, enabled.Codes.Count);

            var first = (await SignIn(host, person.Email, person.Password)).Ok();
            Assert.True(first.NeedsCode, "the password alone is not enough any more");
            Assert.True(string.IsNullOrEmpty(first.AccessToken), "no token before the code");

            var wrong = await host.Anonymous().Post<SignInDto>("api/Auth/SignIn/Code", new TwoFactorSignInRequest { Ticket = first.Ticket, Code = "000000" == Totp.Code(setup.Key, DateTime.UtcNow) ? "111111" : "000000" });
            Assert.False(wrong.IsSuccess, "a wrong code does not sign in");

            var again = (await SignIn(host, person.Email, person.Password)).Ok();
            var signed = (await host.Anonymous().Post<SignInDto>("api/Auth/SignIn/Code",
                new TwoFactorSignInRequest { Ticket = again.Ticket, Code = Totp.Code(setup.Key, DateTime.UtcNow.AddSeconds(30)) })).Ok();
            (await new Api(host.CreateClient(), signed.AccessToken).Get<JsonElement>("api/Me")).Ok();
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_recovery_code_signs_in_once(string engine)
        {
            var host = await Hosts.For(engine);
            var person = await host.NewPersonAsync(null);
            var setup = (await person.Api.Post<TwoFactorSetupDto>("api/Auth/TwoFactor/Setup")).Ok();
            var codes = (await person.Api.Post<RecoveryCodesDto>("api/Auth/TwoFactor/Enable",
                new EnableTwoFactorRequest { Key = setup.Key, Code = Totp.Code(setup.Key, DateTime.UtcNow), Password = person.Password })).Ok().Codes;

            var first = (await SignIn(host, person.Email, person.Password)).Ok();
            (await host.Anonymous().Post<SignInDto>("api/Auth/SignIn/Code", new TwoFactorSignInRequest { Ticket = first.Ticket, Code = codes[0] })).Ok();
            var second = (await SignIn(host, person.Email, person.Password)).Ok();
            Assert.False((await host.Anonymous().Post<SignInDto>("api/Auth/SignIn/Code",
                new TwoFactorSignInRequest { Ticket = second.Ticket, Code = codes[0] })).IsSuccess, "a recovery code works once");
        }
    }
}
