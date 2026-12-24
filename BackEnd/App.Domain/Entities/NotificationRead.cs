using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// When a person last opened their notifications (user decision 2026-10-27); the ones after it are unread. The
    /// notifications themselves are not kept: they are worked out from the tickets' own rows (NotificationService). No
    /// UpdatedAt: Readat is the row's only changing value.
    /// </summary>
    public class NotificationRead
    {
        [Key]
        public Guid Userid { get; set; }
        public DateTime Readat { get; set; }
        public virtual User? User { get; set; }
    }
}
