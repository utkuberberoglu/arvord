using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>
    /// An opportunity moved into a stage (user decision 2026-10-26, Migrations/0028): which stage, who moved it, when. Written
    /// once, never changed; the first row is where it started. From these: when it was won or lost, how long it spent in each
    /// stage, how the pipeline moves.
    /// </summary>
    [DataModel("07f09354-b136-43b4-b46b-2ded53fba33c")]
    public sealed class OpportunityStageChange
    {
        public Guid Id { get; set; }
        [References(typeof(Opportunity))] public Guid OpportunityId { get; set; }
        [References(typeof(OpportunityStage))] public Guid OpportunityStageId { get; set; }
        [References(typeof(User))] public Guid UserId { get; set; }
        public DateTime ChangedAt { get; set; }
    }
}
