using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A possible customer not qualified yet (user decision 2026-10-26, Migrations/0028): a person, a company name or both,
    /// as they came (a fair, a call, the web) - not a company yet, so the companies are not filled with names nobody followed
    /// up. What it became is on it: ConvertedCompanyId, ConvertedContactId (a contact of that company) and
    /// ConvertedOpportunityId (an opportunity of that company); "converted" is worked out from them, not stored. DisqualifiedAt:
    /// when it was dropped (then it converted to nothing). Its calls and notes are <see cref="CompanyActivity"/> rows with its LeadId.
    /// </summary>
    [DataModel("15d8c49b-e5e9-408f-95f5-91115c568162")]
    public sealed class Lead
    {
        public Guid Id { get; set; }
        [MaxLength(100)] public string? FirstName { get; set; }
        [MaxLength(100)] public string? LastName { get; set; }
        [MaxLength(200)] public string? CompanyName { get; set; }
        [MaxLength(100)] public string? JobTitle { get; set; }
        [MaxLength(200)] public string? Email { get; set; }
        [MaxLength(50)] public string? Phone { get; set; }
        [References(typeof(LeadSource))] public Guid? LeadSourceId { get; set; }
        [References(typeof(User))] public Guid? OwnerUserId { get; set; }
        [References(typeof(Company))] public Guid? ConvertedCompanyId { get; set; }
        [References(typeof(Contact))] public Guid? ConvertedContactId { get; set; }
        [References(typeof(Opportunity))] public Guid? ConvertedOpportunityId { get; set; }
        public DateTime? DisqualifiedAt { get; set; }
        /// <summary>Soft delete: removed from use.</summary>
        [DefaultValue(false)] public bool IsDeleted { get; set; }
        /// <summary>When the row was added; the core sets it.</summary>
        public DateTime CreatedAt { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
