using App.Domain.Enums;
using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// One sign-in, sign-out, refused attempt, lockout or password / two-step change (user decision 2026-10-27).
    /// A lockout is not stored anywhere else: it is worked out from these rows (Features/Auth/Lockout). Either the
    /// person (Userid) or, when nobody has the e-mail, the e-mail that was typed. Never changed (a trigger refuses
    /// updates); deleted only when Auth:SignInRetentionDays ends, keeping the rows a person's state depends on.
    /// </summary>
    public class SignInEvent
    {
        [Key]
        public Guid Id { get; set; }
        public Guid? Userid { get; set; }
        public string? Email { get; set; }
        public SignInKind Kind { get; set; }
        public SignInFailure? Reason { get; set; }
        public string? Ipaddress { get; set; }
        public string? Useragent { get; set; }
        public DateTime Createdat { get; set; }
        public virtual User? User { get; set; }
    }
}
