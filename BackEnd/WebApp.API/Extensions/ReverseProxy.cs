using App.Domain.Options;
using Microsoft.AspNetCore.HttpOverrides;
using System.Net;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// Behind a reverse proxy the request comes from the proxy: its forwarded headers say who really asked and over what.
    /// Believed only from the proxies the customer lists (ReverseProxy:Addresses); without the list nothing changes.
    /// </summary>
    public static class ReverseProxy
    {
        public static WebApplication UseReverseProxy(this WebApplication app)
        {
            var addresses = app.Configuration.GetSection(ReverseProxyOption.Key).Get<ReverseProxyOption>()?.Addresses ?? [];
            // ASP.NET believes every sender when both lists are empty, so the middleware runs only with a list.
            if (addresses.Count == 0)
                return app;

            var options = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto };
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();
            foreach (var address in addresses.Select(a => a.Trim()))
            {
                var slash = address.IndexOf('/');
                if (slash < 0)
                    options.KnownProxies.Add(IPAddress.Parse(address));
                else
                    options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse(address[..slash]), int.Parse(address[(slash + 1)..])));
            }
            return (WebApplication)app.UseForwardedHeaders(options);
        }
    }
}
