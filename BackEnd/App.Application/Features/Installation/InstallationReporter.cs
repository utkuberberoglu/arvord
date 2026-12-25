using App.Application.Features.Auth;
using App.Application.Features.Info;
using App.Domain.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Text.Json;

namespace App.Application.Features.Installation
{
    public interface IInstallationReporter
    {
        /// <summary>
        /// The timer's every round calls it: it sends the report when it is due (InstallationReportRules.IsDue) - at most
        /// once a month, one try - and otherwise only compares a date in memory. It never throws.
        /// </summary>
        Task RunAsync(DateTime utcNow, CancellationToken cancellation);

        /// <summary>A newer version than this one that Arvord told of on the last report; null when there is none, or on a development machine.</summary>
        string? NewerVersion { get; }
    }

    /// <summary>The report's one small file in App_Data. Infrastructure: WebApp.API (InstallationStateFile).</summary>
    public interface IInstallationState
    {
        /// <summary>What was kept; an empty state when there is no file or it cannot be read.</summary>
        InstallationState Read();

        /// <summary>Keeps it; throws when it cannot.</summary>
        void Write(InstallationState state);
    }

    /// <summary>
    /// The call to Arvord (InstallationReportRules.Address). Infrastructure: WebApp.API (InstallationLink); the tests put a
    /// stand-in in its place that never calls out (App.Testing).
    /// </summary>
    public interface IInstallationLink
    {
        /// <summary>Sends the report once; throws when it gets no answer.</summary>
        Task<InstallationAnswer> SendAsync(InstallationReport report, CancellationToken cancellation);
    }

    /// <summary>
    /// The installation report (README "To do" 25, user decisions 2026-11-19), in one place. Once a month this server tells
    /// Arvord that it runs - InstallationReport says what - and keeps the newest version from the answer for the
    /// administrators (MeDto.NewVersion). There is no setting to turn it off; it is never sent on a development machine
    /// (sends: false) nor by the tests (they never run the timer, and their link is a stand-in).
    /// How often - the rules the tests hold it to: the month is written to App_Data before anything goes out and must read
    /// back, so an error, a timeout or a restart never brings a second try that month (nothing is sent when it cannot be
    /// kept); one try, no retry - a failure is one log line; two rounds never send together; a round reads no file and
    /// calls no one unless the report is due (the file is read once, then kept in memory).
    /// </summary>
    public sealed class InstallationReporter(
        bool sends,
        IInstallationState store,
        IInstallationLink link,
        IAuthKeys keys,
        IProductVersion version,
        IOptions<ServerOption> server,
        IOptions<AuthOption> auth,
        ILogger<InstallationReporter> logger) : IInstallationReporter
    {
        private readonly object gate = new();
        private InstallationState? kept; // the file, read once
        private int running;             // 1 while a try is on its way

        public string? NewerVersion =>
            sends && Kept().LatestVersion is string latest && InstallationReportRules.IsNewer(latest, version.Current) ? latest : null;

        public async Task RunAsync(DateTime utcNow, CancellationToken cancellation)
        {
            if (!sends || keys.Current is not AuthKey key)
                return; // without the key there is no id, and nobody can sign in either
            var installation = InstallationReportRules.IdOf(key.Bytes);
            if (!InstallationReportRules.IsDue(utcNow, installation, Kept().TriedMonth) || Interlocked.Exchange(ref running, 1) == 1)
                return;
            try
            {
                // Asked again once it is the only one: a round that read the month before another's try ended sends nothing.
                var before = Kept();
                if (!InstallationReportRules.IsDue(utcNow, installation, before.TriedMonth))
                    return;
                // This month is spent before anything goes out.
                var tried = before with { TriedMonth = InstallationReportRules.MonthOf(utcNow) };
                Keep(tried);
                store.Write(tried);
                if (store.Read().TriedMonth != tried.TriedMonth)
                {
                    logger.LogWarning("The installation report is not sent: App_Data/installation-report.json does not keep what is written to it.");
                    return;
                }
                var report = new InstallationReport { Address = TextOf(server.Value.Address), Company = TextOf(auth.Value.IssuerName) };
                logger.LogInformation("Installation report to {Address}: {Report}", InstallationReportRules.Address, JsonSerializer.Serialize(report));
                var answer = await link.SendAsync(report, cancellation);
                if (InstallationReportRules.VersionOf(answer.LatestVersion) is null)
                    return;
                var answered = tried with { LatestVersion = answer.LatestVersion!.Trim() };
                Keep(answered);
                store.Write(answered); // if this fails, only the notice waits for next month's answer
            }
            catch (Exception error)
            {
                if (!cancellation.IsCancellationRequested)
                    logger.LogWarning(error, "The installation report could not be sent to {Address}; the next try is next month.", InstallationReportRules.Address);
            }
            finally
            {
                Volatile.Write(ref running, 0);
            }
        }

        private InstallationState Kept()
        {
            lock (gate)
                return kept ??= store.Read();
        }

        private void Keep(InstallationState state)
        {
            lock (gate)
                kept = state;
        }

        private static string? TextOf(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
