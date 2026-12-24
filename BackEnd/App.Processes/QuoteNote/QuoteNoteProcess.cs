using App.Sdk;

namespace App.Processes.QuoteNote
{
    /// <summary>
    /// "Add note to a quote" (inventory and trade package) process code, tied to the design by GUID: one more note on a
    /// supplier's price, or the price taken out of use. A background process: Prices opens it on a row (Add note), the price
    /// filled. Fields/ holds the choices, Commands/ what the page reads (the price's facts, its notes so far), Saves/ the
    /// action handler.
    /// </summary>
    [Process("3be55724-c6de-56d5-9136-50e3b9a5f968")]
    public sealed partial class QuoteNoteProcess : ProcessDefinition<QuoteNoteFormData>
    {
    }
}
