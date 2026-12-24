using App.Sdk;

namespace App.Processes.Quote
{
    /// <summary>
    /// "Quote" (inventory and trade package) process code, tied to the design by GUID: a supplier's prices written down, the
    /// same store Buy's Quote step writes (Inventory.QuotedPrices, the one writer). A background process: Prices opens it (New
    /// price). Fields/ holds the page rules and choices, Saves/ the action handler.
    /// </summary>
    [Process("6acccff0-1e13-53a4-9b5c-ef0dfee6cb7c")]
    public sealed partial class QuoteProcess : ProcessDefinition<QuoteFormData>
    {
    }
}
