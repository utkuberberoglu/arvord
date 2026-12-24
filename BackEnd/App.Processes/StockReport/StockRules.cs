using App.Processes.Inventory;

namespace App.Processes.StockReport
{
    /// <summary>
    /// The Stock report's Find row and cells that need no database (EXPERIENCE.md "Stock report"; Decided Q9): what Show lets
    /// through, the Warehouse choice, and the second line under an item's state.
    /// </summary>
    public static class StockRules
    {
        // ---- Show ---------------------------------------------------------------------------------

        public const string AllItems = "All items";
        public const string ForSale = "For sale";
        public const string NotForSale = "Not for sale";
        public const string LowOrShort = "Low or short";

        /// <summary>Show's choices, in order; the report opens on the first.</summary>
        public static readonly string[] ShowChoices = [AllItems, ForSale, NotForSale, LowOrShort];

        /// <summary>
        /// Whether an item is listed: For sale / Not for sale by the item; Low or short - only an item with a state (Short or
        /// Low); All items - and anything else (the report's "All" before 2026-11-25 too) - every item.
        /// </summary>
        public static bool Shows(string? show, bool isForSale, bool hasState) =>
            Is(show, ForSale) ? isForSale
            : Is(show, NotForSale) ? !isForSale
            : Is(show, LowOrShort) ? hasState
            : true;

        // ---- Warehouse ----------------------------------------------------------------------------

        /// <summary>The Warehouse choice that keeps every warehouse together (the report opens on it).</summary>
        public const string AllWarehouses = "All warehouses";

        /// <summary>Whether the choice is every warehouse together: All warehouses, or nothing chosen.</summary>
        public static bool IsAll(string? warehouse) => string.IsNullOrWhiteSpace(warehouse) || Is(warehouse, AllWarehouses);

        // ---- The state's second line --------------------------------------------------------------

        /// <summary>Why an item is short: the open sales that need more than is ready - "sale 1048 needs 6", "sales 1048 and 1050 need 9".</summary>
        public static string SalesNeed(IReadOnlyList<long> sales, decimal quantity, UnitOfMeasure unit) =>
            sales.Count == 1
                ? $"sale {sales[0]} needs {ItemLines.Text(quantity, unit)}"
                : $"sales {string.Join(", ", sales.Take(sales.Count - 1))} and {sales[^1]} need {ItemLines.Text(quantity, unit)}";

        /// <summary>
        /// Why an item is low: its level - "level 20" (with the warehouse when it is not the only one with a level: "level 20 in
        /// Main") - and what is on order for it, "level 20 · 16 on order".
        /// </summary>
        public static string LowDetail(IReadOnlyList<(string Warehouse, decimal Level)> low, bool named, decimal onOrder, UnitOfMeasure unit)
        {
            var levels = string.Join("; ", low.Select(l => $"level {ItemLines.Text(l.Level, unit)}{(named ? " in " + l.Warehouse : "")}"));
            return onOrder > 0 ? $"{levels} · {ItemLines.Text(onOrder, unit)} on order" : levels;
        }

        private static bool Is(string? value, string choice) => string.Equals(value?.Trim(), choice, StringComparison.OrdinalIgnoreCase);
    }
}
