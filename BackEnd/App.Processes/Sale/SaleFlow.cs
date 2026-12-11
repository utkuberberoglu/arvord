using App.Processes.Inventory;

namespace App.Processes.Sale
{
    /// <summary>
    /// The Sale design's steps and actions the code reads where a place is decided (db/package-inventory.sql; the handlers are
    /// bound by the same GUIDs in their attributes), and where a sale is, in one word (DESIGN.md's states): the one place the
    /// Sales report and the sale's pages read it from.
    /// </summary>
    public static class SaleFlow
    {
        public static readonly Guid QuoteStep = Guid.Parse("92c2b10f-26c7-5a27-85a0-4244a08b2350");
        public static readonly Guid OrderStep = Guid.Parse("42fce52c-0609-41ca-b929-3fd8c2c1e1fe");
        public static readonly Guid ApproveStep = Guid.Parse("287409a2-2b67-5963-bc78-aec616d92a10");
        public static readonly Guid DeliverStep = Guid.Parse("db3caac9-1ccf-5835-a0df-6d9fca1b02b9");
        // Save quote comes back to Quote by a path from the step to itself (no condition), Deliver part back to Deliver by one
        // while something is still to go (Paths/) - once everything went no path holds and the sale ends; a place is decided
        // by the step it waits on and its last action, so no place here needs those paths' Ids.

        public static readonly Guid MakeItAnOrder = Guid.Parse("853bd402-5a86-41cf-9377-0fae7c4331f3");
        public static readonly Guid SaveQuote = Guid.Parse("d4d1d516-affb-4f84-a450-eed8e1d66fb4");
        // Ends the sale at its Quote step (it has no path): no order comes of it. Offered once the quote was saved.
        public static readonly Guid CloseQuote = Guid.Parse("4db4d122-3c6a-4ab6-8ba3-5282ad1cea36");
        public static readonly Guid SendForApproval = Guid.Parse("adbd0bd9-5698-548e-8e2f-68dc5bf0ccb6");
        public static readonly Guid Approve = Guid.Parse("e6e13edc-d56c-5d63-9ef6-2f1c7b9c1230");
        public static readonly Guid SendBack = Guid.Parse("c172931f-a1fc-4341-b7dc-83f74b3cd36c");
        public static readonly Guid Reject = Guid.Parse("09ae2577-2862-581f-a75a-d8acf83408c4");
        public static readonly Guid DeliverPart = Guid.Parse("e9234148-baf6-5ceb-8307-657710056f8a");
        public static readonly Guid DeliverAndClose = Guid.Parse("100a6070-c54a-5f0d-8424-785ed680aea5");

        // Sale as the package's shared order rule reads it (after the Ids above: static fields start in this order).
        private static readonly OrderDesign Design = new(OrderStep, ApproveStep, DeliverStep, SendBack, Reject, CloseQuote, TradeState.DeliveredInPart);

        /// <summary>
        /// Where a sale is (<see cref="OrderFlow.StateOf"/>): Cancelled; ended - Rejected, Quote closed or Closed; Waiting for
        /// approval; at Deliver Ordered, then Delivered in part; Sent back; otherwise Quote, with its last day when it has one:
        /// nothing is ordered yet.
        /// </summary>
        public static TradeState StateOf(ProcessPlace place, OrderFill fill, DateTime? validUntil) =>
            OrderFlow.StateOf(Design, place, fill, validUntil is DateTime until ? TradeState.QuoteUntil(until) : TradeState.Quote);

        /// <summary>The actions that write the sale's record as the form says (the quote's two and the order's).</summary>
        public static bool WritesTheSale(Guid? actionId) => actionId == MakeItAnOrder || actionId == SaveQuote || actionId == SendForApproval;

        /// <summary>Whether an action needs the Reason box filled: Send back, Reject and Close quote (<see cref="OrderFlow.NeedsReason"/>).</summary>
        public static bool NeedsReason(Guid? actionId) => OrderFlow.NeedsReason(Design, actionId);
    }
}
