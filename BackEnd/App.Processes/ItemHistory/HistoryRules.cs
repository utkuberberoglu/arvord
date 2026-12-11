using App.Processes.Inventory;

namespace App.Processes.ItemHistory
{
    /// <summary>
    /// Item history's Find row and cells that need no database (EXPERIENCE.md "Item history", "Find row"; Decided Q18): what
    /// Show lets through, and how a movement's quantity reads. Its Period is the reports' one (Inventory.ReportPeriod).
    /// </summary>
    public static class HistoryRules
    {
        // ---- Show ---------------------------------------------------------------------------------

        public const string Every = "Every movement";
        public const string In = "In";
        public const string Out = "Out";
        public const string Counts = "Counts";

        /// <summary>Show's choices, in order; the history opens on the first.</summary>
        public static readonly string[] ShowChoices = [Every, In, Out, Counts];

        /// <summary>
        /// Whether a movement is listed: In - it added to the item's Ready; Out - it took from it (a move between warehouses is
        /// neither); Counts - the counts, whatever they changed; Every movement - and anything else - all of them.
        /// </summary>
        public static bool Shows(string? show, ItemMove move, bool isCount) =>
            Is(show, In) ? move.Change > 0
            : Is(show, Out) ? move.Change < 0
            : Is(show, Counts) ? isCount
            : true;

        // ---- Cells --------------------------------------------------------------------------------

        /// <summary>
        /// A movement's quantity as the list writes it, in the item's unit: signed for what came in or went out ("+20", "-12"),
        /// plain for a move between warehouses (how many moved), "—" when it is not known.
        /// </summary>
        public static string Quantity(ItemMove move, UnitOfMeasure unit) =>
            move.Quantity is not decimal quantity ? "—"
            : move.Change == 0 ? ItemLines.Text(quantity, unit)
            : ItemLines.Signed(quantity, unit);

        private static bool Is(string? value, string choice) => string.Equals(value?.Trim(), choice, StringComparison.OrdinalIgnoreCase);
    }
}
