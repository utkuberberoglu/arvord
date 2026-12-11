using App.Application.Features.Auth;
using App.Application.Features.Push;
using App.Domain.Options;
using Microsoft.Extensions.Options;

namespace App.Application.Features.Info
{
    /// <summary>
    /// What a mobile or desktop app asks before signing in (GET api/Info, open to anyone; user decision 2026-10-28):
    /// which product version this server runs, the oldest app version it still works with (an older one asks to be
    /// updated), the version of the contract between the web pages and the app (AppBridge), and whether it sends pushes
    /// (if not, the app does not ask for the notification permission), and the largest file an upload may be
    /// (Files:MaxBytes - the app refuses a larger one before sending it). The company's name is the app's own (its build).
    /// Address is the server's one address (Server:Address, ServerAddress) or null with AddressProblem saying what to fill
    /// in: the web shows it on the sign-in page and to administrators, the phone when it differs from the address it was
    /// built with. NeedsAdministrator: a new installation with nobody to sign in - the sign-in page opens the setup page
    /// (ISetupGate); MinPasswordLength: the shortest password taken, said on the pages that set one.
    /// </summary>
    public record InfoDto
    {
        public string Version { get; set; } = string.Empty;
        public string OldestApp { get; set; } = string.Empty;
        public int Bridge { get; set; }
        public bool Push { get; set; }
        public long MaxFileBytes { get; set; }
        public string? Address { get; set; }
        public string? AddressProblem { get; set; }
        public bool NeedsAdministrator { get; set; }
        public int MinPasswordLength { get; set; }
    }

    /// <summary>The installed product's version (the package's release/version.txt); "development" when run from the repo.</summary>
    public interface IProductVersion
    {
        string Current { get; }
    }

    public interface IInfoService
    {
        ServiceResult<InfoDto> Get();
    }

    public sealed class InfoService(IProductVersion version, IPush push, IOptions<FileOption> files, IOptions<ServerOption> server,
        ISetupGate setup, IPasswords passwords) : IInfoService
    {
        /// <summary>The oldest app this server works with: raised only when the API stops answering an older app (it grows by adding).</summary>
        public const string OldestApp = "1.0.0";

        /// <summary>
        /// The web pages' contract with the app (FrontEnd/ts/app-bridge.ts and Mobile/lib/web/bridge.dart say the same
        /// number): raised when a message changes; a new message alone keeps it.
        /// </summary>
        public const int Bridge = 1;

        public ServiceResult<InfoDto> Get()
        {
            var (address, problem) = ServerAddress.Check(server.Value.Address);
            return ServiceResult<InfoDto>.Success(new InfoDto
            {
                Version = version.Current,
                OldestApp = OldestApp,
                Bridge = Bridge,
                Push = push.IsOn,
                MaxFileBytes = files.Value.MaxBytes,
                Address = address,
                AddressProblem = problem,
                NeedsAdministrator = setup.IsOpen,
                MinPasswordLength = passwords.MinLength
            });
        }
    }
}
