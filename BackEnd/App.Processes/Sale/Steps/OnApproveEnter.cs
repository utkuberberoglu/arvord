using App.Sdk;

namespace App.Processes.Sale
{
    public sealed partial class SaleProcess
    {
        /// <summary>
        /// Runs on "Approve" each time the order arrives at it: the reason box starts empty (a reason given when it was sent back
        /// before was the seller's to read on the Order step, not this decision's; the step that sent it back keeps it).
        /// </summary>
        [StepEnter("287409a2-2b67-5963-bc78-aec616d92a10")] // the step's Id (TemplateWorkflowSteps.Id): "Approve"; the method's name does not bind it
        public StepResult OnApproveEnter(StepRequest<SaleFormData> request)
        {
            request.Form.Reason = null;
            return StepResult.Continue();
        }
    }
}
