using App.Sdk;

namespace App.Processes.Sale
{
    /// <summary>
    /// "Sale" (inventory and trade package) process code, tied to the design by GUID: a quote, the order with its delivery
    /// and terms, the approval, the deliveries (EXPERIENCE.md "Sale"; the steps in <see cref="SaleFlow"/>). Saves/ holds the
    /// action handlers (the sale's record from the quote on, the deliveries), Steps/ what a step's arrival does, Paths/ the
    /// condition of Deliver part's path back to Deliver, Fields/ the choices and the worked-out cells, Commands/ what the
    /// pages show beside the fields; stock changes go through App.Processes.Inventory.StockBook.
    /// </summary>
    [Process("a17f9551-d702-516f-a128-c73440de74b4")]
    public sealed partial class SaleProcess : ProcessDefinition<SaleFormData>
    {
    }
}
