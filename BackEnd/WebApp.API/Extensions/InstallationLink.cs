using App.Application.Features.Installation;
using System.Net.Http.Json;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// The installation report's one call (IInstallationLink): a POST of the report to InstallationReportRules.Address,
    /// answered with the newest version. One try within InstallationReportRules.Timeout, no redirect followed, a small
    /// answer only; the server's own proxy (the system's settings) applies. InstallationReporter decides when; this only
    /// sends. The tests put a stand-in in its place (App.Testing/FakeInstallationLink).
    /// </summary>
    public sealed class InstallationLink : IInstallationLink, IDisposable
    {
        private readonly HttpClient http = new(new SocketsHttpHandler { AllowAutoRedirect = false })
        {
            Timeout = InstallationReportRules.Timeout,
            MaxResponseContentBufferSize = 4096
        };

        public async Task<InstallationAnswer> SendAsync(InstallationReport report, CancellationToken cancellation)
        {
            using var response = await http.PostAsJsonAsync(InstallationReportRules.Address, report, cancellation);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<InstallationAnswer>(cancellation) ?? new InstallationAnswer(null);
        }

        public void Dispose() => http.Dispose();
    }
}
