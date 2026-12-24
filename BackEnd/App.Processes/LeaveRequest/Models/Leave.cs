using App.Sdk;

namespace App.Processes.LeaveRequest
{
    /// <summary>
    /// The table process.LeaveRequest_Leave, made from this class: one row per process, its Id is the process's Id. Who asked
    /// and when are the process's own (App.Sdk.Tables.WorkflowInstance), so no column repeats them.
    /// To rename, change or remove a column, use Edit table (Data panel, right-click the table): it changes this class
    /// and writes the migration that changes the table on every database.
    /// </summary>
    [DataModel("1ceb6a7a-de86-4e8b-85d1-cc948bdbe231")]
    public sealed class Leave
    {
        public const int CheckNoteLength = 500;

        public Guid Id { get; set; }
        [References(typeof(LeaveType))] public Guid LeaveTypeId { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public decimal Days { get; set; }
        [MaxLength(CheckNoteLength)] public string? CheckNote { get; set; }
        [MaxLength(20)] public string? Outcome { get; set; } // "Accepted" or "Rejected"; empty until the manager decides
        public DateTime? UpdatedAt { get; set; }

        /// <summary>The leave's type (a navigation, never a column; LeaveTypeId holds its Id).</summary>
        public LeaveType LeaveType { get; set; } = null!;
    }
}
