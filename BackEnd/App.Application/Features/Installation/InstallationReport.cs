using System.Globalization;
using System.Security.Cryptography;

namespace App.Application.Features.Installation
{
    /// <summary>
    /// The installation report (README "To do" 25, user decisions 2026-11-19): what this server tells Arvord once a month,
    /// so that we know who uses the product - and nothing else: no names, e-mail addresses, processes, records, messages or
    /// files. LICENSE 8(e) lists the same fields: a field added here is added there too.
    /// </summary>
    public sealed record InstallationReport
    {
        /// <summary>The installation's id, derived one way from its own secret key (InstallationReportRules.IdOf): the same at every start, nothing stored.</summary>
        public Guid Installation { get; init; }

        /// <summary>Server:Address as it is written: the company's own address tells who it is. Null when it is not set.</summary>
        public string? Address { get; init; }

        /// <summary>Auth:IssuerName - the company's name an authenticator app shows - when it is set; the core keeps no other.</summary>
        public string? Company { get; init; }

        public string Version { get; init; } = string.Empty;

        /// <summary>SqlServer or PostgreSql.</summary>
        public string Database { get; init; } = string.Empty;

        /// <summary>People not removed.</summary>
        public int People { get; init; }

        /// <summary>Of them, the ones who have set a password (who can sign in).</summary>
        public int PeopleWithPassword { get; init; }
    }

    /// <summary>Arvord's answer: the newest version released (null: it did not say).</summary>
    public sealed record InstallationAnswer(string? LatestVersion);

    /// <summary>
    /// What this server remembers between starts (App_Data/installation-report.json; no table, user decision 2026-11-19): the
    /// month it last tried ("2026-11") and the newest version Arvord told of.
    /// </summary>
    public sealed record InstallationState(string? TriedMonth, string? LatestVersion);

    /// <summary>
    /// The installation report's rules in one place, pure (App.Tests/Rules/InstallationReportTests). How often (user: no
    /// repeated requests): at most once a calendar month (UTC), on the installation's own day or the first round after it.
    /// </summary>
    public static class InstallationReportRules
    {
        /// <summary>Where the report goes (the Licensor's site).</summary>
        public const string Address = "https://arvord.com/api/installations";

        /// <summary>How long its one try may take.</summary>
        public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        /// <summary>
        /// The installation's id: an HMAC of its secret key (the sign-in pepper, IAuthKeys) under a label of its own - the
        /// same at every start and on every server of the installation; the key cannot be found from it.
        /// </summary>
        public static Guid IdOf(byte[] key) => new(HMACSHA256.HashData(key, "Arvord installation id"u8)[..16]);

        /// <summary>The day of the month it reports on, 1 to 28 (every month has it), from its id: installations do not all come on one day.</summary>
        public static int DayOf(Guid installation) => (int)(BitConverter.ToUInt32(installation.ToByteArray(), 0) % 28) + 1;

        /// <summary>The month of a UTC moment, "2026-11" (its text sorts as the months do).</summary>
        public static string MonthOf(DateTime utc) => utc.ToString("yyyy-MM", CultureInfo.InvariantCulture);

        /// <summary>
        /// Whether to try now: its day of this month has come and no month from this one on was tried (a clock put back
        /// never brings a second try). A server that was off on its day tries on the first round after it - still once.
        /// </summary>
        public static bool IsDue(DateTime utcNow, Guid installation, string? triedMonth) =>
            utcNow.Day >= DayOf(installation)
            && (triedMonth is null || string.CompareOrdinal(triedMonth, MonthOf(utcNow)) < 0);

        /// <summary>Whether latest is a newer version than current ("1.4" over "1.3.2"); false when either is not a version ("development").</summary>
        public static bool IsNewer(string? latest, string? current) =>
            VersionOf(latest) is Version newest && VersionOf(current) is Version running && newest > running;

        /// <summary>A version as people write it - "1.4", "v1.4.0", "2" - with its missing parts as 0; null when it is not one.</summary>
        public static Version? VersionOf(string? text)
        {
            var value = text?.Trim().TrimStart('v', 'V') ?? string.Empty;
            var cut = value.IndexOfAny(['-', '+', ' ']);
            if (cut >= 0)
                value = value[..cut];
            if (!value.Contains('.'))
                value += ".0";
            return Version.TryParse(value, out var version)
                ? new Version(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0))
                : null;
        }
    }
}
