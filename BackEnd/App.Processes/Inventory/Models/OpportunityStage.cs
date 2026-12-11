using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A stage of the sales pipeline (user decision 2026-10-26, Migrations/0028), in SortOrder: Kind says whether an
    /// opportunity there is still Open, Won or Lost - so won and lost are worked out from the stage, not stored on the
    /// opportunity; DefaultProbability is the probability an opportunity gets when it moves here (0-100). One pipeline; the
    /// name is unique among the stages not deleted.
    /// </summary>
    [DataModel("6b1998bd-ee6c-4c0c-abb2-22ef3934ecb2")]
    public sealed class OpportunityStage
    {
        public Guid Id { get; set; }
        [MaxLength(100)] public string Name { get; set; } = "";
        public int SortOrder { get; set; }
        public OpportunityStageKind Kind { get; set; }
        public int? DefaultProbability { get; set; }
        /// <summary>Soft delete: removed from use (kept for the opportunities that were there); its name is free again.</summary>
        [DefaultValue(false)] public bool IsDeleted { get; set; }
        /// <summary>When the row was added; the core sets it.</summary>
        public DateTime CreatedAt { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }

    /// <summary>What a stage means for an opportunity there (<see cref="OpportunityStage.Kind"/>).</summary>
    public enum OpportunityStageKind { Open, Won, Lost }
}
