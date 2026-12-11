using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// An address of a company - a customer's, a supplier's or our own (user decision 2026-10-26, Migrations/0026): Kind says
    /// what it is for (Billing, Shipping, Other), Label names it ("Head office", "Factory"), IsDefault is the one used for its
    /// kind when none is chosen (at most one per company and kind). The address itself is an <see cref="Address"/> row, which
    /// is never changed: a new address is a new row and this link moves to it, so documents keep the address they had.
    /// </summary>
    [DataModel("262a9d03-123e-4cc3-ba68-460084ebd8be"), Unique(nameof(CompanyId), nameof(AddressId), nameof(Kind))]
    public sealed class CompanyAddress
    {
        public Guid Id { get; set; }
        [References(typeof(Company))] public Guid CompanyId { get; set; }
        [References(typeof(Address))] public Guid AddressId { get; set; }
        public CompanyAddressKind Kind { get; set; }
        [MaxLength(100)] public string? Label { get; set; }
        public bool IsDefault { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }

    /// <summary>What a company's address is for (<see cref="CompanyAddress.Kind"/>).</summary>
    public enum CompanyAddressKind { Billing, Shipping, Other }
}
