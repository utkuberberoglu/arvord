namespace App.Domain.Enums
{
    /// <summary>
    /// A started process's life (WorkflowInstances.Status; stored as its name, CHECK in
    /// AppDbContextSchema.cs). Written only by the engine: Running while an open task is left, Completed
    /// when none is. There is no "rejected" outcome: what happened is read from the process itself.
    /// Cancelled: an administrator cancelled it (Administration → Requests; WorkflowEngine.CancelAsync).
    /// </summary>
    public enum InstanceStatus
    {
        Running,
        Completed,
        Cancelled
    }
}
