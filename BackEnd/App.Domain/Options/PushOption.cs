namespace App.Domain.Options
{
    /// <summary>
    /// Push notifications to the phones - the customer's ("Push" in appsettings.json; the defaults here apply without it).
    /// The keys are not settings: Apple's (apns.p8 + apns.json) and Google's (fcm.json, the Firebase service account) are
    /// files in App_Data/push; without them nothing is pushed (Mobile/README.md says how to get them).
    /// </summary>
    public class PushOption
    {
        public const string Key = "Push";
        /// <summary>An HTTP proxy the server reaches Apple and Google through (e.g. http://proxy.local:8080); empty: directly.</summary>
        public string? Proxy { get; set; }
    }
}
