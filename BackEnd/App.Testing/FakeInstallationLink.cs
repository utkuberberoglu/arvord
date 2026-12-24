using App.Application.Features.Installation;

namespace App.Testing
{
    /// <summary>
    /// The installation report's link in the tests (ApiHost, and the rule tests): nothing leaves the test. It keeps what
    /// would have been sent, answers with LatestVersion, or fails with Failure; Sending runs as a report goes.
    /// </summary>
    public sealed class FakeInstallationLink : IInstallationLink
    {
        private readonly List<InstallationReport> sent = [];

        public IReadOnlyList<InstallationReport> Sent
        {
            get { lock (sent) return sent.ToList(); }
        }

        public string? LatestVersion { get; set; }

        public Exception? Failure { get; set; }

        public Action<InstallationReport>? Sending { get; set; }

        public Task<InstallationAnswer> SendAsync(InstallationReport report, CancellationToken cancellation)
        {
            lock (sent)
                sent.Add(report);
            Sending?.Invoke(report);
            return Failure is Exception failure
                ? Task.FromException<InstallationAnswer>(failure)
                : Task.FromResult(new InstallationAnswer(LatestVersion));
        }
    }
}
