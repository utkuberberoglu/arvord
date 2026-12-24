namespace App.Processes.Inventory
{
    /// <summary>
    /// The steps and actions of an order process of the package (Buy or Sale; their Flow classes hold the GUIDs of their
    /// designs) that <see cref="OrderFlow"/> reads, and the area's own word for an order that has moved in part (Received in
    /// part, Delivered in part).
    /// </summary>
    public sealed record OrderDesign(Guid OrderStep, Guid ApproveStep, Guid MoveStep, Guid SendBack, Guid Reject, Guid CloseQuote,
        TradeState MovedInPart);

    /// <summary>
    /// The one rule of where an order is and which of its actions need a reason - Buy and Sale are one shape (Quote, Order,
    /// Approve, Receive goods / Deliver), so they read it here with their own <see cref="OrderDesign"/>. Pure rules (no data).
    /// </summary>
    public static class OrderFlow
    {
        /// <summary>
        /// Where an order is: Cancelled; ended - Rejected when its last action was Reject, Quote closed when it was Close quote,
        /// else Closed; waiting at Approve - Waiting for approval; at its moving step (Receive goods / Deliver) - Ordered while
        /// nothing moved, the area's "in part" word once something did; back at Order after Send back - Sent back; otherwise
        /// (the quote, saved again or not, an order not yet sent) - quote, the area's word for it: nothing is ordered yet.
        /// </summary>
        public static TradeState StateOf(OrderDesign design, ProcessPlace place, OrderFill fill, TradeState quote)
        {
            if (place.IsCancelled)
                return TradeState.Cancelled;
            if (!place.IsRunning)
                return place.LastActionId == design.Reject ? TradeState.Rejected
                    : place.LastActionId == design.CloseQuote ? TradeState.QuoteClosed
                    : TradeState.Closed;
            if (place.IsWaitingAt(design.ApproveStep))
                return TradeState.WaitingForApproval;
            if (place.IsWaitingAt(design.MoveStep))
                return fill == OrderFill.Nothing ? TradeState.Ordered : design.MovedInPart;
            if (place.IsWaitingAt(design.OrderStep) && place.LastActionId == design.SendBack)
                return TradeState.SentBack;
            return quote;
        }

        /// <summary>Whether an action needs the Reason box filled: sending back, rejecting and closing the quote always.</summary>
        public static bool NeedsReason(OrderDesign design, Guid? actionId) =>
            actionId == design.SendBack || actionId == design.Reject || actionId == design.CloseQuote;

        /// <summary>
        /// Whether closing the receiving or the delivery needs a reason (Q13): something is still to come or to go once what
        /// moves now is in - a line's remaining less what moves of it now is above zero. Moving more than remains is not refused.
        /// </summary>
        public static bool ClosingNeedsReason(IEnumerable<(decimal Remaining, decimal Now)> lines) =>
            lines.Any(l => l.Remaining - l.Now > 0);
    }
}
