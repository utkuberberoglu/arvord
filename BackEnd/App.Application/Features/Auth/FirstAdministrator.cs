using App.Application.Features.Organization;
using App.Application.Texts;
using FluentValidation;

namespace App.Application.Features.Auth
{
    /// <summary>
    /// The first administrator of a new installation (owner's decision 2026-12-10, replacing Setup:AdminEmail /
    /// AdminFirstName / AdminLastName in appsettings.json): while nobody is an administrator, the sign-in page opens the
    /// setup page, where the installer types the administrator's name, e-mail and password
    /// (POST api/Auth/FirstAdministrator). The person is written to the database - made, or the person of that e-mail moved
    /// to the Administrator position - and signed in. Nothing else is asked (owner's decision 2026-12-24: the one-time setup
    /// code from the server's files was needless trouble): whoever opens the page first makes the administrator, so the
    /// installation steps say to do it as soon as the site opens.
    /// </summary>
    public record FirstAdministratorRequest
    {
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? Email { get; set; }
        public string? Password { get; set; }
    }

    /// <summary>The person's names and e-mail follow the Organization screen's rules (SaveUserRequestValidator); the password the sign-in's (IPasswords).</summary>
    public class FirstAdministratorRequestValidator : AbstractValidator<FirstAdministratorRequest>
    {
        public FirstAdministratorRequestValidator()
        {
            RuleFor(x => new SaveUserRequest(x.FirstName, x.LastName, x.Email, null))
                .SetValidator(new SaveUserRequestValidator())
                .OverridePropertyName("Person");
        }
    }

    /// <summary>The administrator to place, with the password already hashed.</summary>
    public sealed record NewAdministrator(string Email, string FirstName, string LastName, string PasswordHash, string SecurityStamp);

    /// <summary>Where the first administrator is written (Persistence: App.Persistence/Auth/FirstAdministratorStore).</summary>
    public interface IFirstAdministrator
    {
        /// <summary>Whether nobody sits in the Administrator position (a new installation).</summary>
        Task<bool> NeededAsync();

        /// <summary>
        /// Makes the person (or takes the person of that e-mail, brought back if removed) into the Administrator position -
        /// the position made when there is none, under the root department if there is one - with the password; one
        /// transaction under a lock. Null when an administrator is there already (placed meanwhile).
        /// </summary>
        Task<Guid?> PlaceAsync(NewAdministrator administrator);
    }

    /// <summary>
    /// Whether the setup page is open: from the start of a server that has no administrator until one is placed. An
    /// administrator never disappears afterwards (AdminGuard), so it is decided at start (SignIn.RunSignInChecks) and kept in
    /// memory - no question to the database; PlaceAsync looks again under its lock.
    /// </summary>
    public sealed class SetupGate
    {
        private volatile bool open;

        public bool IsOpen => open;

        public void Open() => open = true;

        public void Close() => open = false;
    }
}
