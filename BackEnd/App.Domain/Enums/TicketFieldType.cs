namespace App.Domain.Enums
{
    /// <summary>
    /// A custom field's type (TicketFields.DataType): which of the value row's typed columns holds its value
    /// (ProjectTicketFieldValues). A field that has values keeps its type.
    /// </summary>
    public enum TicketFieldType
    {
        Text,
        Number,
        Date,
        Bool,
        Option,
        User
    }
}
