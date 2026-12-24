using App.Sdk;

namespace App.Processes.Production
{
    /// <summary>
    /// "Produce" (inventory and trade package) process code, tied to the design by GUID: Order (start: what to make, with
    /// which recipe, how many, the alternates chosen) -> Production (the initiator records the runs, then Done or Cancel).
    /// Saves/ the step actions (Send, Done, Cancel) and the administrator's cancel; Fields/ the choices and the page rules;
    /// Commands/ what the pages ask (the order's check and facts, the short parts, the runs); OrderCheck and OrderWork read
    /// an order, ProductionRules holds its rules. Stock changes go through App.Processes.Inventory.StockBook, the runs through
    /// ProductionLogBook.
    /// </summary>
    [Process("2309f6d9-27ff-500b-ae23-713a4662835b")]
    public sealed partial class ProductionProcess : ProcessDefinition<ProductionFormData>
    {
        /// <summary>The design's Production step (TemplateWorkflowSteps.Id): where the order is made.</summary>
        public static readonly Guid ProductionStepId = Guid.Parse("50932fb5-64c4-5e6d-aa81-7ae84b9cbfc6");

        /// <summary>The Production step's Done (TemplateWorkflowStepActions.Id): the order was made.</summary>
        public static readonly Guid DoneActionId = Guid.Parse("97258c12-97be-5b92-b49b-7040c05fc4a6");

        /// <summary>The Production step's Cancel: the order was cancelled, its parts went back.</summary>
        public static readonly Guid CancelActionId = Guid.Parse("c7327e4d-9096-559a-be62-455dcc0ed35d");
    }
}
