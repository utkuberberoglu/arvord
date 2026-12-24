using App.Application.Texts;
namespace App.Application.Features.Info
{
    /// <summary>
    /// The rule for the server's one address (Server:Address, App.Domain.Options.ServerOption), in one place: https, a name
    /// and an optional port, nothing after it - the web pages and the API sit at its root. The API's start, the sign-in
    /// links, GET api/Info (the web's notice and the phone's check) use it; release/build-mobile.* apply the same rule.
    /// </summary>
    public static class ServerAddress
    {
        public const string Example = "https://arvord.acme.com";

        /// <summary>The address as the clients compare it ("https://arvord.acme.com", no slash at the end), or why there is none.</summary>
        public static (string? Address, string? Problem) Check(string? text)
        {
            var value = text?.Trim() ?? string.Empty;
            if (value.Length == 0)
                return (null, Text.Of("installation.addressNotSet", new { example = Example }));
            if (!Uri.TryCreate(value, UriKind.Absolute, out var address) || string.IsNullOrEmpty(address.Host))
                return (null, Text.Of("installation.addressNotAddress", new { value, example = Example }));
            if (address.Scheme != Uri.UriSchemeHttps)
                return (null, Text.Of("installation.addressNotHttps", new { example = Example }));
            if (address.AbsolutePath != "/" || address.Query.Length > 0 || address.Fragment.Length > 0)
                return (null, Text.Of("installation.addressHasPath", new { example = Example }));
            return (address.GetLeftPart(UriPartial.Authority), null);
        }
    }
}
