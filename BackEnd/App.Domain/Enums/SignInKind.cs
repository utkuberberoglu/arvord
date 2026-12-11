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
        /// <summary>Locked out too many times: refused until an administrator unlocks.</summary>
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
