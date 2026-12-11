using App.Sdk;

namespace App.Processes.PurchaseReport
{
    /// <summary>
    /// "Purchase report" (inventory and trade package) report code, tied to the design by GUID: every purchase - from its
    /// quote on - with where it is (Purchase.PurchaseFlow.StateOf, the step it waits on and whom), its lines and its total
    /// in its own currency; a row opens onto its lines. "New purchase" opens Buy empty. Fields/ holds the Find row's rules
    /// (PurchaseFind), Commands/ the list.
    /// </summary>
    [Process("8e3e1891-8f8e-5bba-94eb-9492049127d3")]
    [StartButton(typeof(Purchase.PurchaseProcess), "New purchase")]
    public sealed partial class PurchaseReportProcess : ProcessDefinition<PurchaseReportFormData>
    {
    }
}
