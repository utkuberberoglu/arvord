using App.Sdk;

namespace App.Processes.LeaveRequest2
{
    /// <summary>
    /// A table of the process: process.LeaveRequest2_LeaveTypes, made (and extended) when the API starts.
    /// Add columns and relations here: [References(typeof(...))] on a Guid ...Id column, [MaxLength],
    /// [Precision], [Index], [Unique], [Required]; NULL follows the C# type (int? / string? allow it).
    /// Dropping or changing a column is a migration file (Data panel → right-click the table).
    /// </summary>
    [DataModel("910678d3-14a0-43a6-92a3-c9524ace2d1e")]
    public sealed class LeaveTypes
    {
        public Guid Id { get; set; }
        public string LeaveType { get; set; } = "";
        public List<Leave> leaves { get; set; } = [];
    }
}
