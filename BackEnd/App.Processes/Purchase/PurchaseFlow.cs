using App.Processes.Inventory;

namespace App.Processes.Purchase
{
    /// <summary>
    /// The Buy design's steps and actions the code reads where a place is decided (db/package-inventory.sql; the handlers
    /// are bound by the same GUIDs in their attributes), and where a purchase is, in one word (DESIGN.md's states): the one
    /// place the reports and the page read it from.
    /// </summary>
    public static class PurchaseFlow
    {
        public static readonly Guid QuoteStep = Guid.Parse("c80e4bf0-3b67-5028-a90f-c5519c7e8d99");
        public static readonly Guid OrderStep = Guid.Parse("69b39523-f1ca-4e57-8033-fbaf60864cb2");
        public static readonly Guid ApproveStep = Guid.Parse("e8bc6bcc-abc7-5518-ae7d-031184473b81");
        public static readonly Guid ReceiveStep = Guid.Parse("f596a518-909a-56da-bab3-ffa4a571a1d1");
        // Save quote comes back to Quote by a path from the step to itself (no condition), Receive part back to Receive goods
        // by one while something is still to come (Paths/) - once everything came no path holds and the purchase ends; a
        // place is decided by the step it waits on and its last action, so no place here needs those paths' Ids.

        public static readonly Guid MakeItAnOrder = Guid.Parse("0b7041ca-2448-491a-890b-403566b012cf");
        public static readonly Guid SaveQuote = Guid.Parse("c088f03b-1ff7-4d42-b01e-d15072fabd3b");
        // Ends the purchase at its Quote step (it has no path): no order comes of it. Offered once the quote was saved.
        public static readonly Guid CloseQuote = Guid.Parse("419056cf-4dda-4f2d-88ce-39f09f9c89a1");
        public static readonly Guid SendForApproval = Guid.Parse("f6e51ee1-2ca3-5043-a023-5ad157e1d0d8");
        public static readonly Guid Approve = Guid.Parse("b7c29078-015c-5704-8c2e-6dce2945102a");
        public static readonly Guid SendBack = Guid.Parse("30697f49-aaf0-473b-aac0-1ea66d80ac7f");
        public static readonly Guid Reject = Guid.Parse("2ffba44f-f4e3-5142-b4e0-9e7171806e26");
        public static readonly Guid ReceivePart = Guid.Parse("6c188643-1748-5093-85dc-1140739deb7f");
        public static readonly Guid ReceiveAndClose = Guid.Parse("e02d95f2-6254-5788-9a7b-554e4139cc76");

        // Buy as the package's shared order rule reads it (after the Ids above: static fields start in this order).
        private static readonly OrderDesign Design = new(OrderStep, ApproveStep, ReceiveStep, SendBack, Reject, CloseQuote, TradeState.ReceivedInPart);

        /// <summary>
        /// Where a purchase is (<see cref="OrderFlow.StateOf"/>): Cancelled; ended - Rejected, Quote closed or Closed; Waiting
        /// for approval; at Receive goods Ordered, then Received in part; Sent back; otherwise Quote: nothing is ordered yet.
        /// </summary>
        public static TradeState StateOf(ProcessPlace place, OrderFill fill) => OrderFlow.StateOf(Design, place, fill, TradeState.Quote);

        /// <summary>Whether an action needs the Reason box filled: Send back, Reject and Close quote (<see cref="OrderFlow.NeedsReason"/>).</summary>
        public static bool NeedsReason(Guid? actionId) => OrderFlow.NeedsReason(Design, actionId);
    }
}
