namespace App.Domain.Enums
{
    /// <summary>
    /// How often a scheduled start runs (TemplateWorkflowSchedules.Repeat; stored as its name, CHECK in AppDbContextSchema.cs),
    /// from its first run: once, every day at that time, every week on that weekday, every month on that day (the
    /// month's last day when it is shorter).
    /// </summary>
    public enum ScheduleRepeat
    {
        Once,
        Daily,
        Weekly,
        Monthly
    }
}
