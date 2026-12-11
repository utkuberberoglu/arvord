using App.Domain.Enums;

namespace App.Domain.Entities
{
    /// <summary>
    /// A phone a person gets push notifications on (user decision 2026-10-28, the mobile app): the push token its app was
    /// given, written by the app after every sign-in and start, deleted on sign-out. Stamphash: the person's security
    /// stamp when it was written (PushTargets.StampHashOf) - once they sign out everywhere or change their password it no
    /// longer matches and the row stops counting. Updatedat: the last time the app wrote it.
    /// </summary>
    public class UserDevice
    {
        public Guid Id { get; set; }
        public Guid Userid { get; set; }
        public DevicePlatform Platform { get; set; }
        public string Token { get; set; } = string.Empty;
        public string Stamphash { get; set; } = string.Empty;
        public string? Appversion { get; set; }
        public DateTime Createdat { get; set; }
        public DateTime? Updatedat { get; set; }
        public virtual User? User { get; set; }
    }
}
