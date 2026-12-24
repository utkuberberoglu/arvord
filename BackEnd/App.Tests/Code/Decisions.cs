using App.Sdk;

namespace App.Tests.Code.Decisions
{
    /// <summary>
    /// The tests' process whose own tables a page writes to ("Write to a table", FrontEnd/CLAUDE.md "Data panel"): a Decision
    /// holds its process - a reference to WorkflowInstance, named RequestId (the reference counts, not the name) - so the
    /// per-action "This process's row" can be written to it; a Remark holds none. This process's row written in the steps'
    /// Post-work needs no such column (its Id is the process's). Its design is made once per test API with this Id
    /// (CodedDesigns.DecisionsAsync): Start ("Send") -> Check -> Review -> Archive. Its code is only what the tests compile;
    /// what the page designer writes for it is read as text (Features/PageDesign/FieldToTableTests; one test there compiles
    /// what it wrote for TimeOff).
    /// </summary>
    [Process(DecisionsProcess.Id)]
    public sealed class DecisionsProcess : ProcessDefinition<DecisionsForm>
    {
        public const string Id = "26757357-3678-49df-acc1-3567db66f2c1";
    }

    public sealed class DecisionsForm
    {
    }

    /// <summary>
    /// A decision of one process: RequestId is the process it belongs to. Its columns take the fields the page designer writes
    /// to this process's row in the steps' Post-work (Features/PageDesign/FieldToTableTests): DayCount and Hours NOT NULL, Note not.
    /// </summary>
    [DataModel("98a1f0a1-9c42-44e2-aeb1-c77c155d6655")]
    public sealed class Decision
    {
        public Guid Id { get; set; }
        [References(typeof(App.Sdk.Tables.WorkflowInstance))] public Guid? RequestId { get; set; }
        public int DayCount { get; set; }
        public int Hours { get; set; }
        [MaxLength(200)] public string? Note { get; set; }
    }

    /// <summary>
    /// Who decided a process and when (Features/PageDesign/FieldToTableTests, the ready values and the Dropdown's column): DecidedById
    /// points to User and DecidedAt is a moment, both required; TicketId holds an Id of no table; PositionId points to Position.
    /// </summary>
    [DataModel("71935973-31c9-41df-8c49-d6afc7a036cb")]
    public sealed class Verdict
    {
        public Guid Id { get; set; }
        [References(typeof(App.Sdk.Tables.User))] public Guid DecidedById { get; set; }
        public DateTime DecidedAt { get; set; }
        public Guid? TicketId { get; set; }
        [References(typeof(App.Sdk.Tables.Position))] public Guid? PositionId { get; set; }
        [MaxLength(200)] public string? Note { get; set; }
    }

    /// <summary>
    /// A line of a decision, one per row of a grid (SDK 1.18; Features/PageDesign/GridToTableTests): RequestId says whose rows these
    /// are; Item is required, Quantity and Note are not.
    /// </summary>
    [DataModel("3f8a2c61-7d4e-4b9a-8e1c-5a6b7c8d9e0f")]
    public sealed class DecisionLine
    {
        public Guid Id { get; set; }
        [References(typeof(App.Sdk.Tables.WorkflowInstance))] public Guid RequestId { get; set; }
        [MaxLength(100)] public string Item { get; set; } = "";
        public int? Quantity { get; set; }
        [MaxLength(200)] public string? Note { get; set; }
    }

    /// <summary>A part of a decision, one per row of a grid - the refusals' table (Features/PageDesign/GridToTableTests).</summary>
    [DataModel("4a9b3d72-8e5f-4cab-9f2d-6b7c8d9e0f1a")]
    public sealed class DecisionPart
    {
        public Guid Id { get; set; }
        [References(typeof(App.Sdk.Tables.WorkflowInstance))] public Guid RequestId { get; set; }
        public int Quantity { get; set; }
        [MaxLength(200)] public string? Note { get; set; }
    }

    /// <summary>A remark that belongs to no process.</summary>
    [DataModel("dbdf0c87-54fc-4e66-adbf-8d667fdb202a")]
    public sealed class Remark
    {
        public Guid Id { get; set; }
        [MaxLength(200)] public string? Text { get; set; }
    }

    /// <summary>
    /// A leave as a developer's first process has it (Features/PageDesign/FieldToTableTests, a record file deleted and written
    /// new): FirstDay, LastDay and Days take fields; KindId and EmployeeId are required and nothing writes them.
    /// </summary>
    [DataModel("82d19f38-2d61-4d64-9b1e-dc805887813c")]
    public sealed class TimeOff
    {
        public Guid Id { get; set; }
        public DateTime FirstDay { get; set; }
        public DateTime LastDay { get; set; }
        public decimal Days { get; set; }
        public Guid KindId { get; set; }
        [References(typeof(App.Sdk.Tables.User))] public Guid EmployeeId { get; set; }
        public bool? IsAccepted { get; set; }
    }
}
