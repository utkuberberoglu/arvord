using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A barcode of an item (user decision 2026-10-26, Migrations/0022): an item may have several; a barcode is one item's
    /// (unique across all). UnitOfMeasureId: the unit the barcode stands for - a box's barcode - and then one of the item's
    /// other units (<see cref="ItemUnitConversion"/>; the key (ItemId, UnitOfMeasureId) checks it); null: the item's own unit.
    /// </summary>
    [DataModel("c4d49a71-2da0-4686-aa10-57f6cdfdc961"), Unique(nameof(Barcode))]
    public sealed class ItemBarcode
    {
        public Guid Id { get; set; }
        [References(typeof(Item))] public Guid ItemId { get; set; }
        [MaxLength(50)] public string Barcode { get; set; } = "";
        [References(typeof(UnitOfMeasure))] public Guid? UnitOfMeasureId { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
