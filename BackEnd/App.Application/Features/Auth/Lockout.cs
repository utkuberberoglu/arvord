using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Options;

namespace App.Application.Features.Auth
{
    /// <summary>Whether a person may try to sign in: open, locked for a while, or stopped until an administrator unlocks.</summary>
    public enum LockState
    {
        Open,
        Locked,
        Stopped
    }

    public sealed record LockStatus(LockState State, DateTime? Until);

    /// <summary>
    /// The lockout rule (user decision 2026-10-27), the one place for it; nothing about it is stored but the sign-in events
    /// themselves. Counted from the last event that clears (a sign-in, an unlock, a password set): Auth:LockoutAttempts
    /// wrong passwords or two-step codes in a row lock the person out for Auth:LockoutMinutes; after Auth:LockoutsBeforeStop
    /// lockouts the next one stops them until an administrator unlocks.
    /// </summary>
    public static class Lockout
    {
        /// <summary>The events after which counting starts again.</summary>
        public static readonly SignInKind[] Clears =
            [SignInKind.SignedIn, SignInKind.Unlocked, SignInKind.PasswordSet, SignInKind.PasswordReset, SignInKind.PasswordChanged];

        /// <summary>The state now, from the person's events since the last that clears (oldest first).</summary>
        public static LockStatus Of(IReadOnlyList<SignInEvent> sinceClear, AuthOption options, DateTime now)
        {
            if (sinceClear.Any(e => e.Kind == SignInKind.Stopped))
                return new LockStatus(LockState.Stopped, null);
            var locked = sinceClear.LastOrDefault(e => e.Kind == SignInKind.LockedOut);
            if (locked is not null && locked.Createdat.AddMinutes(Minutes(options)) is var until && until > now)
                return new LockStatus(LockState.Locked, until);
            return new LockStatus(LockState.Open, null);
        }

        /// <summary>After one more wrong attempt (included in the events): LockedOut, Stopped, or nothing yet.</summary>
        public static SignInKind? After(IReadOnlyList<SignInEvent> sinceClear, AuthOption options)
        {
            var lastLock = sinceClear.Select((e, i) => (e, i)).LastOrDefault(x => x.e.Kind == SignInKind.LockedOut);
            var start = lastLock.e is null ? 0 : lastLock.i + 1;
            var wrong = sinceClear.Skip(start).Count(Counts);
            if (wrong < Math.Max(1, options.LockoutAttempts))
                return null;
            var locks = sinceClear.Count(e => e.Kind == SignInKind.LockedOut);
            return locks >= Math.Max(0, options.LockoutsBeforeStop) ? SignInKind.Stopped : SignInKind.LockedOut;
        }

        /// <summary>A wrong password or a wrong two-step code (not one refused for another reason).</summary>
        public static bool Counts(SignInEvent e) =>
            e.Kind == SignInKind.Failed && e.Reason == SignInFailure.WrongPassword || e.Kind == SignInKind.TwoFactorFailed;

        public static int Minutes(AuthOption options) => Math.Max(1, options.LockoutMinutes);
    }
}
