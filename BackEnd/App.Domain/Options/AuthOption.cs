namespace App.Domain.Options
{
    /// <summary>
    /// Sign-in's settings - the customer's ("Auth" in appsettings.json or Auth__* environment variables; the defaults
    /// here apply without it). The password key (pepper) is not a setting to write down: the installation makes it once
    /// in App_Data/auth.key; a customer who keeps secrets elsewhere gives it as Auth__Pepper instead.
    /// </summary>
    public class AuthOption
    {
        public const string Key = "Auth";
        /// <summary>A browser session not kept: it ends after this many hours without the page open.</summary>
        public int SessionHours { get; set; } = 12;
        /// <summary>"Keep me signed in": the browser stays signed in this many days after the last visit.</summary>
        public int RememberDays { get; set; } = 30;
        /// <summary>A mobile or desktop app stays signed in this many days after it last refreshed.</summary>
        public int RefreshDays { get; set; } = 14;
        /// <summary>How long an access token works; the screens refresh it on their own.</summary>
        public int AccessMinutes { get; set; } = 15;
        public int MinPasswordLength { get; set; } = 10;
        /// <summary>PBKDF2 rounds; raising it rehashes each password at its next sign-in.</summary>
        public int PasswordIterations { get; set; } = 210_000;
        /// <summary>How long an invitation or reset link works; a link also stops once the password is set.</summary>
        public int LinkHours { get; set; } = 72;
        /// <summary>Attempts per minute from one address for one e-mail (sign-in, two-step code, a link's password).</summary>
        public int SignInAttemptsPerMinute { get; set; } = 5;
        /// <summary>Attempts per minute from one address for any e-mail (many people behind one address: raise it).</summary>
        public int AddressAttemptsPerMinute { get; set; } = 60;
        /// <summary>Wrong passwords or codes in a row that lock the person out.</summary>
        public int LockoutAttempts { get; set; } = 4;
        public int LockoutMinutes { get; set; } = 15;
        /// <summary>After this many lockouts in a row the next one stops the person until an administrator unlocks.</summary>
        public int LockoutsBeforeStop { get; set; } = 3;
        /// <summary>
        /// How many days sign-in events are kept; not set: kept - the period is the customer's, by their law. The rows a
        /// person's lockout depends on stay whatever the period.
        /// </summary>
        public int? SignInRetentionDays { get; set; }
        /// <summary>The password key, hex or base64 (32 bytes); empty: App_Data/auth.key, made once by the installation.</summary>
        public string? Pepper { get; set; }
        /// <summary>The name an authenticator app shows above the two-step code (the company's); empty: "Arvord".</summary>
        public string? IssuerName { get; set; }
    }
}
