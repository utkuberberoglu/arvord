namespace App.Domain.Enums
{
    /// <summary>What a sign-in event records (SignInEvents.Kind; stored as its name, CHECK in AppDbContextSchema.cs).</summary>
    public enum SignInKind
    {
        SignedIn,
        SignedOut,
        /// <summary>A sign-in that was refused; why is its SignInFailure.</summary>
        Failed,
        /// <summary>Too many wrong attempts: refused for Auth:LockoutMinutes.</summary>
        LockedOut,
        /// <summary>No longer written (2026-12-23): refused until an administrator unlocked. Its old rows stay and count as LockedOut.</summary>
        Stopped,
        Unlocked,
        /// <summary>The first password, set with an invitation link.</summary>
        PasswordSet,
        PasswordChanged,
        /// <summary>A new password set with a link an administrator gave.</summary>
        PasswordReset,
        TwoFactorChanged,
        /// <summary>A wrong two-step code; counts towards a lockout like a wrong password.</summary>
        TwoFactorFailed,
        SignedOutEverywhere
    }
}
