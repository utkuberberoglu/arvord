using App.Domain.Enums;
using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// One change of the administration (user decision 2026-10-07): who (an actor - a person), when (the rows of one
    /// save share the moment), which row of which table, what happened, and the changed columns as JSON
    /// {"Column": [old, new]}. Written only by the save itself (AuditDbContextInterceptor); never changed (a trigger
    /// refuses updates), deleted only when its retention ends (Audit:RetentionDays).
    /// </summary>
    public class AuditLog
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Actorid { get; set; }
        public DateTime Createdat { get; set; }
        public string Tablename { get; set; } = string.Empty;
        public Guid Rowid { get; set; }
        public AuditOperation Operation { get; set; }
        public string? Changes { get; set; }
    }
}
