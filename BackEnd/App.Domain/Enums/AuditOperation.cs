namespace App.Domain.Enums
{
    /// <summary>What happened to a row (AuditLogs.Operation; stored as its name, CHECK in AppDbContextSchema.cs).</summary>
    public enum AuditOperation
    {
        Added,
        Modified,
        Deleted
    }
}
