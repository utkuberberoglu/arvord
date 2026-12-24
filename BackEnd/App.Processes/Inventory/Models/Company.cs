using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A company we deal with: a customer, a supplier or both - or our own company (IsOwnCompany, exactly one; user decision
    /// 2026-10-26, Migrations/0026), so our addresses and people are kept the same way as everyone's. At least one of the three
    /// (the database checks). The code is unique among active companies. TaxNumber: its tax / VAT number, any country;
    /// TaxOffice: the tax office where a country asks for it (Turkiye...), empty elsewhere; its country is its billing
    /// address's. OwnerUserId: who looks after it (account manager or buyer). PaymentDays: the payment term usually agreed
    /// with it, in days (0: in advance or cash) - a document's own term is on the document; whether it is to be paid or
    /// collected is the document's side (a sale is collected, a purchase paid). PriceListId: the sale prices it gets.
    /// ParentCompanyId: its group's company. Its people are <see cref="CompanyContact"/>, its addresses <see cref="CompanyAddress"/>.
    /// </summary>
    [DataModel("abae2831-b894-49da-8084-2f19a7d6f85f")]
    public sealed class Company
    {
        public Guid Id { get; set; }
        [MaxLength(50)] public string Code { get; set; } = "";
        [MaxLength(200)] public string Name { get; set; } = "";
        public bool IsCustomer { get; set; }
        public bool IsSupplier { get; set; }
        [DefaultValue(false)] public bool IsOwnCompany { get; set; }
        [MaxLength(50)] public string? TaxNumber { get; set; }
        [MaxLength(100)] public string? TaxOffice { get; set; }
        [MaxLength(50)] public string? Phone { get; set; }
        [MaxLength(200)] public string? Email { get; set; }
        [MaxLength(200)] public string? Website { get; set; }
        [References(typeof(User))] public Guid? OwnerUserId { get; set; }
        public int? PaymentDays { get; set; }
        [References(typeof(PriceList))] public Guid? PriceListId { get; set; }
        [References(typeof(Company))] public Guid? ParentCompanyId { get; set; }
        [DefaultValue(false)] public bool IsDeleted { get; set; }
        /// <summary>When the row was added; the core sets it.</summary>
        public DateTime CreatedAt { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
