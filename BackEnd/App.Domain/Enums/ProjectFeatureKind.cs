namespace App.Domain.Enums
{
    /// <summary>
    /// What a project turns on (ProjectFeatures.Feature; stored as its name, CHECK in AppDbContextSchema.cs; 2026-11-06, the
    /// work tracker at full parity): Backlog - the backlog page; Sprints - sprints planned in the backlog (a project with
    /// sprints works in Scrum, one without in Kanban: derived, no column); Estimation - story points on standard tickets.
    /// </summary>
    public enum ProjectFeatureKind
    {
        Backlog,
        Sprints,
        Estimation
    }

    /// <summary>Where a project template is offered (ProjectTemplates.Family): software teams' templates, or the business ones.</summary>
    public enum ProjectTemplateFamily
    {
        Software,
        Business
    }
}
