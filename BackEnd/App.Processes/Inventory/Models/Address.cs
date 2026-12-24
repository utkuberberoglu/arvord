using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A postal address, anywhere in the world (user decisions 2026-10-26, Migrations/0023, 0026), kept in one table so
    /// whatever has an address points to it instead of carrying address columns of its own: a company - a customer, a
    /// supplier, our own - through <see cref="CompanyAddress"/>, a warehouse (<see cref="Warehouse.AddressId"/>; a factory's
    /// warehouse is the factory's address), a sale's billing and shipping address. A row is never changed: a new address is
    /// a new row, so what pointed to the old one keeps it. AddressLine: street, number, building...; Region: state, province
    /// or region; CountryId: its country (ISO list).
    /// </summary>
    [DataModel("e130c283-6760-4556-a17f-4fc298ff35fb")]
    public sealed class Address
    {
        /// <summary>The columns' lengths, the one place every form that writes an address checks against (Company, Warehouses).</summary>
        public const int LineLength = 400;
        /// <summary>District, City and Region.</summary>
        public const int PlaceLength = 100;
        public const int PostalCodeLength = 20;

        public Guid Id { get; set; }
        [MaxLength(LineLength)] public string AddressLine { get; set; } = "";
        [MaxLength(PlaceLength)] public string? District { get; set; }
        [MaxLength(PlaceLength)] public string? City { get; set; }
        [MaxLength(PlaceLength)] public string? Region { get; set; }
        [MaxLength(PostalCodeLength)] public string? PostalCode { get; set; }
        [References(typeof(Country))] public Guid CountryId { get; set; }
        /// <summary>When the row was added; the core sets it.</summary>
        public DateTime CreatedAt { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
