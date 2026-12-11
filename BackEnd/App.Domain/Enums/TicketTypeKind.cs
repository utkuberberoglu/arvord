namespace App.Domain.Enums
{
    /// <summary>
    /// What a ticket type is in the parent rule (TicketTypes.Kind; stored as its name, CHECK in AppDbContextSchema.cs): a
    /// sub-task's parent is a standard ticket, a standard ticket's parent is an epic, an epic has no parent. The
    /// types' names are the customer's (Story, Task, Bug...); the kind is what the code reads.
    /// </summary>
    public enum TicketTypeKind
    {
        Epic,
        Standard,
        SubTask
    }
}
