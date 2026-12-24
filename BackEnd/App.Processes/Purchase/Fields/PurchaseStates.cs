using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Purchase
{
    public sealed partial class PurchaseProcess
    {
        /// <summary>A new purchase opens in the default currency.</summary>
        [Defaults]
        public void StartInDefaultCurrency(PageRequest<PurchaseFormData> request)
        {
            if (string.IsNullOrWhiteSpace(request.Form.Currency))
                request.Form.Currency = Currencies.ByCode(request.Context.Data, null)?.Code;
        }

        /// <summary>
        /// The worked-out cells, as the person types: on the quote and the order the lines' name, unit and amount (and a unit
        /// price while empty; a tax is chosen, never filled here - <see cref="PurchaseLines.Work"/>); on receiving each row's name, unit, ordered,
        /// received so far and remaining, and its lot or serial numbers, which receiving writes (<see cref="Receive"/>). A new
        /// quote has no reason box: Close quote, the action it is for, comes once the quote was saved.
        /// </summary>
        [FieldStates]
        public void WorkedOut(PageRequest<PurchaseFormData> request)
        {
            request.ComputedColumn<PurchaseFormData.LinesRow>(r => r.ItemName);
            request.ComputedColumn<PurchaseFormData.LinesRow>(r => r.Unit);
            request.ComputedColumn<PurchaseFormData.LinesRow>(r => r.Amount);
            request.ComputedColumn<PurchaseFormData.ReceivedRow>(r => r.ItemName);
            request.ComputedColumn<PurchaseFormData.ReceivedRow>(r => r.Unit);
            request.ComputedColumn<PurchaseFormData.ReceivedRow>(r => r.Ordered);
            request.ComputedColumn<PurchaseFormData.ReceivedRow>(r => r.ReceivedBefore);
            request.ComputedColumn<PurchaseFormData.ReceivedRow>(r => r.Remaining);
            request.ComputedColumn<PurchaseFormData.ReceivedRow>(r => r.Lots);
            var step = request.Context.StepId;
            if (step == PurchaseFlow.QuoteStep && request.Context.ArrivedBy is null)
                request.Hide(f => f.Reason);
            if (step == PurchaseFlow.QuoteStep || step == PurchaseFlow.OrderStep)
                PurchaseLines.Work(request.Context, request.Form);
            else if (step == PurchaseFlow.ReceiveStep)
                PurchaseLines.WorkReceived(request.Context, request.Form);
        }

        /// <summary>
        /// What each action needs (the messages say what to do): the quote's and the order's actions a supplier in use, a
        /// contact of that supplier (when one is given), a term of 0 days or more and checked lines; Approve a supplier and
        /// items still in use (<see cref="StillInUse"/>, as Sale's); Send back, Reject and Close quote a reason; Receive part
        /// something that came; Receive and close a reason while something is still to come once this receipt is in (Q13).
        /// </summary>
        [Validate]
        public void Check(ValidationRequest<PurchaseFormData> request)
        {
            var action = request.Context.ActionId;
            var form = request.Form;
            try
            {
                if (action == PurchaseFlow.MakeItAnOrder || action == PurchaseFlow.SaveQuote || action == PurchaseFlow.SendForApproval)
                    CheckOrder(request);
                else if (action == PurchaseFlow.Approve)
                    CheckStillInUse(request);
                else if (PurchaseFlow.NeedsReason(action) && string.IsNullOrWhiteSpace(form.Reason))
                    request.Error(f => f.Reason, action == PurchaseFlow.SendBack ? "Write what to change before you send it back."
                        : action == PurchaseFlow.CloseQuote ? "Write why the quote is closed."
                        : "Write why the order is rejected.");
                else if (action == PurchaseFlow.ReceivePart || action == PurchaseFlow.ReceiveAndClose)
                {
                    var receipts = PurchaseLines.ReadReceipts(request.Context, form);
                    if (action == PurchaseFlow.ReceivePart && receipts.Count == 0)
                        request.Error(f => f.Received, "Write what arrived today in Received now.");
                    var now = receipts.ToDictionary(r => r.Line.LineId, r => r.Quantity);
                    var lines = OrderProgress.OfPurchase(request.Context.Data, request.Context.InstanceId);
                    if (action == PurchaseFlow.ReceiveAndClose && string.IsNullOrWhiteSpace(form.Reason)
                        && OrderFlow.ClosingNeedsReason(lines.Select(l => (l.Remaining, now.GetValueOrDefault(l.LineId)))))
                        request.Error(f => f.Reason, "Something is still to come: say why the rest is not coming, or use Receive part.");
                }
            }
            catch (StockException problem)
            {
                request.Error(problem.Message);
            }
        }

        // The quote's and the order's header and lines.
        private static void CheckOrder(ValidationRequest<PurchaseFormData> request)
        {
            var form = request.Form;
            var data = request.Context.Data;
            var supplierId = form.Supplier?.Id;
            var supplier = supplierId is null ? null : data.Query<Company>().FirstOrDefault(c => c.Id == supplierId && !c.IsDeleted && c.IsSupplier);
            if (supplier is null)
            {
                request.Error(f => f.Supplier, "Choose the supplier.");
                return;
            }
            var contactId = form.Contact?.Id;
            if (contactId is not null && !data.Query<CompanyContact>().Any(c => c.CompanyId == supplier.Id && c.ContactId == contactId))
                request.Error(f => f.Contact, $"Choose a contact of {supplier.Name}, or leave it empty.");
            if (form.PaymentDays is < 0 or > int.MaxValue)
                request.Error(f => f.PaymentDays, "Give the payment term in days: 0 or more.");
            if (form.TheirReference?.Trim() is { Length: > ReferenceLength })
                request.Error(f => f.TheirReference, $"Their reference is at most {ReferenceLength} characters.");
            PurchaseLines.Read(request.Context, form);
        }

        // Approve: the supplier and the items on the order are still in use (one removed meanwhile is sent back or rejected).
        private static void CheckStillInUse(ValidationRequest<PurchaseFormData> request)
        {
            var data = request.Context.Data;
            if (StillInUse.PartyProblem(data, request.Form.Supplier?.Id, OrderParty.Supplier) is string supplier)
                request.Error(f => f.Supplier, supplier);
            foreach (var item in StillInUse.ItemProblems(data, (request.Form.Lines ?? []).Select(l => l.ItemCode)))
                request.Error(f => f.Lines, item);
        }

        // The longest reference a purchase keeps (Purchase.ExternalReference).
        private const int ReferenceLength = 100;
    }
}
