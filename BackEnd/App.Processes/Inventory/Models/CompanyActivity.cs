using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A call, a visit, an email, a note or a task with a company - a customer or a supplier - or with a lead not converted
    /// yet (user decision 2026-10-26, Migrations/0029): one small table, not a table per kind. ActivityTypeId: what it is;
    /// CompanyId or LeadId: with whom (at least one); ContactId: the company's person (a contact of that company);
    /// OpportunityId: the opportunity it is about (one of that company's); UserId: who does it; DueAt: when it is planned
    /// (null: not planned); DoneAt: when it was done (null: not yet). Meetings held in the product's chat are not copied here.
    /// </summary>
    [DataModel("9f94f05f-65b6-467f-bde4-a852e398c1b3")]
    public sealed class CompanyActivity
    {
        public Guid Id { get; set; }
        [References(typeof(ActivityType))] public Guid ActivityTypeId { get; set; }
        [References(typeof(Company))] public Guid? CompanyId { get; set; }
        [References(typeof(Lead))] public Guid? LeadId { get; set; }
        [References(typeof(Contact))] public Guid? ContactId { get; set; }
        [References(typeof(Opportunity))] public Guid? OpportunityId { get; set; }
        [References(typeof(User))] public Guid UserId { get; set; }
        [MaxLength(200)] public string Subject { get; set; } = "";
        public string? Note { get; set; }
        public DateTime? DueAt { get; set; }
        public DateTime? DoneAt { get; set; }
        /// <summary>Soft delete: removed from use.</summary>
        [DefaultValue(false)] public bool IsDeleted { get; set; }
        /// <summary>When the row was added; the core sets it.</summary>
        public DateTime CreatedAt { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
