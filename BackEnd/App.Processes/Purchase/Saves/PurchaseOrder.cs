using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Purchase
{
    public sealed partial class PurchaseProcess
    {
        /// <summary>"Quote" --Make it an order-->: the purchase as the quote says, and the quote's prices kept as the supplier's.</summary>
        [Action("0b7041ca-2448-491a-890b-403566b012cf")] // the action's Id (TemplateWorkflowStepActions.Id): "Quote" -> "Make it an order"
        public ActionResult SaveQuoteOnMakeItAnOrder(ActionRequest<PurchaseFormData> request) => Write(request, quote: true);

        /// <summary>"Quote" --Save quote-->: the same; the purchase stays a quote and comes back to its Quote step (a path to the step itself).</summary>
        [Action("c088f03b-1ff7-4d42-b01e-d15072fabd3b")] // the action's Id (TemplateWorkflowStepActions.Id): "Quote" -> "Save quote"
        public ActionResult SaveQuoteOnSaveQuote(ActionRequest<PurchaseFormData> request) => Write(request, quote: true);

        /// <summary>"Order" --Send for approval-->: the purchase and its lines as the order says now.</summary>
        [Action("f6e51ee1-2ca3-5043-a023-5ad157e1d0d8")] // the action's Id (TemplateWorkflowStepActions.Id): "Order" -> "Send for approval"
        public ActionResult SaveOrderOnSendForApproval(ActionRequest<PurchaseFormData> request) => Write(request, quote: false);

        /// <summary>
        /// "Approve" --Approve-->: the purchase goes to receiving as it was sent. A purchase sent before its record was written
        /// from the quote on (2026-11-25: the old design wrote it at approval) gets it here, as Sale's approval does.
        /// </summary>
        [Action("b7c29078-015c-5704-8c2e-6dce2945102a")] // the action's Id (TemplateWorkflowStepActions.Id): "Approve" -> "Approve"
        public ActionResult KeepPurchaseOnApprove(ActionRequest<PurchaseFormData> request)
        {
            var purchase = request.Context.InstanceId;
            return request.Context.Data.Query<Inventory.Purchase>().Any(p => p.Id == purchase) ? ActionResult.Continue() : Write(request, quote: false);
        }

        /// <summary>"Receive goods" --Receive part-->: what came now goes onto the shelf; its path's condition decides whether the step comes back (Paths/).</summary>
        [Action("6c188643-1748-5093-85dc-1140739deb7f")] // the action's Id (TemplateWorkflowStepActions.Id): "Receive goods" -> "Receive part"
        public ActionResult ReceivePartOnReceiveGoods(ActionRequest<PurchaseFormData> request) => Receive(request);

        /// <summary>"Receive goods" --Receive and close-->: what came now (if anything) goes onto the shelf, and the purchase ends.</summary>
        [Action("e02d95f2-6254-5788-9a7b-554e4139cc76")] // the action's Id (TemplateWorkflowStepActions.Id): "Receive goods" -> "Receive and close"
        public ActionResult ReceiveAndCloseOnReceiveGoods(ActionRequest<PurchaseFormData> request) => Receive(request);

        /// <summary>
        /// The purchase (its Id is this process's) and its lines written as the form says, from the quote on - so a quote, an
        /// order waiting for approval and a rejected one are in the reports too: the header with its contact, term, reference
        /// and validity; a line per item with its quantity, unit price, discount, its tax (by Id, under the taxes' lock - a tax
        /// a line uses never changes) and the supplier's price it was chosen from (<see cref="SupplierPrices.LinkFor"/>); a line
        /// no longer on the form goes (nothing was received yet).
        /// On the quote its prices go to the supplier's prices first (<see cref="QuotedPrices"/>: Buy's quote saved again
        /// changes its own, and a price the supplier already has is not written twice), so a line links to its own quote.
        /// </summary>
        private static ActionResult Write(ActionRequest<PurchaseFormData> request, bool quote)
        {
            try
            {
                var context = request.Context;
                var form = request.Form;
                var data = context.Data;
                if (form.Lines?.Any(r => !string.IsNullOrWhiteSpace(r.Tax)) == true)
                    Inventory.Taxes.Hold(context); // before the taxes are read: none changes until these lines are in
                var (lines, currency) = PurchaseLines.Read(context, form);
                form.Currency = currency.Code;
                var supplier = form.Supplier!.Id;
                if (quote)
                    QuotedPrices.Write(context, supplier, currency, form.ValidUntil,
                        lines.Select(l => new QuotedPrice(l.Item, l.UnitPrice, l.Quantity)).ToList(), replaceOwn: true, skipKnown: true);

                var purchases = data.Set<Inventory.Purchase>();
                var purchase = purchases.Find(context.InstanceId);
                var isNew = purchase is null;
                purchase ??= new Inventory.Purchase { Id = context.InstanceId };
                purchase.CompanyId = supplier;
                purchase.CurrencyId = currency.Id;
                purchase.ContactId = form.Contact?.Id;
                purchase.PaymentDays = form.PaymentDays is long days ? (int)days : null;
                purchase.ValidUntil = form.ValidUntil?.Date;
                purchase.ExternalReference = string.IsNullOrWhiteSpace(form.TheirReference) ? null : form.TheirReference.Trim();
                if (isNew)
                    purchases.Add(purchase);
                else
                    purchases.Update(purchase);

                var set = data.Set<PurchaseLine>();
                var current = set.Where("PurchaseId = @purchase", new { purchase = purchase.Id }).ToList();
                var today = CompanyClock.TodayOf(context);
                foreach (var line in lines)
                {
                    var row = current.FirstOrDefault(l => l.ItemId == line.Item.Id) ?? new PurchaseLine { PurchaseId = purchase.Id, ItemId = line.Item.Id };
                    row.Quantity = line.Quantity;
                    row.UnitPrice = line.UnitPrice;
                    row.DiscountPercent = line.DiscountPercent;
                    row.TaxRateId = line.Tax?.Id;
                    row.SupplierPriceId = SupplierPrices.LinkFor(context, supplier, line.Item.Id, currency.Id, line.Quantity, line.UnitPrice, today);
                    if (row.Id == Guid.Empty)
                        set.Add(row);
                    else
                        set.Update(row);
                }
                foreach (var gone in current.Where(c => lines.All(l => l.Item.Id != c.ItemId)))
                    set.Remove(gone.Id);
                return ActionResult.Continue();
            }
            catch (StockException problem)
            {
                return ActionResult.Reject(problem.Message);
            }
        }

        /// <summary>
        /// What came now: onto the shelf (<see cref="StockBook.Receive"/>, which gives a tracked item its lot or serial numbers
        /// in this step, with the supplier's lot and the expiry typed on the row) and kept as the line's receipt in this step
        /// (<see cref="PurchaseReceipt"/>). The numbers of the lots born are written back on the row (Lot or serial), so the
        /// receiver sees them on the step. More than remains is taken (the page said so).
        /// </summary>
        private static ActionResult Receive(ActionRequest<PurchaseFormData> request)
        {
            try
            {
                var context = request.Context;
                var data = context.Data;
                var stock = new StockBook(context);
                foreach (var receipt in PurchaseLines.ReadReceipts(context, request.Form))
                {
                    var born = stock.Receive(receipt.Item.Id, receipt.Quantity, receipt.SupplierLot, receipt.ExpiresOn);
                    data.Set<PurchaseReceipt>().Add(new PurchaseReceipt
                    {
                        PurchaseLineId = receipt.Line.LineId,
                        WorkflowStepId = context.RunStepId,
                        Quantity = receipt.Quantity
                    });
                    request.Form.Received![receipt.Row - 1].Lots = PurchaseLines.LotText(born);
                }
                return ActionResult.Continue();
            }
            catch (StockException problem)
            {
                return ActionResult.Reject(problem.Message);
            }
        }
    }
}
