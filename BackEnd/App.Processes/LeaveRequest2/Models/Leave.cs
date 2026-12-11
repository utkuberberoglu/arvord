using App.Sdk;

namespace App.Processes.LeaveRequest2
{
    /// <summary>
    /// A table of the process: process.LeaveRequest2_Leave, made (and extended) when the API starts.
    /// Add columns and relations here: [References(typeof(...))] on a Guid ...Id column, [MaxLength],
    /// [Precision], [Index], [Unique], [Required]; NULL follows the C# type (int? / string? allow it).
    /// Dropping or changing a column is a migration file (Data panel → right-click the table).
    /// </summary>
    [DataModel("05a8eadb-3d2d-4cb0-b85a-97b5a6f4ece8")]
    public sealed class Leave
    {
        public Guid Id { get; set; }
        public DateTime LeaveStart { get; set; }
        public DateTime LeaveEnd { get; set; }
        public Guid LeaveTypesId { get; set; }
        public LeaveTypes leaveType { get; set; } = null!;
        public bool? IsAccepted { get; set; }
        public decimal LeaveDaysCount { get; set; }
        [References(typeof(App.Sdk.Tables.User))] public Guid EmployeeId { get; set; }
    }
}
