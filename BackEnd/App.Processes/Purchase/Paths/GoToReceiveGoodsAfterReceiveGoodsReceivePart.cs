using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Purchase
{
    public sealed partial class PurchaseProcess
    {
        /// <summary>
        /// "Receive goods" --Receive part--> "Receive goods": back to the step while something of the order is still to come
        /// (OrderProgress, this receipt included). Once everything came no path of Receive part holds: the branch ends there,
        /// and with it the purchase.
        /// </summary>
        [Transition("ec822a60-fc56-4f76-b5a2-3cd786c2f62d")] // this path's Id (TemplateWorkflowTransitions.Id): "Receive goods" --Receive part--> "Receive goods"; the method's name does not bind it
        public bool GoToReceiveGoodsAfterReceiveGoodsReceivePart(TransitionRequest<PurchaseFormData> request) =>
            OrderProgress.Fill(OrderProgress.OfPurchase(request.Context.Data, request.Context.InstanceId)) != OrderFill.All;
    }
}
