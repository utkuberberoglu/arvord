using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.SalesReport
{
    /// <summary>
    /// The Sales report's Show, read in one place (EXPERIENCE.md "Sales report"): which sales by where they are - the same words
    /// as the Purchase report's (its PurchaseFind): the two reports are twins. Its Period is the reports' one
    /// (Inventory.ReportPeriod). Pure rules (no data).
    /// </summary>
    public static class SalesFind
    {
        public const string NotClosed = "Not closed";
        public const string All = "All";

        /// <summary>Show's choices, in the order offered; Not closed is the default.</summary>
        public static readonly string[] ShowChoices =
            [NotClosed, "Quote", "Waiting for approval", "Ordered", "Delivered in part", "Closed", "Rejected", "Quote closed", TradeState.Cancelled.Text, All];

        /// <summary>
        /// Whether a sale in this state is shown: Not closed (also when Show is empty or unknown) - every one still running;
        /// Quote - a quote or an order not yet sent, a sent-back one too (nothing is ordered); one of the states by its word
        /// (Cancelled: an administrator's cancel); All - every one, cancelled ones included.
        /// </summary>
        public static bool Shows(string? show, TradeState state) => Choice(ShowChoices, show, NotClosed) switch
        {
            All => true,
            var choice when choice == TradeState.Cancelled.Text => state == TradeState.Cancelled,
            "Quote" => state.Tone == StateTone.Draft || state == TradeState.SentBack,
            "Waiting for approval" => state == TradeState.WaitingForApproval,
            "Ordered" => state == TradeState.Ordered,
            "Delivered in part" => state == TradeState.DeliveredInPart,
            "Closed" => state == TradeState.Closed,
            "Rejected" => state == TradeState.Rejected,
            "Quote closed" => state == TradeState.QuoteClosed,
            _ => !IsEnded(state)
        };

        /// <summary>Whether a sale ended: Closed, Rejected, Quote closed or Cancelled (they sort after the running ones).</summary>
        public static bool IsEnded(TradeState state) =>
            state == TradeState.Closed || state == TradeState.Rejected || state == TradeState.QuoteClosed || state == TradeState.Cancelled;

        // The choice as offered (case and spaces do not matter), or the fallback.
        private static string Choice(string[] choices, string? typed, string fallback) =>
            choices.FirstOrDefault(c => c.Equals(typed?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? fallback;
    }
}
