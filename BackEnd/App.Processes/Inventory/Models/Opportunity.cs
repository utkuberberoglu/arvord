using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A possible sale to a company (user decision 2026-10-26, Migrations/0028): what (Title), with whom (CompanyId; ContactId
    /// a contact of that company), who follows it (OwnerUserId), where it stands (OpportunityStageId), how much it may bring
    /// (EstimatedAmount in CurrencyId; a currency when an amount is given), how likely (Probability 0-100, the stage's by
    /// default), when it may close (ExpectedCloseDate), where it came from (LeadSourceId), why it was lost
    /// (OpportunityLostReasonId). Not stored, worked out: won or lost (its stage's kind), when it closed and how long it spent
    /// in each stage (<see cref="OpportunityStageChange"/>), what it brought (its sales, Sale.OpportunityId).
    /// </summary>
    [DataModel("a1d615e8-be59-4d4e-873b-503431fb9f36")]
    public sealed class Opportunity
    {
        public Guid Id { get; set; }
        [MaxLength(200)] public string Title { get; set; } = "";
        [References(typeof(Company))] public Guid CompanyId { get; set; }
        [References(typeof(Contact))] public Guid? ContactId { get; set; }
        [References(typeof(User))] public Guid OwnerUserId { get; set; }
        [References(typeof(OpportunityStage))] public Guid OpportunityStageId { get; set; }
        [Precision(18, 4)] public decimal? EstimatedAmount { get; set; }
        [References(typeof(Currency))] public Guid? CurrencyId { get; set; }
        public int? Probability { get; set; }
        public DateTime? ExpectedCloseDate { get; set; }
        [References(typeof(LeadSource))] public Guid? LeadSourceId { get; set; }
        [References(typeof(OpportunityLostReason))] public Guid? OpportunityLostReasonId { get; set; }
        /// <summary>Soft delete: removed from use.</summary>
        [DefaultValue(false)] public bool IsDeleted { get; set; }
        /// <summary>When the row was added; the core sets it.</summary>
        public DateTime CreatedAt { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
