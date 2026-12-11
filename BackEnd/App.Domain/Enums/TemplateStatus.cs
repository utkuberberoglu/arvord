namespace App.Domain.Enums
{
    /// <summary>
    /// A process's life (TemplateWorkflows.Status; stored as its name, CHECK in AppDbContextSchema.cs): whether it
    /// takes new requests - an administrator's decision, not derivable. Which version they start on is the
    /// version's own row (TemplateWorkflowVersions.IsActive). Not a request's status (<see cref="InstanceStatus"/>):
    /// two concepts, two enums. Changed only by DesignVersions.SetStateAsync.
    /// </summary>
    public enum TemplateStatus
    {
        /// <summary>Never live: being designed (versions may be saved); no version is chosen, no request starts.</summary>
        OnDesign,
        /// <summary>New requests start on the chosen version.</summary>
        Active,
        /// <summary>Stopped: no new request; the chosen version stays chosen, running requests finish.</summary>
        Passive
    }
}
