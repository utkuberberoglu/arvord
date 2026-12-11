using App.Sdk;

namespace App.Processes.Purchase
{
    /// <summary>
    /// "Buy" (inventory and trade package) process code, tied to the design by GUID (db/package-inventory.sql): Quote (the
    /// start; its prices go to the supplier's prices, the store the Quote page writes too; Close quote ends a saved quote no
    /// order comes of, with a reason, and leaves those prices as the supplier gave them) -> Order -> Approve (Approve, Send
    /// back, Reject; never by the person who started it - the design leaves the Initiator out of the step's list) -> Receive
    /// goods (Receive part while something is still to come, Receive and close). The purchase and its lines
    /// (Inventory.Purchase, PurchaseLine) are written from the quote on and kept as the form says until it is sent for
    /// approval; receipts are rows of their own (PurchaseReceipt), stock goes through Inventory.StockBook. Fields/ holds the
    /// page rules and choices, Saves/ the action handlers, Steps/ and Paths/ the step and path code, Commands/ what the
    /// pages read. A cancelled purchase leaves nothing to undo: it is no longer on order (only running purchases are), the
    /// prices its quote gave stay the supplier's, and what was received stays on the shelf - so it has no [Cancelled] code.
    /// </summary>
    [Process("0462c898-4962-54b1-a3c0-c1034d3131a6")]
    public sealed partial class PurchaseProcess : ProcessDefinition<PurchaseFormData>
    {
    }
}
