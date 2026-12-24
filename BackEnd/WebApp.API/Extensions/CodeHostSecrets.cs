using App.Application.Features.CodeHosts;
using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// The code host's secret as the database keeps it (ICodeHostSecrets, 2026-12-10): sealed with ASP.NET Core Data Protection, the
    /// server's own keys in App_Data/keys - a copy of the database alone does not give it away. A server whose keys changed cannot
    /// read it: Company settings says so, and a new one is made there.
    /// </summary>
    public sealed class CodeHostSecrets(IDataProtectionProvider protection) : ICodeHostSecrets
    {
        private readonly IDataProtector protector = protection.CreateProtector("BPM.CodeHost.Secret");

        public string Protect(string secret) => protector.Protect(secret);

        public string? Unprotect(string protectedSecret)
        {
            try
            {
                return protector.Unprotect(protectedSecret);
            }
            catch (CryptographicException)
            {
                return null; // sealed with keys this server does not have
            }
        }
    }
}
