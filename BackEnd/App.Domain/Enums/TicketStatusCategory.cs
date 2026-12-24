namespace App.Domain.Enums
{
    /// <summary>
    /// The three fixed groups a ticket status belongs to (TicketStatuses.Category; stored as its name, CHECK in
    /// AppDbContextSchema.cs). The statuses' names are the customer's (To Do, In Review, Won't do...); "is it finished" is read
    /// from the category: Done.
    /// </summary>
    public enum TicketStatusCategory
    {
        ToDo,
        InProgress,
        Done
    }
}
