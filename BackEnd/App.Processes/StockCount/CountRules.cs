using App.Processes.Inventory;

namespace App.Processes.StockCount
{
    /// <summary>
    /// One line of a count sheet as it reads: its item (code, name, unit), Book - what the records said when the sheet was
    /// made (worked out while it is counted, kept when it is sent) -, Counted (null: the line was left empty, not counted) and
    /// its place on the sheet (from 0).
    /// </summary>
    public sealed record SheetLine(string Code, string Name, UnitOfMeasure? Unit, decimal? Book, decimal? Counted, int Index)
    {
        public bool IsCounted => Counted is not null;

        /// <summary>What the count changes: counted less the book (StockBook.CountDifference); null when not counted.</summary>
        public decimal? Difference => Counted is decimal counted && Book is decimal book ? StockBook.CountDifference(book, counted) : null;

        /// <summary>A counted line whose count is not its book: the stock changes by it.</summary>
        public bool Differs => Difference is decimal difference && difference != 0;
    }

    /// <summary>
    /// A count sheet's rules that need no database (EXPERIENCE.md "Count", Decided Q8 and Q12): a count counts what is on the
    /// shelf (Ready); a line left empty is not counted; a line differs when what was counted is not its book; the difference is
    /// always signed in the item's unit ("+1", "-0.350", "0"); the sheet's facts are Lines, Counted, Differ; the approver's
    /// one-line change names each line that changes the stock.
    /// </summary>
    public static class CountRules
    {
        /// <summary>The difference of a line not counted.</summary>
        public const string NotCounted = "—";

        /// <summary>A line's difference as the sheet shows it: signed in the item's unit, "—" when it is not counted.</summary>
        public static string DifferenceText(decimal? book, decimal? counted, UnitOfMeasure? unit)
        {
            if (counted is not decimal found || book is not decimal records)
                return NotCounted;
            var difference = StockBook.CountDifference(records, found);
            return unit is null ? (difference > 0 ? "+" : "") + ItemLines.Number(difference) : ItemLines.Signed(difference, unit);
        }

        /// <summary>How many lines the sheet has, how many were counted and how many of those differ.</summary>
        public static (int Lines, int Counted, int Differ) Totals(IReadOnlyCollection<SheetLine> lines) =>
            (lines.Count, lines.Count(l => l.IsCounted), lines.Count(l => l.Differs));

        /// <summary>The change in one line: "-2 pcs Steel leg 72 cm · +1 pcs Oak top 140 × 70"; empty when nothing differs.</summary>
        public static string Change(IEnumerable<SheetLine> lines) =>
            string.Join(" · ", lines.Where(l => l.Differs).Select(l =>
                $"{DifferenceText(l.Book, l.Counted, l.Unit)}{(l.Unit is null ? "" : " " + l.Unit.Code)} {l.Name}".Trim()));

        /// <summary>
        /// The counter's sentence (the step's own, for the person who counts): the first time, what to do; after the approver
        /// sent it back, who did it, when (sentBackAt on the company's clock: its day is written), and their reason quoted.
        /// </summary>
        public static string CountSentence(string? sentBackBy, DateTime? sentBackAt, string? reason) =>
            sentBackBy is null && sentBackAt is null
                ? "Your step: write what you find on the shelves. Book is what the records say now; the difference is worked out. A line left empty is not counted. A reason on a line that differs helps the approver; it is not required."
                : $"Your step: count again. {sentBackBy ?? "The approver"} sent it back{(sentBackAt is DateTime at ? " on " + TradeState.Day(at) : "")}: “{reason?.Trim()}”";

        /// <summary>The approver's sentence.</summary>
        public const string ApproveSentence =
            "Your step: approve to correct the stock by these differences, or send it back for a recount and say what to look at again.";
    }
}
