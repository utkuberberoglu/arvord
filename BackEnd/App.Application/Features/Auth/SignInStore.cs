using App.Domain.Entities;
using App.Domain.Enums;

namespace App.Application.Features.Auth
{
    /// <summary>A person as sign-in sees them: their sign-in columns, and enough to greet them.</summary>
    public sealed record SignInAccount(
        Guid Id, string Email, string FirstName, string LastName,
        string? PasswordHash, string SecurityStamp, string? AuthenticatorKey, string? RecoveryCodes, bool IsDeleted)
    {
        public string Name => $"{FirstName} {LastName}";
    }

    /// <summary>
    /// A change to a person's sign-in columns, saved with its event in one transaction. Null fields are left as they are;
    /// TwoFactor, when given, sets both its columns (null values: off).
    /// </summary>
    public sealed record AccountChange(string? PasswordHash = null, string? SecurityStamp = null, TwoFactorSecrets? TwoFactor = null);

    public sealed record TwoFactorSecrets(string? AuthenticatorKey, string? RecoveryCodes);

    /// <summary>A sign-in event as the audit log lists it.</summary>
    public sealed record SignInEventRow(DateTime At, Guid? UserId, string? Name, string Email, SignInKind Kind, SignInFailure? Reason,
        string? IpAddress, string? UserAgent);

    /// <summary>
    /// Sign-in's reads and writes (Users' sign-in columns, SignInEvents). The sign-in columns are written only here and
    /// directly (not through a tracked entity): a password or stamp change is not an administration change - it is not in
    /// the audit log (its event is) and does not move the person's UpdatedAt. Infrastructure: App.Persistence (EF).
    /// </summary>
    public interface ISignInStore
    {
        /// <summary>By e-mail, whatever its case.</summary>
        Task<SignInAccount?> FindAsync(string email);

        Task<SignInAccount?> GetAsync(Guid userId);

        /// <summary>The stamp of a person who is not removed; null otherwise (checked on every request).</summary>
        Task<string?> StampOfActiveAsync(Guid userId);

        /// <summary>
        /// The person's events that decide a lockout (the clearing ones, wrong attempts, lockouts) since the last that
        /// clears (Lockout.Clears), oldest first. Attempts refused for another reason are left out: they never change it.
        /// </summary>
        Task<List<SignInEvent>> SinceLastClearAsync(Guid userId);

        /// <summary>When the person last signed in; null: never (or not since the retention).</summary>
        Task<DateTime?> LastSignInAsync(Guid userId);

        Task RecordAsync(SignInEvent row);

        /// <summary>Changes the person's sign-in columns, with its event in the same transaction (none: a rehash of the same password).</summary>
        Task ChangeAsync(Guid userId, AccountChange change, SignInEvent? row);

        /// <summary>Somebody has a password (then a missing password key must not be made again).</summary>
        Task<bool> AnyPasswordAsync();

        /// <summary>People not removed and without a password.</summary>
        Task<List<SignInAccount>> WithoutPasswordAsync();

        /// <summary>The latest events (the person's only, when given), the latest first.</summary>
        Task<List<SignInEventRow>> LatestAsync(int take, Guid? userId);

        /// <summary>
        /// Deletes the events older than the cutoff, except a person's events from their last that clears on (their
        /// lockout depends on them). How many went.
        /// </summary>
        Task<int> DeleteOlderThanAsync(DateTime cutoff);
    }

    /// <summary>
    /// How many sign-in attempts may come, per minute (Auth:SignInAttemptsPerMinute from one address for one e-mail,
    /// Auth:AddressAttemptsPerMinute from one address in all) - against guessing many passwords and against keeping the
    /// server busy with the deliberately slow hash. Infrastructure: WebApp.API (in this server's memory).
    /// </summary>
    public interface ISignInThrottle
    {
        /// <summary>Takes one attempt; false: too many, try again in a minute.</summary>
        bool TryTake(string? address, string who);
    }
}
