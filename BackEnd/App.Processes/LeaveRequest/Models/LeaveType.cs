using App.Sdk;

namespace App.Processes.LeaveRequest
{
    /// <summary>
    /// The table process.LeaveRequest_LeaveType, made from this class: the kinds of leave a person can ask for. Its first rows
    /// come from Migrations/0001_LeaveTypes.sql.
    /// To rename, change or remove a column, use Edit table (Data panel, right-click the table): it changes this class
    /// and writes the migration that changes the table on every database.
    /// </summary>
    [DataModel("501e382d-5567-479f-8ef8-9a1cbebce07e")]
    public sealed class LeaveType
    {
        public Guid Id { get; set; }
        [MaxLength(100)] public string Name { get; set; } = "";
        public bool IsDeleted { get; set; } // removed from use: no longer a choice, the leaves that point to it keep it
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        /// <summary>The leaves of this type (a list, never a column).</summary>
        public List<Leave> Leaves { get; set; } = [];
    }
}
