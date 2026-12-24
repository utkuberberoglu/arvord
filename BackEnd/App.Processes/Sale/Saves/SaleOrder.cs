using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Sale
{
    public sealed partial class SaleProcess
    {
        /// <summary>"Quote" --Make it an order-->: the sale as the quote says; it goes on to its Order step.</summary>
        [Action("853bd402-5a86-41cf-9377-0fae7c4331f3")] // the action's Id (TemplateWorkflowStepActions.Id): "Quote" -> "Make it an order"
        public ActionResult SaveSaleOnMakeItAnOrder(ActionRequest<SaleFormData> request) => Write(request);

        /// <summary>"Quote" --Save quote-->: the same; the sale stays a quote and comes back to its Quote step (a path to the step itself).</summary>
        [Action("d4d1d516-affb-4f84-a450-eed8e1d66fb4")] // the action's Id (TemplateWorkflowStepActions.Id): "Quote" -> "Save quote"
        public ActionResult SaveSaleOnSaveQuote(ActionRequest<SaleFormData> request) => Write(request);

        /// <summary>"Order" --Send for approval-->: the sale and its lines as the order says now.</summary>
        [Action("adbd0bd9-5698-548e-8e2f-68dc5bf0ccb6")] // the action's Id (TemplateWorkflowStepActions.Id): "Order" -> "Send for approval"
        public ActionResult SaveSaleOnSendForApproval(ActionRequest<SaleFormData> request) => Write(request);

        /// <summary>
        /// "Approve" --Approve-->: the sale goes to delivery as it was sent (the customer and the items were checked again by
        /// [Validate]). A sale sent before its record was written from the quote on (2026-11-25) gets it here.
        /// </summary>
        [Action("e6e13edc-d56c-5d63-9ef6-2f1c7b9c1230")] // the action's Id (TemplateWorkflowStepActions.Id): "Approve" -> "Approve"
        public ActionResult KeepSaleOnApprove(ActionRequest<SaleFormData> request)
        {
            var sale = request.Context.InstanceId;
            return request.Context.Data.Query<Inventory.Sale>().Any(s => s.Id == sale) ? ActionResult.Continue() : Write(request);
        }

        /// <summary>"Deliver" --Deliver part-->: what leaves now goes off the shelf; its path's condition decides whether the step comes back (Paths/).</summary>
        [Action("e9234148-baf6-5ceb-8307-657710056f8a")] // the action's Id (TemplateWorkflowStepActions.Id): "Deliver" -> "Deliver part"
        public ActionResult DeliverPartOnDeliver(ActionRequest<SaleFormData> request) => Deliver(request);

        /// <summary>"Deliver" --Deliver and close-->: what leaves now (if anything) goes off the shelf, and the sale ends.</summary>
        [Action("100a6070-c54a-5f0d-8424-785ed680aea5")] // the action's Id (TemplateWorkflowStepActions.Id): "Deliver" -> "Deliver and close"
        public ActionResult DeliverAndCloseOnDeliver(ActionRequest<SaleFormData> request) => Deliver(request);

        /// <summary>
        /// The sale (its Id is this process's) and its lines written as the form says, from the quote on - so a quote, an order
        /// waiting for approval and a rejected one are in the reports too: the header with its customer, currency, contact,
        /// addresses, term, the customer's order No. and validity; a line per item with its quantity, unit price, discount and
        /// its tax (by Id, under the taxes' lock - a tax a line uses never changes); a line no longer on the form goes (nothing
        /// was delivered yet). UnitCost is left as it is: the design gives no cost source, and none is made up here.
        /// </summary>
        private static ActionResult Write(ActionRequest<SaleFormData> request)
        {
            try
            {
                var context = request.Context;
                var form = request.Form;
                var data = context.Data;
                if (form.Lines?.Any(r => !string.IsNullOrWhiteSpace(r.Tax)) == true)
                    Inventory.Taxes.Hold(context); // before the taxes are read: none changes until these lines are in
                var (lines, currency) = SaleLines.Read(context, form);
                form.Currency = currency.Code;
                var customer = form.CustomerId ?? throw new StockException("Choose the customer.");

                var sales = data.Set<Inventory.Sale>();
                var sale = sales.Find(context.InstanceId);
                var isNew = sale is null;
                sale ??= new Inventory.Sale { Id = context.InstanceId };
                sale.CompanyId = customer;
                sale.CurrencyId = currency.Id;
                sale.ContactId = form.ContactId;
                sale.PaymentDays = form.PaymentDays is long days ? (int)days : null;
                sale.ValidUntil = form.ValidUntil?.Date;
                sale.ExternalReference = string.IsNullOrWhiteSpace(form.TheirOrderNo) ? null : form.TheirOrderNo.Trim();
                sale.BillingAddressId = form.BillingAddressId;
                sale.ShippingAddressId = form.ShippingAddressId;
                if (isNew)
                    sales.Add(sale);
                else
                    sales.Update(sale);

                var set = data.Set<SaleLine>();
                var existing = set.Where("SaleId = @sale", new { sale = sale.Id }).ToList();
                foreach (var gone in existing.Where(o => lines.All(l => l.Item.Id != o.ItemId)))
                    set.Remove(gone.Id);
                foreach (var line in lines)
                {
                    var row = existing.FirstOrDefault(o => o.ItemId == line.Item.Id);
                    if (row is null)
                    {
                        set.Add(new SaleLine
                        {
                            SaleId = sale.Id,
                            ItemId = line.Item.Id,
                            Quantity = line.Quantity,
                            UnitPrice = line.UnitPrice,
                            DiscountPercent = line.DiscountPercent,
                            TaxRateId = line.Tax?.Id
                        });
                        continue;
                    }
                    row.Quantity = line.Quantity;
                    row.UnitPrice = line.UnitPrice;
                    row.DiscountPercent = line.DiscountPercent;
                    row.TaxRateId = line.Tax?.Id;
                    set.Update(row); // the row as read: UnitCost stays as it was
                }
                return ActionResult.Continue();
            }
            catch (StockException problem)
            {
                return ActionResult.Reject(problem.Message);
            }
        }

        /// <summary>
        /// What leaves now (<see cref="SaleLines.ReadDeliveries"/>): off the shelf of the default warehouse (never below zero -
        /// <see cref="StockBook.Deliver"/>), kept as that line's delivery in this step (<see cref="SaleDelivery"/>), and the
        /// serial numbers chosen as the pieces that went (<see cref="ItemLotDelivery"/>). The stock's lock is taken before the
        /// rows are read, so two deliveries at the same moment cannot both send one serial number (each checks what has left
        /// under it).
        /// </summary>
        private static ActionResult Deliver(ActionRequest<SaleFormData> request)
        {
            try
            {
                var context = request.Context;
                var data = context.Data;
                var stock = new StockBook(context);
                stock.Hold();
                foreach (var line in SaleLines.ReadDeliveries(context, request.Form))
                {
                    stock.Deliver(line.Item.Id, line.Quantity);
                    data.Set<SaleDelivery>().Add(new SaleDelivery { SaleLineId = line.Line.LineId, WorkflowStepId = context.RunStepId, Quantity = line.Quantity });
                    foreach (var serial in line.Serials)
                        data.Set<ItemLotDelivery>().Add(new ItemLotDelivery { ItemLotId = serial.Id, WorkflowStepId = context.RunStepId, Quantity = 1m });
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
