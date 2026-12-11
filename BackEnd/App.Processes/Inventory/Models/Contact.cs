using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A person we deal with at a customer, a supplier or our own company (user decision 2026-10-26, Migrations/0026). A
    /// person may work with several companies, and leave one: which, with what title, is <see cref="CompanyContact"/> - not
    /// stored here. Email and Phone are the person's own (a company's general ones are on Company).
    /// </summary>
    [DataModel("132e413a-912c-4276-a13a-cd6892ca636b")]
    public sealed class Contact
    {
        public Guid Id { get; set; }
        [MaxLength(100)] public string? FirstName { get; set; }
        [MaxLength(100)] public string LastName { get; set; } = "";
        [MaxLength(200)] public string? Email { get; set; }
        [MaxLength(50)] public string? Phone { get; set; }
        /// <summary>Soft delete: removed from use (kept for what points to it).</summary>
        [DefaultValue(false)] public bool IsDeleted { get; set; }
        /// <summary>When the row was added; the core sets it.</summary>
        public DateTime CreatedAt { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
