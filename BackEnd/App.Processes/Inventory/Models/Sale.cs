using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A sale to a customer - its quote stage and its order (user decision 2026-10-26: one record, the process's steps say
    /// which stage it is in). Id = its process's request (WorkflowInstances.Id, foreign key in Migrations/0001): its number,
    /// date, who started it and whether it is finished are the request's, not copied here. The same shape as a purchase
    /// (Migrations/0027): CurrencyId; ContactId - the customer's person, a contact of that company; PaymentDays - the term
    /// agreed (to be collected); ValidUntil - until when our quote holds; ExternalReference - the customer's own order number;
    /// BillingAddressId and ShippingAddressId - the addresses for this sale (address rows never change, so they stay as they
    /// were); OpportunityId - the opportunity it came from (Migrations/0028).
    /// </summary>
    [DataModel("3f6c2a91-5d84-4e2b-9c07-8a1e5b6d4f23")]
    public sealed class Sale
    {
        public Guid Id { get; set; }
        [References(typeof(Company))] public Guid CompanyId { get; set; }
        [References(typeof(Currency))] public Guid CurrencyId { get; set; }
        [References(typeof(Contact))] public Guid? ContactId { get; set; }
        public int? PaymentDays { get; set; }
        public DateTime? ValidUntil { get; set; }
        [MaxLength(100)] public string? ExternalReference { get; set; }
        [References(typeof(Address))] public Guid? BillingAddressId { get; set; }
        [References(typeof(Address))] public Guid? ShippingAddressId { get; set; }
        [References(typeof(Opportunity))] public Guid? OpportunityId { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
