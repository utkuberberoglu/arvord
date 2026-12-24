using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Sale
{
    public sealed partial class SaleProcess
    {
        /// <summary>A new sale opens in the default currency.</summary>
        [Defaults]
        public void StartInDefaultCurrency(PageRequest<SaleFormData> request)
        {
            if (string.IsNullOrWhiteSpace(request.Form.Currency))
                request.Form.Currency = Currencies.ByCode(request.Context.Data, null)?.Code;
        }

        /// <summary>
        /// The worked-out cells, as the person types: on the quote and the order the lines' name, unit, amount, Ready and
        /// "Short N" (and a unit price while empty; a tax is chosen, never filled here - <see cref="SaleLines.Work"/>); on delivering each row's name,
        /// unit, ordered, delivered so far, remaining, Ready and state (<see cref="SaleLines.WorkDelivered"/>). A new quote has
        /// no reason box: Close quote, the action it is for, comes once the quote was saved.
        /// </summary>
        [FieldStates]
        public void WorkedOut(PageRequest<SaleFormData> request)
        {
            request.ComputedColumn<SaleFormData.LinesRow>(r => r.ItemName);
            request.ComputedColumn<SaleFormData.LinesRow>(r => r.Unit);
            request.ComputedColumn<SaleFormData.LinesRow>(r => r.Amount);
            request.ComputedColumn<SaleFormData.LinesRow>(r => r.Ready);
            request.ComputedColumn<SaleFormData.LinesRow>(r => r.State);
            request.ComputedColumn<SaleFormData.DeliveredRow>(r => r.ItemName);
            request.ComputedColumn<SaleFormData.DeliveredRow>(r => r.Unit);
            request.ComputedColumn<SaleFormData.DeliveredRow>(r => r.Ordered);
            request.ComputedColumn<SaleFormData.DeliveredRow>(r => r.DeliveredBefore);
            request.ComputedColumn<SaleFormData.DeliveredRow>(r => r.Remaining);
            request.ComputedColumn<SaleFormData.DeliveredRow>(r => r.Ready);
            request.ComputedColumn<SaleFormData.DeliveredRow>(r => r.State);
            var step = request.Context.StepId;
            if (step == SaleFlow.QuoteStep && request.Context.ArrivedBy is null)
                request.Hide(f => f.Reason);
            if (step == SaleFlow.QuoteStep || step == SaleFlow.OrderStep)
                SaleLines.Work(request.Context, request.Form);
            else if (step == SaleFlow.DeliverStep)
                SaleLines.WorkDelivered(request.Context, request.Form);
        }

        /// <summary>
        /// What each action needs (the messages say what to do): the quote's and the order's actions a customer in use, a contact
        /// and addresses of that customer (when given), a term of 0 days or more, their order No. that fits, and checked lines
        /// (a line the shelf cannot cover is not refused); Approve a customer and items still in use (<see cref="StillInUse"/>,
        /// as Buy's); Send back, Reject and Close quote a reason; Deliver part something that leaves; Deliver and close a
        /// reason while something is still to go once this delivery is out (Q13).
        /// </summary>
        [Validate]
        public void Check(ValidationRequest<SaleFormData> request)
        {
            var action = request.Context.ActionId;
            var form = request.Form;
            try
            {
                if (SaleFlow.WritesTheSale(action))
                    CheckOrder(request);
                else if (action == SaleFlow.Approve)
                    CheckStillInUse(request);
                else if (SaleFlow.NeedsReason(action) && string.IsNullOrWhiteSpace(form.Reason))
                    request.Error(f => f.Reason, action == SaleFlow.SendBack ? "Write what to change before you send it back."
                        : action == SaleFlow.CloseQuote ? "Write why the quote is closed."
                        : "Write why the order is rejected.");
                else if (action == SaleFlow.DeliverPart || action == SaleFlow.DeliverAndClose)
                {
                    var deliveries = SaleLines.ReadDeliveries(request.Context, form);
                    if (action == SaleFlow.DeliverPart && deliveries.Count == 0)
                        request.Error(f => f.Delivered, "Write what leaves today in Delivered now.");
                    var now = deliveries.ToDictionary(d => d.Line.LineId, d => d.Quantity);
                    var lines = OrderProgress.OfSale(request.Context.Data, request.Context.InstanceId);
                    if (action == SaleFlow.DeliverAndClose && string.IsNullOrWhiteSpace(form.Reason)
                        && OrderFlow.ClosingNeedsReason(lines.Select(l => (l.Remaining, now.GetValueOrDefault(l.LineId)))))
                        request.Error(f => f.Reason, "Something is still to go: say why the rest will not be delivered, or use Deliver part.");
                }
            }
            catch (StockException problem)
            {
                request.Error(problem.Message);
            }
        }

        // The quote's and the order's header and lines.
        private static void CheckOrder(ValidationRequest<SaleFormData> request)
        {
            var form = request.Form;
            var data = request.Context.Data;
            var customerId = form.CustomerId;
            var customer = customerId is null ? null : data.Query<Company>().FirstOrDefault(c => c.Id == customerId && !c.IsDeleted && c.IsCustomer);
            if (customer is null)
            {
                request.Error(f => f.Customer, "Choose the customer.");
                return;
            }
            var contactId = form.ContactId;
            if (contactId is not null && !data.Query<CompanyContact>().Any(c => c.CompanyId == customer.Id && c.ContactId == contactId))
                request.Error(f => f.Contact, $"Choose a contact of {customer.Name}, or leave it empty.");
            var billing = form.BillingAddressId;
            if (billing is not null && !data.Query<CompanyAddress>().Any(a => a.CompanyId == customer.Id && a.AddressId == billing))
                request.Error(f => f.BillingAddress, $"Choose one of {customer.Name}'s addresses, or leave it empty.");
            var shipping = form.ShippingAddressId;
            if (shipping is not null && !data.Query<CompanyAddress>().Any(a => a.CompanyId == customer.Id && a.AddressId == shipping))
                request.Error(f => f.ShippingAddress, $"Choose one of {customer.Name}'s addresses, or leave it empty.");
            if (form.PaymentDays is < 0 or > int.MaxValue)
                request.Error(f => f.PaymentDays, "Give the payment term in days: 0 or more.");
            if (form.TheirOrderNo?.Trim() is { Length: > SaleLines.ReferenceLength })
                request.Error(f => f.TheirOrderNo, $"Their order No. is at most {SaleLines.ReferenceLength} characters.");
            SaleLines.Read(request.Context, form);
        }

        // Approve: the customer and the items on the order are still in use (one removed meanwhile is sent back or rejected).
        private static void CheckStillInUse(ValidationRequest<SaleFormData> request)
        {
            var data = request.Context.Data;
            if (StillInUse.PartyProblem(data, request.Form.CustomerId, OrderParty.Customer) is string customer)
                request.Error(f => f.Customer, customer);
            foreach (var item in StillInUse.ItemProblems(data, (request.Form.Lines ?? []).Select(l => l.ItemCode)))
                request.Error(f => f.Lines, item);
        }
    }
}
