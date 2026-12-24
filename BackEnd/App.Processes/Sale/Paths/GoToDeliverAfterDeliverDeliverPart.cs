using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Sale
{
    public sealed partial class SaleProcess
    {
        /// <summary>
        /// "Deliver" --Deliver part--> "Deliver": back to the step while something of the order is still to go (OrderProgress,
        /// this delivery included). Once everything went no path of Deliver part holds: the branch ends there, and with it the
        /// sale.
        /// </summary>
        [Transition("5219a788-dd29-4e67-b773-1912115d390d")] // this path's Id (TemplateWorkflowTransitions.Id): "Deliver" --Deliver part--> "Deliver"; the method's name does not bind it
        public bool GoToDeliverAfterDeliverDeliverPart(TransitionRequest<SaleFormData> request) =>
            OrderProgress.Fill(OrderProgress.OfSale(request.Context.Data, request.Context.InstanceId)) != OrderFill.All;
    }
}
