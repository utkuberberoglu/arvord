using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>
    /// An item's files, in order (until 2026-10-26 ItemImage - same model GUID, the table renamed in Migrations/0022): Kind
    /// says what it is - an Image (the first, lowest SortOrder, is its main image, shown in the lists) or a Document (a
    /// datasheet, a drawing...). One table for both, so a file is linked to an item in one place. The file itself is the
    /// product's (Files); who may see it is whoever may see the item - its lists give the links.
    /// </summary>
    [DataModel("5b8e2f0a-7c41-4d6e-9a3b-2e1f8c7d6a59"), Unique(nameof(ItemId), nameof(FileId))]
    public sealed class ItemFile
    {
        public Guid Id { get; set; }
        [References(typeof(Item))] public Guid ItemId { get; set; }
        [References(typeof(UploadedFile))] public Guid FileId { get; set; }
        [DefaultValue(ItemFileKind.Image)] public ItemFileKind Kind { get; set; }
        public int SortOrder { get; set; }
        /// <summary>When the row was last updated (null: never); the core sets it.</summary>
        public DateTime? UpdatedAt { get; set; }
    }

    /// <summary>What an item's file is (<see cref="ItemFile.Kind"/>).</summary>
    public enum ItemFileKind { Image, Document }
}
