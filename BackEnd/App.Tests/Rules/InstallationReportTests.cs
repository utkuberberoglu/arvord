using App.Application.Features.Auth;
using App.Application.Features.Info;
using App.Application.Features.Installation;
using App.Domain.Options;
using App.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;

namespace App.Tests.Rules
{
    /// <summary>
    /// The installation report (README "To do" 25, BackEnd/CLAUDE.md "The installation report"): once a month the server
    /// tells arvord.com its id, address, company name, version, database and how many people - nothing else. How often
    /// (user decision 2026-11-19, "no repeated requests"): at most once a calendar month, on the installation's own day or
    /// the first round after it; the month is kept before the report goes, so neither an error nor a restart sends it
    /// again; nothing is sent when the month cannot be kept; never on a development machine. No network here: the link is
    /// the tests' stand-in.
    /// </summary>
    public sealed class InstallationReportTests
    {
        // A key whose installation reports on the 10th: rounds before its day can be tried too.
        private static readonly byte[] Key = KeyWithDay(10);
        private static readonly Guid Id = InstallationReportRules.IdOf(Key);

        private static DateTime On(int month, int day, int hour = 9) => new(2026, month, day, hour, 0, 0, DateTimeKind.Utc);

        // ---- The rules ---------------------------------------------------------------------------------------------

        [Fact]
        public void The_id_is_the_same_for_one_key_and_another_for_another()
        {
            Assert.Equal(InstallationReportRules.IdOf(Key), InstallationReportRules.IdOf(Key.ToArray()));
            Assert.NotEqual(InstallationReportRules.IdOf(Key), InstallationReportRules.IdOf(KeyWithDay(20)));
        }

        [Fact]
        public void The_day_is_one_every_month_has()
        {
            for (var i = 0; i < 2000; i++)
                Assert.InRange(InstallationReportRules.DayOf(Guid.NewGuid()), 1, 28);
        }

        [Fact]
        public void It_is_due_from_its_day_on_once_a_month()
        {
            Assert.False(InstallationReportRules.IsDue(On(11, 9), Id, null));           // before its day
            Assert.True(InstallationReportRules.IsDue(On(11, 10), Id, null));           // its day
            Assert.True(InstallationReportRules.IsDue(On(11, 25), Id, null));           // off on its day: the first round after
            Assert.False(InstallationReportRules.IsDue(On(11, 10), Id, "2026-11"));     // tried this month
            Assert.True(InstallationReportRules.IsDue(On(11, 10), Id, "2026-10"));      // tried last month
            Assert.False(InstallationReportRules.IsDue(On(11, 10), Id, "2026-12"));     // the clock was put back
            Assert.True(InstallationReportRules.IsDue(On(1, 10).AddYears(1), Id, "2026-12")); // over New Year
        }

        [Theory]
        [InlineData("1.4", "1.3.2", true)]
        [InlineData("v1.5", "1.4", true)]
        [InlineData("2", "1.9.9", true)]
        [InlineData("1.4.0", "1.4", false)]
        [InlineData("1.4", "1.4.0", false)]
        [InlineData("1.3", "1.4", false)]
        [InlineData("1.4", "development", false)]
        [InlineData(null, "1.4", false)]
        [InlineData("soon", "1.4", false)]
        public void A_newer_version_is_a_higher_number(string? latest, string current, bool newer) =>
            Assert.Equal(newer, InstallationReportRules.IsNewer(latest, current));

        // ---- How often ---------------------------------------------------------------------------------------------

        [Fact]
        public async Task It_sends_once_a_month_however_many_rounds_run()
        {
            var (state, link) = (new MemoryState(), new FakeInstallationLink());
            var reporter = Reporter(state, link);
            for (var day = 1; day <= 30; day++)
                for (var hour = 0; hour < 24; hour += 3)
                    await reporter.RunAsync(On(11, day, hour), Token);
            Assert.Single(link.Sent);
            Assert.Equal(1, state.Writes); // the month (the answer carried no version)
        }

        [Fact]
        public async Task Nothing_is_read_or_written_before_its_day()
        {
            var (state, link) = (new MemoryState(), new FakeInstallationLink());
            var reporter = Reporter(state, link);
            for (var day = 1; day < 10; day++)
                await reporter.RunAsync(On(11, day), Token);
            Assert.Empty(link.Sent);
            Assert.Equal(0, state.Writes);
            Assert.Equal(1, state.Reads); // once, at the first round
        }

        [Fact]
        public async Task The_month_is_kept_before_the_report_goes()
        {
            var (state, link) = (new MemoryState(), new FakeInstallationLink());
            string? keptWhileSending = null;
            link.Sending = _ => keptWhileSending = state.Saved?.TriedMonth;
            await Reporter(state, link).RunAsync(On(11, 10), Token);
            Assert.Equal("2026-11", keptWhileSending);
        }

        [Fact]
        public async Task A_failed_try_is_not_made_again_that_month()
        {
            var (state, link) = (new MemoryState(), new FakeInstallationLink { Failure = new HttpRequestException("arvord.com did not answer") });
            var reporter = Reporter(state, link);
            for (var day = 10; day <= 30; day++)
                await reporter.RunAsync(On(11, day), Token);
            Assert.Single(link.Sent);
        }

        [Fact]
        public async Task A_restart_does_not_send_it_again_that_month()
        {
            var (state, link) = (new MemoryState(), new FakeInstallationLink { Failure = new TaskCanceledException("timed out") });
            await Reporter(state, link).RunAsync(On(11, 10, 8), Token);
            // The API starts again, several times, the same month.
            for (var day = 10; day <= 30; day++)
                await Reporter(state, link).RunAsync(On(11, day, 12), Token);
            Assert.Single(link.Sent);
        }

        [Fact]
        public async Task Nothing_is_sent_when_the_month_cannot_be_kept()
        {
            var broken = new MemoryState { BreaksWrites = true };
            var forgetful = new MemoryState { ForgetsWrites = true };
            var link = new FakeInstallationLink();
            foreach (var state in new[] { broken, forgetful })
            {
                var reporter = Reporter(state, link);
                for (var day = 10; day <= 30; day++)
                    await reporter.RunAsync(On(11, day), Token);
                Assert.Equal(1, state.Writes); // tried once, not every round
            }
            Assert.Empty(link.Sent);
        }

        [Fact]
        public async Task It_sends_again_the_next_month()
        {
            var (state, link) = (new MemoryState(), new FakeInstallationLink());
            var reporter = Reporter(state, link);
            await reporter.RunAsync(On(11, 10), Token);
            await reporter.RunAsync(On(11, 20), Token);
            await reporter.RunAsync(On(12, 9), Token);
            await reporter.RunAsync(On(12, 10), Token);
            Assert.Equal(2, link.Sent.Count);
        }

        [Fact]
        public async Task A_development_machine_never_sends()
        {
            var (state, link) = (new MemoryState(), new FakeInstallationLink { LatestVersion = "9.0" });
            var reporter = Reporter(state, link, sends: false);
            for (var day = 1; day <= 30; day++)
                await reporter.RunAsync(On(11, day), Token);
            Assert.Empty(link.Sent);
            Assert.Equal(0, state.Writes);
            Assert.Null(reporter.NewerVersion);
        }

        [Fact]
        public async Task Two_rounds_at_once_send_once()
        {
            var (state, link) = (new MemoryState(), new FakeInstallationLink());
            var reporter = Reporter(state, link);
            await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(() => reporter.RunAsync(On(11, 10), Token), Token)));
            Assert.Single(link.Sent);
        }

        // ---- What is sent, what comes back -------------------------------------------------------------------------

        [Fact]
        public async Task Only_the_listed_facts_are_sent()
        {
            // LICENSE 8(e) lists these: a new field changes the licence first.
            Assert.Equal(
                new[] { "Address", "Company", "Database", "Installation", "People", "PeopleWithPassword", "Version" },
                typeof(InstallationReport).GetProperties().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray());

            var (state, link) = (new MemoryState(), new FakeInstallationLink());
            await Reporter(state, link).RunAsync(On(11, 10), Token);
            var report = Assert.Single(link.Sent);
            Assert.Equal(Id, report.Installation);
            Assert.Equal("https://bpm.acme.com", report.Address);
            Assert.Equal("Acme", report.Company);
            Assert.Equal("1.3", report.Version);
            Assert.Equal("SqlServer", report.Database);
            Assert.Equal(12, report.People);
            Assert.Equal(9, report.PeopleWithPassword);
        }

        [Fact]
        public async Task The_newer_version_is_kept_for_the_administrators()
        {
            var (state, link) = (new MemoryState(), new FakeInstallationLink { LatestVersion = "1.4" });
            var reporter = Reporter(state, link, version: "1.3");
            Assert.Null(reporter.NewerVersion);
            await reporter.RunAsync(On(11, 10), Token);
            Assert.Equal("1.4", reporter.NewerVersion);
            Assert.Equal("1.4", Reporter(state, link, version: "1.3").NewerVersion); // after a restart, without a new try
            Assert.Null(Reporter(state, link, version: "1.4").NewerVersion);        // updated
            Assert.Single(link.Sent);
        }

        // ---- The stand-ins -----------------------------------------------------------------------------------------

        private static CancellationToken Token => TestContext.Current.CancellationToken;

        private static InstallationReporter Reporter(MemoryState state, FakeInstallationLink link, bool sends = true, string version = "1.3") =>
            new(sends, state, link, new TestKeys(), new TestVersion(version),
                Options.Create(new ServerOption { Address = " https://bpm.acme.com " }),
                Options.Create(new AuthOption { IssuerName = "Acme" }),
                new ServiceCollection().AddSingleton<IInstallationFacts>(new TestFacts()).BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
                NullLogger<InstallationReporter>.Instance);

        private static byte[] KeyWithDay(int day)
        {
            for (var i = 0; ; i++)
            {
                var key = SHA256.HashData(BitConverter.GetBytes(i));
                if (InstallationReportRules.DayOf(InstallationReportRules.IdOf(key)) == day)
                    return key;
            }
        }

        private sealed class MemoryState : IInstallationState
        {
            public InstallationState? Saved { get; private set; }
            public bool BreaksWrites { get; init; }
            public bool ForgetsWrites { get; init; }
            public int Reads { get; private set; }
            public int Writes { get; private set; }

            public InstallationState Read()
            {
                Reads++;
                return Saved ?? new InstallationState(null, null);
            }

            public void Write(InstallationState state)
            {
                Writes++;
                if (BreaksWrites)
                    throw new IOException("Access to App_Data is denied.");
                if (!ForgetsWrites)
                    Saved = state;
            }
        }

        private sealed class TestKeys : IAuthKeys
        {
            public AuthKey? Current { get; } = new("k1", Key);
            public AuthKey? Find(string id) => id == "k1" ? Current : null;
            public string? Problem => null;
        }

        private sealed class TestVersion(string current) : IProductVersion
        {
            public string Current { get; } = current;
        }

        private sealed class TestFacts : IInstallationFacts
        {
            public string Database => "SqlServer";
            public Task<(int People, int WithPassword)> CountPeopleAsync() => Task.FromResult((12, 9));
        }
    }
}
