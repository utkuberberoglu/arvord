using App.Processes.Inventory;

namespace App.Processes.Production
{
    /// <summary>How a production order stands, as its report says it (from its process's status and last action).</summary>
    public enum ProductionOutcome
    {
        /// <summary>Running: it waits on its Production step.</summary>
        Open,
        /// <summary>Its Done was taken: the product went onto the shelf.</summary>
        Made,
        /// <summary>Its Cancel was taken, or an administrator cancelled it: its parts went back to the shelf.</summary>
        Cancelled,
        /// <summary>Completed in another way than this design's Done or Cancel.</summary>
        Ended
    }

    /// <summary>
    /// The Produce process's rules that need no database (EXPERIENCE.md "Produce" and "Production report"), one place for the
    /// pages, the commands, the actions and the report: a part's state on the order and why an order cannot be sent, how the
    /// alternates chosen are read, the Production step's sentence and progress, the runs' performance and quality, and how an
    /// order stands (made, cancelled, open). Quantities are in the item's unit (ItemLines), states are TradeState's words.
    /// </summary>
    public static class ProductionRules
    {
        /// <summary>A part whose alternate goes instead of it, and there are enough of the alternate.</summary>
        public const string CoveredByAlternate = "Covered by the alternate";

        // ---- The order: the parts it will take ---------------------------------------------------

        /// <summary>
        /// A part's state on the order ("State" of "Parts it will take"): the problem of the alternate chosen for it when that
        /// choice does not hold; "Short 3" (TradeState.Short, amber) when what goes - the part, or the alternate chosen instead
        /// of it - is short, with "· no alternate" when the part has none to choose; "Covered by the alternate" when an
        /// alternate goes and is enough; nothing when the part itself is enough.
        /// </summary>
        public static string? PartState(decimal shortOfWhatGoes, bool replaced, bool hasAlternates, string? choiceProblem, UnitOfMeasure unit)
        {
            if (choiceProblem is not null)
                return choiceProblem;
            if (shortOfWhatGoes > 0)
            {
                var state = TradeState.Short(shortOfWhatGoes, unit).Text;
                return replaced || hasAlternates ? state : state + " · no alternate";
            }
            return replaced ? CoveredByAlternate : null;
        }

        /// <summary>
        /// Why the order cannot be sent while parts are short (the red note under the parts; null when none is): each short
        /// part and how many are missing, then what to do - choose an alternate where a part has one, make fewer, or order
        /// what is missing first. missing: the quantity with its unit ("3 pcs").
        /// </summary>
        public static string? ShortSentence(IReadOnlyList<(string Part, string Missing)> shortParts, bool anyAlternate)
        {
            if (shortParts.Count == 0)
                return null;
            var what = string.Join(", ", shortParts.Select((p, i) => i == 0 ? $"{p.Part} is short by {p.Missing}" : $"{p.Part} by {p.Missing}"));
            var todo = anyAlternate
                ? "Choose what goes instead under Alternates chosen, make fewer, or order what is missing first."
                : "Make fewer, or order what is missing first.";
            return $"Can't be sent yet: {what}. {todo}";
        }

        /// <summary>
        /// The alternates chosen on the order ("Alternates chosen": a part's code and the code of what goes instead of it), read
        /// the same way everywhere: empty rows are skipped, codes compare without regard to case. A row with only one of the two,
        /// or a part on two rows, is a problem (a sentence naming the row; a part on two rows by its code on the row it is on
        /// already); the rows before it are kept. Part code -> alternate code. Give the codes as the items have them
        /// (OrderCheck does), so a sentence names an item by its own code, not as it was typed.
        /// </summary>
        public static (Dictionary<string, string> Chosen, string? Problem) ChosenAlternates(IEnumerable<(string? Part, string? Alternate)> rows)
        {
            var chosen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var number = 0;
            foreach (var (part, alternate) in rows)
            {
                number++;
                var partCode = part?.Trim() ?? "";
                var alternateCode = alternate?.Trim() ?? "";
                if (partCode.Length == 0 && alternateCode.Length == 0)
                    continue;
                if (partCode.Length == 0)
                    return (chosen, $"Alternates chosen, row {number}: choose the part {alternateCode} goes instead of.");
                if (alternateCode.Length == 0)
                    return (chosen, $"Alternates chosen, row {number}: choose what goes instead of {partCode}, or take the row away.");
                if (!chosen.TryAdd(partCode, alternateCode))
                {
                    var onRow = chosen.Keys.First(k => string.Equals(k, partCode, StringComparison.OrdinalIgnoreCase));
                    return (chosen, $"Alternates chosen, row {number}: {onRow} is already on another row; keep one.");
                }
            }
            return (chosen, null);
        }

        // ---- The Production step ------------------------------------------------------------------

        /// <summary>
        /// The Production step's sentence for the person who acts (after "Your step:"): how a run is recorded and what Done and
        /// Cancel do. made: what Done puts on the shelf now, with its unit - the module's answer (ProductionLogBook.MadeAtDone).
        /// </summary>
        public static string WorkSentence(string made) =>
            $"record each run — Start run, then Finish run with the good and scrap pieces. Done closes the order and puts {made} on the shelf; Cancel puts the parts back.";

        /// <summary>How far an order has come by its runs: "4 of 8 pcs made · 0 scrap · 4 to go" ("to go" only while some are).</summary>
        public static string Progress(decimal good, decimal scrap, decimal ordered, UnitOfMeasure unit)
        {
            var text = $"{ItemLines.Text(good, unit)} of {ItemLines.Text(ordered, unit, withUnit: true)} made · {ItemLines.Text(scrap, unit)} scrap";
            return good < ordered ? $"{text} · {ItemLines.Text(ordered - good, unit)} to go" : text;
        }

        /// <summary>
        /// The performance of runs, a whole percent that may pass 100: (good + scrap) x the target seconds of one piece, over
        /// the seconds the runs took - totals over the runs that ended and had a target (ProductionLog: a ratio of totals,
        /// never an average of percentages). Null when there is no such run.
        /// </summary>
        public static long? Performance(IEnumerable<ProductionLog> runs)
        {
            decimal target = 0, seconds = 0;
            foreach (var run in runs)
            {
                if (run.EndedAt is not DateTime end || run.StandardSeconds is not decimal perPiece || end <= run.StartedAt)
                    continue;
                target += (run.Quantity + run.ScrapQuantity) * perPiece;
                seconds += (decimal)(end - run.StartedAt).Ticks / TimeSpan.TicksPerSecond;
            }
            return seconds > 0 ? Percent(target / seconds) : null;
        }

        /// <summary>The quality of runs, a whole percent: good / (good + scrap) over the runs that ended; null when none counted a piece.</summary>
        public static long? Quality(IEnumerable<ProductionLog> runs)
        {
            var ended = runs.Where(r => r.EndedAt is not null).ToList();
            var pieces = ended.Sum(r => r.Quantity + r.ScrapQuantity);
            return pieces > 0 ? Percent(ended.Sum(r => r.Quantity) / pieces) : null;
        }

        private static long Percent(decimal share) => (long)decimal.Round(share * 100m, 0, MidpointRounding.AwayFromZero);

        // ---- How an order stands ------------------------------------------------------------------

        /// <summary>
        /// How an order stands, from where its process is (WhereItIs): open while it runs; cancelled when an administrator
        /// cancelled it or its Cancel was the last action; made when its Done was.
        /// </summary>
        public static ProductionOutcome Outcome(ProcessPlace place) =>
            place.IsRunning ? ProductionOutcome.Open
            : place.IsCancelled || place.LastActionId == ProductionProcess.CancelActionId ? ProductionOutcome.Cancelled
            : place.LastActionId == ProductionProcess.DoneActionId ? ProductionOutcome.Made
            : ProductionOutcome.Ended;

        /// <summary>
        /// An order's state word: while it runs, "Made in part" once its runs logged good pieces, else "In production"; then
        /// "Made", "Cancelled", or "Closed" when it ended in another way.
        /// </summary>
        public static TradeState State(ProductionOutcome outcome, decimal goodSoFar) => outcome switch
        {
            ProductionOutcome.Open => goodSoFar > 0 ? TradeState.MadeInPart : TradeState.InProduction,
            ProductionOutcome.Made => TradeState.Made,
            ProductionOutcome.Cancelled => TradeState.Cancelled,
            _ => TradeState.Closed
        };

        /// <summary>
        /// How many an order made, as its report says: once Done, what Done put on the shelf (ProductionLogBook.MadeAtDone - the
        /// lead's working answer to question 10, kept there); while it runs, the good pieces its runs logged so far; a cancelled
        /// order made nothing; one that ended in another way: not known (null).
        /// </summary>
        public static decimal? Made(ProductionOutcome outcome, decimal ordered, IReadOnlyCollection<ProductionLog> runs) => outcome switch
        {
            ProductionOutcome.Made => ProductionLogBook.MadeAtDone(ordered, runs),
            ProductionOutcome.Open => runs.Sum(r => r.Quantity),
            ProductionOutcome.Cancelled => 0m,
            _ => null
        };
    }
}
