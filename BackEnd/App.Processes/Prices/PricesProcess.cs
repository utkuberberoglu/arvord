using App.Sdk;

namespace App.Processes.Prices
{
    /// <summary>
    /// "Prices" (inventory and trade package) report code, tied to the design by GUID: the suppliers' prices, by currency
    /// (a price in one currency is never compared with one in another: no exchange rates), then item, then price; a row
    /// opens onto its notes. "New price" opens Quote empty; a row's Add note opens Add note to a quote, its Order opens Buy
    /// filled. Fields/ holds the find row's rules, Commands/ the list.
    /// </summary>
    [Process("0a626f7a-24e5-5f3c-8036-ccc3df0504f3")]
    [StartButton(typeof(Quote.QuoteProcess), "New price")]
    public sealed partial class PricesProcess : ProcessDefinition<PricesFormData>
    {
    }
}
