using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Options;
using Microsoft.Extensions.Options;
using System.Text.Json.Serialization;

namespace App.Application.Features.Auth
{
    /// <summary>
    /// A signed-in session's tokens. AccessToken goes with every request (Authorization: Bearer), for ExpiresIn seconds.
    /// RefreshToken gets the next ones (POST api/Auth/Refresh); a browser gets it in an HttpOnly cookie instead and sees
    /// null here. NeedsCode: the password was right and the two-step code comes next, with Ticket (no tokens yet).
    /// </summary>
    public record SignInDto
    {
        /// <summary>Who signed in (null until the two-step code).</summary>
        public Guid? UserId { get; set; }
        public string? AccessToken { get; set; }
        public int ExpiresIn { get; set; }
        public string? RefreshToken { get; set; }
        public bool NeedsCode { get; set; }
        public string? Ticket { get; set; }
        /// <summary>Where the session lives (the API moves a browser's refresh token into the cookie).</summary>
        [JsonIgnore]
        public TokenUse Use { get; set; }
        [JsonIgnore]
        public DateTimeOffset RefreshExpires { get; set; }
    }

    /// <summary>Where a sign-in attempt came from, for its event and the attempts' limit.</summary>
    public sealed record SignInClient(string? Address, string? Device);

    /// <summary>Opens sessions (their tokens and lifetimes) and writes the events; the one place for both.</summary>
    public sealed class Sessions(ISignInTokens tokens, IOptions<AuthOption> options)
    {
        public AuthOption Options => options.Value;

        public SignInDto Open(Guid userId, string stamp, TokenUse use)
        {
            var access = TimeSpan.FromMinutes(Math.Max(1, Options.AccessMinutes));
            var refresh = RefreshLife(use);
            return new SignInDto
            {
                UserId = userId,
                AccessToken = tokens.Issue(TokenKind.Access, userId, stamp, use, access),
                ExpiresIn = (int)access.TotalSeconds,
                RefreshToken = tokens.Issue(TokenKind.Refresh, userId, stamp, use, refresh),
                Use = use,
                RefreshExpires = DateTimeOffset.UtcNow.Add(refresh)
            };
        }

        public TimeSpan RefreshLife(TokenUse use) => use switch
        {
            TokenUse.Remember => TimeSpan.FromDays(Math.Max(1, Options.RememberDays)),
            TokenUse.App => TimeSpan.FromDays(Math.Max(1, Options.RefreshDays)),
            _ => TimeSpan.FromHours(Math.Max(1, Options.SessionHours))
        };

        public TimeSpan LinkLife => TimeSpan.FromHours(Math.Max(1, Options.LinkHours));

        public static SignInEvent Event(SignInKind kind, Guid? userId, string? email, SignInClient? client, SignInFailure? reason = null) => new()
        {
            Id = Guid.NewGuid(),
            Userid = userId,
            Email = userId is null ? Cut(email, 256) ?? string.Empty : null,
            Kind = kind,
            Reason = reason,
            Ipaddress = Cut(client?.Address, 45),
            Useragent = Cut(client?.Device, 400),
            Createdat = DateTime.UtcNow
        };

        private static string? Cut(string? text, int length) =>
            string.IsNullOrEmpty(text) ? null : text.Length <= length ? text : text[..length];
    }
}
