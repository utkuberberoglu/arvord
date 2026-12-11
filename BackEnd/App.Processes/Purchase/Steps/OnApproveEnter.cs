using App.Sdk;

namespace App.Processes.Purchase
{
    public sealed partial class PurchaseProcess
    {
        /// <summary>
        /// Runs on "Approve" each time the order arrives at it: the reason box starts empty (a reason given when it was sent
        /// back before was the buyer's to read on the Order step, not this decision's).
        /// </summary>
        [StepEnter("e8bc6bcc-abc7-5518-ae7d-031184473b81")] // the step's Id (TemplateWorkflowSteps.Id): "Approve"; the method's name does not bind it
        public StepResult OnApproveEnter(StepRequest<PurchaseFormData> request)
        {
            request.Form.Reason = null;
            return StepResult.Continue();
        }
    }
}
