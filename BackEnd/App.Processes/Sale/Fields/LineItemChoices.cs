using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Sale
{
    public sealed partial class SaleProcess
    {
        /// <summary>
        /// "Lines" / "Item": the items for sale with this code or name (<see cref="ItemChoices"/>, the package's one way); choosing
        /// one fills the row's default tax (Tax and the hidden Tax Id; none when the item has none in use) and its unit price from
        /// the customer's price list (empty when the list has none). The name, the unit and the amount are worked out
        /// (<see cref="SaleLines.Work"/>).
        /// </summary>
        [Lookup("e795019b-23ff-58a5-8304-052d781ef16d")] // the column's Id (TemplateWorkflowFields.Id): "Lines" / "Item"
        public IEnumerable<LookupItem<SaleFormData>> LineItemChoices(LookupRequest<SaleFormData> request)
        {
            var form = request.Form;
            var data = request.Context.Data;
            return ItemChoices.For(request, new ItemColumns<SaleFormData.LinesRow>
            {
                Tax = r => r.Tax,
                TaxId = r => r.TaxId,
                UnitPrice = r => r.UnitPrice,
                Prices = ids => SalePrices.For(data, form.CustomerId, form.Currency, ids),
                OnlyForSale = true
            });
        }

        /// <summary>"Lines" / "Tax": the company's taxes in use (Inventory.Taxes); the cell shows the name, the row's hidden Tax Id gets the tax's Id.</summary>
        [Lookup("1041335b-5663-4931-9bc5-227b39ee80f1")] // the column's Id (TemplateWorkflowFields.Id): "Lines" / "Tax"
        public IEnumerable<LookupItem<SaleFormData>> LineTaxChoices(LookupRequest<SaleFormData> request) =>
            Inventory.Taxes.LineChoices<SaleFormData, SaleFormData.LinesRow>(request, r => r.TaxId);

        /// <summary>"Delivery" / "Item": the items on this order (a row taken out by mistake can be put back), by code.</summary>
        [Lookup("95be27bd-a655-5cf2-a695-ba4301400f30")] // the column's Id (TemplateWorkflowFields.Id): "Delivery" / "Item"
        public IEnumerable<LookupItem<SaleFormData>> DeliveredItemChoices(LookupRequest<SaleFormData> request)
        {
            var q = request.Query.Trim();
            var sale = request.Context.InstanceId;
            return (from l in request.Context.Data.Query<SaleLine>()
                    where l.SaleId == sale
                    join i in request.Context.Data.Query<Item>() on l.ItemId equals i.Id
                    select new { i.Code, i.Name })
                .ToList()
                .Where(i => q == "" || i.Code.Contains(q, StringComparison.OrdinalIgnoreCase) || i.Name.Contains(q, StringComparison.OrdinalIgnoreCase))
                .OrderBy(i => i.Code, StringComparer.OrdinalIgnoreCase)
                .Select(i => new LookupItem<SaleFormData>(i.Code, i.Code, i.Name));
        }
    }
}
