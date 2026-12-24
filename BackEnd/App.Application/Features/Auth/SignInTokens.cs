namespace App.Application.Features.Auth
{
    /// <summary>What a token is for; a token of one kind never works as another.</summary>
    public enum TokenKind
    {
        /// <summary>Sent with every request (Authorization: Bearer); works for Auth:AccessMinutes.</summary>
        Access,
        /// <summary>Gets a new access token; the browser keeps it in a cookie, an app in its own safe storage.</summary>
        Refresh,
        /// <summary>A link to set the password (an invitation, a reset); stops once the password is set.</summary>
        Link,
        /// <summary>Between the password and the two-step code: a few minutes, for the code only.</summary>
        TwoFactor
    }

    /// <summary>
    /// Where the person signed in: a browser session that ends when it is closed (Auth:SessionHours without the page
    /// open), a browser kept signed in (Auth:RememberDays), or a mobile or desktop app (Auth:RefreshDays; the tokens in
    /// the answer, not a cookie). A refreshed token keeps its use.
    /// </summary>
    public enum TokenUse
    {
        Session,
        Remember,
        App
    }

    /// <summary>What a token says: whose, the person's security stamp then (a changed stamp ends it), its use, until when.</summary>
    public sealed record TokenClaims(Guid UserId, string Stamp, TokenUse Use, DateTimeOffset Expires);

    /// <summary>
    /// Makes and reads the sign-in's tokens (user decision 2026-10-27): sealed by the server's own keys, like ASP.NET Core
    /// Identity's - not stored anywhere, nothing to look up; a token is worth something only while the person's
    /// SecurityStamp is the one inside it. Only this API can read them; the apps treat them as plain text.
    /// Infrastructure: WebApp.API (Data Protection).
    /// </summary>
    public interface ISignInTokens
    {
        string Issue(TokenKind kind, Guid userId, string stamp, TokenUse use, TimeSpan life);

        /// <summary>The token's claims; null when it is not one of this kind, was changed or has expired.</summary>
        TokenClaims? Read(TokenKind kind, string? token);
    }
}
