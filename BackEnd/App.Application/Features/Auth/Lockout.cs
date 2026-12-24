using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Options;

namespace App.Application.Features.Auth
{
    /// <summary>
    /// The lockout rule (user decision 2026-10-27), the one place for it; nothing about it is stored but the sign-in events
    /// themselves. Counted from the last event that clears (a sign-in, an unlock, a password set): Auth:LockoutAttempts
    /// wrong passwords or two-step codes in a row lock the person out for Auth:LockoutMinutes, every time the same. No lockout
    /// lasts until an administrator unlocks (owner, 2026-12-23): anyone who knows an e-mail can type wrong passwords, and would
    /// shut its owner out for good - an administrator too.
    /// </summary>
    public static class Lockout
    {
        /// <summary>The events after which counting starts again.</summary>
        public static readonly SignInKind[] Clears =
            [SignInKind.SignedIn, SignInKind.Unlocked, SignInKind.PasswordSet, SignInKind.PasswordReset, SignInKind.PasswordChanged];

        /// <summary>Until when the person is locked out (null: they may try), from their events since the last that clears (oldest first).</summary>
        public static DateTime? Until(IReadOnlyList<SignInEvent> sinceClear, AuthOption options, DateTime now) =>
            sinceClear.LastOrDefault(IsLock) is { } locked && Ends(locked.Createdat, options) is var until && until > now ? until : null;

        /// <summary>Whether one more wrong attempt (included in the events) locks the person out: counted from their last lockout.</summary>
        public static bool Locks(IReadOnlyList<SignInEvent> sinceClear, AuthOption options) =>
            sinceClear.Reverse().TakeWhile(e => !IsLock(e)).Count(Counts) >= Math.Max(1, options.LockoutAttempts);

        /// <summary>When a lockout that begins then ends.</summary>
        public static DateTime Ends(DateTime from, AuthOption options) => from.AddMinutes(Math.Max(1, options.LockoutMinutes));

        /// <summary>A wrong password or a wrong two-step code (not one refused for another reason).</summary>
        public static bool Counts(SignInEvent e) =>
            e.Kind == SignInKind.Failed && e.Reason == SignInFailure.WrongPassword || e.Kind == SignInKind.TwoFactorFailed;

        // A stop from before 2026-12-23 is a lockout like any other.
        private static bool IsLock(SignInEvent e) => e.Kind is SignInKind.LockedOut or SignInKind.Stopped;
    }
}
