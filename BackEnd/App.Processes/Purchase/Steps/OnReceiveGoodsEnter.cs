using App.Sdk;

namespace App.Processes.Purchase
{
    public sealed partial class PurchaseProcess
    {
        /// <summary>
        /// Runs on "Receive goods" each time the order arrives at it: the receiving table is the order's lines with what came
        /// of each so far and what remains, Received now filled with what remains (<see cref="PurchaseLines.RowsFor"/>); the
        /// reason box starts empty.
        /// </summary>
        [StepEnter("f596a518-909a-56da-bab3-ffa4a571a1d1")] // the step's Id (TemplateWorkflowSteps.Id): "Receive goods"; the method's name does not bind it
        public StepResult OnReceiveGoodsEnter(StepRequest<PurchaseFormData> request)
        {
            request.Form.Received = PurchaseLines.RowsFor(request.Context);
            request.Form.Reason = null;
            return StepResult.Continue();
        }
    }
}
