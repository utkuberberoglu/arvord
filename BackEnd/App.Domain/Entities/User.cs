using App.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Security.Cryptography;
namespace App.Domain.Entities
{

    public class User
    {
        [Key]
        public Guid Id { get; set; }
        /// <summary>The sign-in name (unique).</summary>
        public string Email { get; set; }
        /// <summary>Peppered PBKDF2 (Features/Auth/Passwords); null = no password yet (invited).</summary>
        public string? Passwordhash { get; set; }
        /// <summary>Random; changing it ends every session and link of the person (Features/Auth/SecurityStamps).</summary>
        public string Securitystamp { get; set; } = string.Empty;
        /// <summary>The two-step sign-in key, encrypted; null = two-step sign-in is off.</summary>
        public string? Authenticatorkey { get; set; }
        /// <summary>The unused recovery codes' hashes; null = none.</summary>
        public string? Recoverycodes { get; set; }
        /// <summary>What they say of themselves (Busy, Away); null: Available. The status others see is worked out (Features/Realtime/PresenceStatus).</summary>
        public Availability? Availability { get; set; }
        public string Firstname { get; set; }
        public string Lastname { get; set; }
        public Guid? Positionid { get; set; }

        /// <summary>Derived, never stored: a person is in the chart when they have a position.</summary>
        [NotMapped]
        public bool InChart => Positionid != null;
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        public DateTime? Updatedat { get; set; }
        /// <summary>The person's own picture (user decision 2026-10-29; set only by them on their Profile); null: their initials.</summary>
        public Guid? Photofileid { get; set; }
        public virtual UploadedFile? PhotoFile { get; set; }
        public virtual ICollection<Delegation> DelegationFromUsers { get; set; } = new List<Delegation>();
        public virtual ICollection<Department> Departments { get; set; } = new List<Department>();
        public virtual Position? Position { get; set; }
        public virtual ICollection<WorkflowInstance> WorkflowInstances { get; set; } = new List<WorkflowInstance>();
        /// <summary>The person's actor (same Id): what their actions point to.</summary>
        public virtual Actor? Actor { get; set; }

        /// <summary>A new random stamp: every session, refresh token and link the person had stops working.</summary>
        public void RenewSecurityStamp() => Securitystamp = NewSecurityStamp();

        public static string NewSecurityStamp() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    }
}
