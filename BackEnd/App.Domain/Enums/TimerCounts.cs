namespace App.Domain.Enums
{
    /// <summary>
    /// What a step's timer counts (TemplateWorkflowSteps.TimerCounts; stored as its name, CHECK in AppDbContextSchema.cs; user
    /// decision 2026-11-15): Clock - the time as it passes (the default, as every timer before it); WorkingTime - the
    /// company's working time only (the business calendar: its working week, without its holidays).
    /// </summary>
    public enum TimerCounts
    {
        Clock,
        WorkingTime
    }
}
