using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Production
{
    public sealed partial class ProductionProcess
    {
        /// <summary>
        /// "order" (read only; the Order page's script): what the page shows around its fields as they are typed - the facts
        /// that help choose how many (Ready now, the reorder level, what open sales need), why the order cannot be sent yet
        /// (null when it can: OrderCheck.Problem) and the codes of the parts that are short (their lines are tinted).
        /// </summary>
        [Command("order", ReadOnly = true)]
        public object Order(CommandRequest<ProductionFormData> request)
        {
            var check = OrderCheck.Of(request.Context, request.Form);
            return new
            {
                Facts = check.Facts(request.Context),
                check.Problem,
                ShortCodes = check.Parts.Where(p => p.Short > 0).Select(p => p.Part.Code).ToList()
            };
        }

        /// <summary>
        /// "short" (read only; the list in the Order page's "can't be sent" note): what the order is short of - what goes, the
        /// part or the alternate chosen instead of it - and how many are missing. A row's Order starts Buy with that item and
        /// that many filled, and its default tax (in use: its name and Id, as choosing the item fills them) - only for those who
        /// may start Buy.
        /// </summary>
        [RowAction(typeof(Purchase.PurchaseProcess), "Order", Fill = "Lines.ItemCode=Code;Lines.Quantity=Short;Lines.Tax=Tax;Lines.TaxId=TaxId")]
        [Command("short", ReadOnly = true)]
        public object Short(CommandRequest<ProductionFormData> request)
        {
            var taxes = Inventory.Taxes.InUseById(request.Context);
            return OrderCheck.Of(request.Context, request.Form).Parts
                .Where(p => p.Short > 0)
                .Select(p => new
                {
                    p.Going.Id, p.Going.Code, Part = p.Going.Name, Short = ItemLines.Shown(p.Short), Unit = p.Unit.Code,
                    Tax = Inventory.Taxes.Default(taxes, p.Going.TaxRateId)?.Name,
                    TaxId = Inventory.Taxes.Default(taxes, p.Going.TaxRateId)?.Id.ToString()
                })
                .ToList();
        }
    }
}
