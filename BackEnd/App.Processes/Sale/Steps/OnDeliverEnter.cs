using App.Sdk;

namespace App.Processes.Sale
{
    public sealed partial class SaleProcess
    {
        /// <summary>
        /// Runs on "Deliver" each time the order arrives at it: the delivery table is the order's lines with what went of each so
        /// far, what remains and what is Ready, Delivered now filled with what remains as far as Ready goes
        /// (<see cref="SaleLines.RowsFor"/>); the reason box starts empty.
        /// </summary>
        [StepEnter("db3caac9-1ccf-5835-a0df-6d9fca1b02b9")] // the step's Id (TemplateWorkflowSteps.Id): "Deliver"; the method's name does not bind it
        public StepResult OnDeliverEnter(StepRequest<SaleFormData> request)
        {
            request.Form.Delivered = SaleLines.RowsFor(request.Context, request.Form);
            request.Form.Reason = null;
            return StepResult.Continue();
        }
    }
}
