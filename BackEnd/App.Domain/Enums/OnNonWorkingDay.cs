namespace App.Domain.Enums
{
    /// <summary>
    /// What a scheduled start does when a run falls on a day that is not a working day in the business calendar
    /// (TemplateWorkflowSchedules.OnNonWorkingDay; stored as its name, CHECK in AppDbContextSchema.cs; user decision
    /// 2026-11-15): Run - at its time anyway (the default, as every schedule before it); NextWorkday - at the same time on
    /// the next working day; Skip - that run does not happen.
    /// </summary>
    public enum OnNonWorkingDay
    {
        Run,
        NextWorkday,
        Skip
    }
}
