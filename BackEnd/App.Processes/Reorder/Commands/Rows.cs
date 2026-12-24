using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Reorder
{
    public sealed partial class ReorderProcess
    {
        /// <summary>
        /// The reorder suggestions (<see cref="Reordering.Suggestions"/>) the Find row asks for (code or name holds the search;
        /// one warehouse or all; the supplier chosen for it), in the rule's order - short, then low, then on order: the item,
        /// the warehouse, Ready, its unit, what is on order (with the purchases' numbers), the level, the suggested quantity
        /// ("(min. order)" when raised to the supplier's least order; "—" without a reorder quantity or when what is on order
        /// covers it), the supplier (lowest valid price, then shortest lead time; "Made here" for an item made here), its lead
        /// time and the state. On order counts only the purchases approved and still open (OrderProgress.OnOrder). No price
        /// column (Q: the list fits at 1024 px). Order opens Buy with the supplier, its price's currency, the item, the
        /// suggested quantity, the price and the item's default tax (in use: its name and Id, as choosing the item fills them);
        /// Make opens Produce with the item and the quantity.
        /// </summary>
        [RowAction(typeof(Purchase.PurchaseProcess), "Order", Fill = "Supplier=SupplierRef;Currency=Currency;Lines.ItemCode=Code;Lines.Quantity=SuggestedQuantity;Lines.UnitPrice=UnitPrice;Lines.Tax=Tax;Lines.TaxId=TaxId", When = "CanOrder")]
        [RowAction(typeof(Production.ProductionProcess), "Make", Fill = "ItemCode=Code;Quantity=SuggestedQuantity", When = "IsMade")]
        [Command("rows", ReadOnly = true)]
        public object Rows(CommandRequest<ReorderFormData> request)
        {
            var form = request.Form;
            var search = form.Search?.Trim() ?? "";
            var warehouse = form.Warehouse?.Trim() ?? "";
            var everywhere = warehouse.Length == 0 || warehouse.Equals(AllWarehouses, StringComparison.OrdinalIgnoreCase);
            var supplier = form.SupplierId;
            var taxes = Inventory.Taxes.InUseById(request.Context);
            return Reordering.Suggestions(request.Context, Purchase.PurchaseFlow.ReceiveStep, Sale.SaleFlow.DeliverStep)
                .Where(s => search.Length == 0 || s.Item.Code.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || s.Item.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
                .Where(s => everywhere || s.WarehouseName.Equals(warehouse, StringComparison.OrdinalIgnoreCase))
                .Where(s => supplier is null || s.Supplier?.CompanyId == supplier)
                .Select(s => new
                {
                    Id = $"{s.Item.Id:N}-{s.WarehouseId:N}",
                    Item = s.Item.Name,
                    s.Item.Code,
                    Warehouse = s.WarehouseName,
                    Ready = ItemLines.Text(s.Ready, s.Unit),
                    Unit = s.Unit.Code,
                    OnOrder = OnOrderText(s.OnOrder, s.OnOrderNumbers, s.Unit),
                    Level = ItemLines.Text(s.Level, s.Unit),
                    Suggested = SuggestedText(s.Suggested, s.ReorderQuantity, s.Unit),
                    Supplier = s.IsMade ? "Made here" : s.Supplier?.Name ?? "—",
                    LeadTime = s.IsMade ? "—" : LeadTimeText(s.Supplier?.LeadTimeDays),
                    State = s.StateWord.Cell(s.State == ReorderState.Short && s.SaleNumbers.Count > 0 ? "sale No. " + string.Join(", ", s.SaleNumbers) : null),
                    CanOrder = !s.IsMade,
                    s.IsMade,
                    SupplierRef = s.IsMade || s.Supplier is null ? null : new Reference(s.Supplier.CompanyId, s.Supplier.Name),
                    Currency = s.IsMade ? null : s.Supplier?.CurrencyCode,
                    SuggestedQuantity = s.Suggested is decimal quantity ? ItemLines.Shown(quantity) : (decimal?)null,
                    UnitPrice = s.IsMade ? null : s.Supplier?.Price?.UnitPrice,
                    Tax = Inventory.Taxes.Default(taxes, s.Item.TaxRateId)?.Name,
                    TaxId = Inventory.Taxes.Default(taxes, s.Item.TaxRateId)?.Id.ToString(),
                    HasChildren = false
                })
                .ToList();
        }

        /// <summary>What is on order, in the unit's decimals, with the purchases' numbers: "16 (No. 1045)", "0".</summary>
        public static string OnOrderText(decimal onOrder, IReadOnlyList<long> numbers, UnitOfMeasure unit) =>
            numbers.Count == 0 ? ItemLines.Text(onOrder, unit) : $"{ItemLines.Text(onOrder, unit)} (No. {string.Join(", ", numbers)})";

        /// <summary>
        /// The suggested quantity in the unit's decimals: "12 (min. order)" when the supplier's least order raised it above the
        /// reorder quantity, "—" when nothing is suggested (no reorder quantity, or what is on order covers the level).
        /// </summary>
        public static string SuggestedText(decimal? suggested, decimal? reorderQuantity, UnitOfMeasure unit) =>
            suggested is not decimal quantity ? "—"
            : reorderQuantity is decimal asked && quantity > asked ? $"{ItemLines.Text(quantity, unit)} (min. order)"
            : ItemLines.Text(quantity, unit);

        /// <summary>A supplier's lead time: "21 days", "1 day", "—" when not given.</summary>
        public static string LeadTimeText(int? days) => days switch
        {
            null => "—",
            1 => "1 day",
            _ => $"{days} days"
        };
    }
}
