using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A country (user decision 2026-10-26, Migrations/0026): Code is its ISO 3166-1 alpha-2 code (TR, US, CN...), unique;
    /// the whole ISO list is written once by the migration. An address points to its country (<see cref="Address.CountryId"/>);
    /// a company's country is its billing address's, not stored again.
    /// </summary>
    [DataModel("80d3aae1-e223-40fe-84f2-1719bd2c6b17"), Unique(nameof(Code))]
    public sealed class Country
    {
        public Guid Id { get; set; }
        [MaxLength(2)] public string Code { get; set; } = "";
        [MaxLength(100)] public string Name { get; set; } = "";
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
