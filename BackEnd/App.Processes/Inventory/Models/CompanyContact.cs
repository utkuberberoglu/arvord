using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A person at a company (user decision 2026-10-26, Migrations/0026): company ↔ contact, many to many, once per pair.
    /// JobTitle: the person's title there; IsPrimary: the company's main contact (at most one among those still there);
    /// LeftAt: when the person left (null: still there) - the link stays, so past documents keep their contact. A document's
    /// or an opportunity's contact must be a contact of its company: (CompanyId, ContactId) is their key to this table.
    /// </summary>
    [DataModel("0395a475-638e-4d82-963a-00a6cc09ed3b"), Unique(nameof(CompanyId), nameof(ContactId))]
    public sealed class CompanyContact
    {
        public Guid Id { get; set; }
        [References(typeof(Company))] public Guid CompanyId { get; set; }
        [References(typeof(Contact))] public Guid ContactId { get; set; }
        [MaxLength(100)] public string? JobTitle { get; set; }
        public bool IsPrimary { get; set; }
        public DateTime? LeftAt { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
