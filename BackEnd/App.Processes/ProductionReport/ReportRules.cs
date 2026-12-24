using App.Processes.Production;

namespace App.Processes.ProductionReport
{
    /// <summary>
    /// The Production report's Find row and cells that need no database (EXPERIENCE.md "Production report", "Find row"): what
    /// Show lets through, the product's lot or serial numbers in one cell. Its Period is the reports' one
    /// (Inventory.ReportPeriod), its days on the company's clock.
    /// </summary>
    public static class ReportRules
    {
        // ---- Show ---------------------------------------------------------------------------------

        public const string NotFinished = "Not finished";
        public const string Made = "Made";
        public const string Cancelled = "Cancelled";
        public const string All = "All";

        /// <summary>Show's choices, in order; the report opens on the first.</summary>
        public static readonly string[] ShowChoices = [NotFinished, Made, Cancelled, All];

        /// <summary>
        /// Whether an order is listed: Not finished - the open ones (what is not one of the others is read as Not finished);
        /// Made - Done was taken; Cancelled - its Cancel, or an administrator's cancel; All - every order.
        /// </summary>
        public static bool Shows(string? show, ProductionOutcome outcome) =>
            Is(show, All) || (Is(show, Made) ? outcome == ProductionOutcome.Made
                : Is(show, Cancelled) ? outcome == ProductionOutcome.Cancelled
                : outcome == ProductionOutcome.Open);

        /// <summary>Only open orders can be listed (the list may ask the database for running processes only).</summary>
        public static bool OnlyOpen(string? show) => !Is(show, All) && !Is(show, Made) && !Is(show, Cancelled);

        /// <summary>Only orders that ended can be listed (made or cancelled: the list may leave the running ones out).</summary>
        public static bool OnlyEnded(string? show) => Is(show, Made) || Is(show, Cancelled);

        // ---- Cells --------------------------------------------------------------------------------

        /// <summary>
        /// The product's lot or serial numbers born at an order's Done, in one cell: "—" when none; the one number; several - a
        /// serial item's, numbered one after another - from the first to the last ("SN0000101–SN0000120").
        /// </summary>
        public static string LotText(IEnumerable<string> numbers)
        {
            var list = numbers.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().Order(StringComparer.Ordinal).ToList();
            return list.Count switch
            {
                0 => "—",
                1 => list[0],
                _ => $"{list[0]}–{list[^1]}"
            };
        }

        private static bool Is(string? value, string choice) => string.Equals(value?.Trim(), choice, StringComparison.OrdinalIgnoreCase);
    }
}
