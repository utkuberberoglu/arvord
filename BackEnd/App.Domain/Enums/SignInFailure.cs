namespace App.Domain.Enums
{
    /// <summary>Why a sign-in was refused (SignInEvents.Reason, only on Failed; CHECK in AppDbContextSchema.cs).</summary>
    public enum SignInFailure
    {
        WrongPassword,
        /// <summary>Nobody has this e-mail; the row keeps the e-mail that was typed.</summary>
        UnknownEmail,
        /// <summary>The person has not set a password yet.</summary>
        NoPassword,
        /// <summary>The person was removed (IsDeleted).</summary>
        Removed,
        /// <summary>Tried while locked out or stopped; does not count towards the next lockout.</summary>
        TooMany
    }
}
