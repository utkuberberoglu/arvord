using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.QuoteNote
{
    public sealed partial class QuoteNoteProcess
    {
        /// <summary>
        /// "Note" --Save-->: one more note on the quote (notes are never changed; a wrong one is corrected by a new one).
        /// With "Remove from use" ticked the quote is also removed from use (soft delete: IsDeleted) - the note says why.
        /// </summary>
        [Action("2f81184c-0a86-5cc1-abbe-ec4515e46d29")] // the action's Id (TemplateWorkflowStepActions.Id): "Note" -> "Save"
        public ActionResult SaveNoteOnSave(ActionRequest<QuoteNoteFormData> request)
        {
            var quoteId = request.Form.Quote?.Id;
            var quote = quoteId is null ? null : request.Context.Data.Query<SupplierPrice>().FirstOrDefault(p => p.Id == quoteId && !p.IsDeleted);
            if (quote is null)
                return ActionResult.Reject("Choose the quote.");
            if (string.IsNullOrWhiteSpace(request.Form.Note))
                return ActionResult.Reject("Write the note.");
            if (request.Form.Note.Trim().Length > 2000)
                return ActionResult.Reject("A note is at most 2,000 characters; shorten it.");
            request.Context.Data.Set<SupplierPriceNote>().Add(new SupplierPriceNote
            {
                SupplierPriceId = quote.Id,
                Text = request.Form.Note.Trim(),
                WorkflowStepId = request.Context.RunStepId
            });
            if (request.Form.RemoveFromUse == true)
            {
                try
                {
                    QuotedPrices.TakeOutOfUse(request.Context.Data, quote.Id);
                }
                catch (StockException problem)
                {
                    return ActionResult.Reject(problem.Message);
                }
            }
            return ActionResult.Continue();
        }
    }
}
