using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// The inventory and trade package's shared data (SDK 1.14 data module): items and the unit each is counted in (UnitOfMeasure; every quantity is in it, with decimals), their brands (Brand), their lots and serial numbers (ItemLot; which went to a production, ProductionItemPart.ItemLotId, and to a customer, ItemLotDelivery), the repairs of the products brought back (Repair, its faults RepairFault and the parts taken for it RepairPart, reasons RepairReason), their recipes (ItemRecipe + ItemRecipeLine:
    /// Item ↔ Item through a recipe) and their alternates (Item ↔ Item, ItemAlternate), the item card's master data (ItemUnitConversion, ItemBarcode, TaxRate, PriceList + ItemPrice, ItemReorderLevel, ItemFile), warehouses (Warehouse) with their types (WarehouseType) and addresses (Address: anywhere in the world, Country), companies - customers, suppliers and our own - with their people (Contact, CompanyContact) and addresses (CompanyAddress), currencies (Currency), leads, opportunities and their stages (Lead, Opportunity, OpportunityStage...), activities with companies (CompanyActivity), each item's shelf in each (Stock, Ready only) and the transfers between them (StockTransfer + StockTransferLine), receipts and deliveries per step (PurchaseReceipt, SaleDelivery), supplier prices (SupplierPrice), purchases and sales on one ground, and productions (with what each was sent, ProductionItemPart, and its logs - who made how many, how fast - ProductionLog). Its tables are its
    /// models' names in the process schema (process.Item, process.Stock...; a module's tables carry no owner's name); every
    /// process of the package reads and writes them, stock only through <see cref="StockBook"/>. Models/ holds the tables, Migrations/ the rules the database keeps (checks, keys),
    /// Styles/trade.css the few styles every page of the package shares. The rules the package's pages share are here too, each in one place: where a process is
    /// (<see cref="WhereItIs"/>, the state words <see cref="TradeState"/>), an order's progress (<see cref="OrderProgress"/>), a supplier's price for a quantity
    /// (<see cref="SupplierPrices"/>) and its one writer (<see cref="QuotedPrices"/>), an item's suppliers for a reorder (<see cref="SupplierOffers"/>), money and
    /// totals (<see cref="Money"/>), quantities (<see cref="ItemLines"/>), an item chosen on a lines table's row (<see cref="ItemChoices"/>), the warehouses'
    /// numbers (<see cref="WarehouseStock"/>), what stops a removal (<see cref="RemoveFromUse"/>), reorder suggestions (<see cref="Reordering"/>), an item's
    /// history (<see cref="ItemMoves"/>), the production runs (<see cref="ProductionLogBook"/>), a company's people and addresses (<see cref="CompanyRecords"/>),
    /// the reports' Period (<see cref="ReportPeriod"/>), the company's clock (<see cref="CompanyClock"/>) and the record forms' guard (<see cref="RecordForms"/>).
    /// </summary>
    [DataModule("0c90e433-93c9-4615-97d9-c707ebbe517d")]
    public sealed class InventoryModule
    {
    }
}
