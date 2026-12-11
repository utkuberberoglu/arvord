using App.Application.Features.Auth;
using App.Domain.Options;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;
using System.Threading.RateLimiting;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// The sign-in's tokens (ISignInTokens), sealed with ASP.NET Core Data Protection - the server's own keys
    /// (App_Data/keys; made and renewed by themselves, nobody writes one down), as ASP.NET Core Identity does. One purpose per
    /// kind, so an access token never works as a refresh token or a link. Inside: whose, their stamp, the use; Data
    /// Protection adds until when. Several servers need the same keys (a shared folder).
    /// </summary>
    public sealed class SignInTokens(IDataProtectionProvider protection) : ISignInTokens
    {
        private readonly Dictionary<TokenKind, ITimeLimitedDataProtector> protectors = Enum.GetValues<TokenKind>()
            .ToDictionary(kind => kind, kind => protection.CreateProtector("BPM.Auth." + kind).ToTimeLimitedDataProtector());

        public string Issue(TokenKind kind, Guid userId, string stamp, TokenUse use, TimeSpan life) =>
            protectors[kind].Protect($"{userId:N}|{stamp}|{use}", life);

        public TokenClaims? Read(TokenKind kind, string? token)
        {
            if (string.IsNullOrWhiteSpace(token))
                return null;
            try
            {
                var parts = protectors[kind].Unprotect(token.Trim(), out var expires).Split('|');
                return parts is [var id, var stamp, var useText] && Guid.TryParseExact(id, "N", out var userId)
                    && Enum.TryParse<TokenUse>(useText, out var use)
                    ? new TokenClaims(userId, stamp, use, expires)
                    : null;
            }
            catch (CryptographicException)
            {
                return null; // not ours, changed or expired
            }
        }
    }

    /// <summary>
    /// The sign-in attempts' limit (ISignInThrottle) in this server's memory: fixed one-minute windows per address and per
    /// address + e-mail. Behind a reverse proxy the address is the proxy's unless forwarded headers are set up.
    /// </summary>
    public sealed class SignInThrottle(IOptions<AuthOption> options) : ISignInThrottle, IDisposable
    {
        private readonly PartitionedRateLimiter<string> perAddress = Limiter(() => options.Value.AddressAttemptsPerMinute);
        private readonly PartitionedRateLimiter<string> perPerson = Limiter(() => options.Value.SignInAttemptsPerMinute);

        public bool TryTake(string? address, string who)
        {
            var from = string.IsNullOrEmpty(address) ? "-" : address;
            using var any = perAddress.AttemptAcquire(from);
            if (!any.IsAcquired)
                return false;
            using var one = perPerson.AttemptAcquire(from + "|" + who);
            return one.IsAcquired;
        }

        public void Dispose()
        {
            perAddress.Dispose();
            perPerson.Dispose();
        }

        private static PartitionedRateLimiter<string> Limiter(Func<int> permits) =>
            PartitionedRateLimiter.Create<string, string>(key => RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(1, permits()),
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    }
}
