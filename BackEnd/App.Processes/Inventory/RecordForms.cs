namespace App.Processes.Inventory
{
    /// <summary>
    /// The package's record forms (Item, Company: one record by its code, saved as the form shows it). A code that is a record
    /// already saves only the form that was opened for it: the form's hidden "opened" field holds the record's Id, which its
    /// Code list fills in when the record is chosen (and a row's Edit, which chooses it). A code typed over an empty form - or
    /// over another record's form - would write that form over the record and wipe what it holds, so its Save is refused.
    /// Pure rules, no data.
    /// </summary>
    public static class RecordForms
    {
        /// <summary>What the Code list puts in the form's opened field when a record is chosen: the record's Id.</summary>
        public static string Opened(Guid id) => id.ToString("D");

        /// <summary>Whether the form on the page was opened for this record (its opened field holds the record's Id).</summary>
        public static bool IsOpened(string? opened, Guid id) => Guid.TryParse(opened?.Trim(), out var shown) && shown == id;
    }
}
