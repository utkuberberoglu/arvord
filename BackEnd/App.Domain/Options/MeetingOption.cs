namespace App.Domain.Options
{
    /// <summary>
    /// The meetings' settings - the customer's ("Meetings" in appsettings.json; the defaults here apply without it). The
    /// API runs the media server (LiveKit) itself (user decision 2026-10-15): it starts it with the API and stops it with
    /// it, so restarting the API drops the meetings for a moment (the browsers join again by themselves). People's
    /// browsers reach it through the API for signaling and directly on the media ports - open those in the firewall.
    /// </summary>
    public class MeetingOption
    {
        public const string Key = "Meetings";
        /// <summary>The API runs the media server (false: no meetings on this server).</summary>
        public bool Run { get; set; } = true;
        /// <summary>The media server's program, from the content root (release\download-livekit.ps1 puts it there).</summary>
        public string ServerPath { get; set; } = "livekit/livekit-server.exe";
        /// <summary>Its signaling port on this machine; only the API connects to it.</summary>
        public int Port { get; set; } = 7880;
        /// <summary>Media over TCP, when UDP does not get through: open it in the firewall.</summary>
        public int RtcTcpPort { get; set; } = 7881;
        /// <summary>Media over UDP: open this range in the firewall.</summary>
        public int RtcPortStart { get; set; } = 50000;
        public int RtcPortEnd { get; set; } = 60000;
        /// <summary>The address people's machines reach this server on; empty: the server's own addresses (a company network).</summary>
        public string? NodeIp { get; set; }
        /// <summary>A meeting nobody is in ends this many minutes after the last one left.</summary>
        public int EmptyMinutes { get; set; } = 5;

        /// <summary>
        /// The media server's own TURN relay (user decision 2026-10-28, for phones on mobile networks and strict firewalls
        /// that block the media ports): off unless TurnDomain and a port are set. TurnUdpPort (e.g. 3478) needs only the
        /// port open; TurnTlsPort (e.g. 5349, or 443 on an address of its own) also needs the domain's certificate and key as
        /// PEM files (TurnCertFile, TurnKeyFile, from the content root or absolute).
        /// </summary>
        public string? TurnDomain { get; set; }
        public int TurnUdpPort { get; set; }
        public int TurnTlsPort { get; set; }
        public string? TurnCertFile { get; set; }
        public string? TurnKeyFile { get; set; }
    }
}
