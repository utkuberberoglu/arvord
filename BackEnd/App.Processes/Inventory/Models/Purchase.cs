using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A purchase from a supplier - its quote stage and its order (user decision 2026-10-26: one record, the process's steps
    /// say which stage it is in). Id = its process's request (WorkflowInstances.Id, foreign key in Migrations/0001): its
    /// number, date, who started it and whether it is finished are the request's, not copied here. The same shape as a sale
    /// (Migrations/0027): CurrencyId; ContactId - the supplier's person, a contact of that company; PaymentDays - the term
    /// agreed (to be paid); ValidUntil - until when the supplier's offer holds; ExternalReference - the supplier's own number
    /// for it. Where it is delivered is the default warehouse's address; purchases carry no warehouse column.
    /// </summary>
    [DataModel("54f2efec-5151-44f9-a39d-d0015cc7c045")]
    public sealed class Purchase
    {
        public Guid Id { get; set; }
        [References(typeof(Company))] public Guid CompanyId { get; set; }
        [References(typeof(Currency))] public Guid CurrencyId { get; set; }
        [References(typeof(Contact))] public Guid? ContactId { get; set; }
        public int? PaymentDays { get; set; }
        public DateTime? ValidUntil { get; set; }
        [MaxLength(100)] public string? ExternalReference { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
