namespace App.Domain.Options
{
    /// <summary>
    /// The one address of this server - the customer's setting ("Server:Address" in appsettings.json, user decision
    /// 2026-11-05): people open the web pages there, the API answers there (under /api/), and the company's phone app is
    /// built with it (release/build-mobile.*). Nothing else gives the server's address. The rule for a good one is
    /// App.Application.Features.Info.ServerAddress.
    /// </summary>
    public class ServerOption
    {
        public const string Key = "Server";

        /// <summary>The older place of the same address (Frontend:Address, before 2026-11-05), read while Server:Address is not given.</summary>
        public const string OlderKey = "Frontend:Address";

        public string? Address { get; set; }
    }
}
