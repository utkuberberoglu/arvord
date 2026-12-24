namespace App.Domain.Options
{
    /// <summary>
    /// A reverse proxy in front of the API (IIS ARR, nginx, a load balancer) - the customer's ("ReverseProxy" in
    /// appsettings.json). With it, the person's own address and https are read from the X-Forwarded-For /
    /// X-Forwarded-Proto headers the proxy adds: the sign-in limits and the sign-in events see the person, not the proxy.
    /// </summary>
    public class ReverseProxyOption
    {
        public const string Key = "ReverseProxy";
        /// <summary>
        /// The proxies' addresses ("10.0.0.5") or networks ("10.0.0.0/24"). Empty: no proxy - the connection's address is
        /// the person's, and those headers are never believed (anyone could send them).
        /// </summary>
        public List<string> Addresses { get; set; } = new();
    }
}
