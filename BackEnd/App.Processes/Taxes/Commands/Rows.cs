using App.Sdk;

namespace App.Processes.Taxes
{
    public sealed partial class TaxesProcess
    {
        /// <summary>
        /// The taxes in use (Inventory.Taxes.InUse: by name) whose name holds the search: name, rate (Inventory.Taxes.RateText: up
        /// to four decimals, no trailing zeros, a % sign - "20%", "8.875%"), how many items have it as their default tax and how
        /// many purchase and sale lines use it (Inventory.Taxes.ItemsUsing / LinesUsing). Edit opens the dialog on this page. A tax
        /// opens onto nothing.
        /// </summary>
        [RowAction(typeof(TaxesProcess), "Edit", Fill = "Tax=Id")]
        [Command("rows", ReadOnly = true)]
        public object Rows(CommandRequest<TaxesFormData> request)
        {
            var context = request.Context;
            var search = request.Form.Search?.Trim() ?? "";
            var items = Inventory.Taxes.ItemsUsing(context);
            var lines = Inventory.Taxes.LinesUsing(context);
            return Inventory.Taxes.InUse(context)
                .Where(t => search == "" || t.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
                .Select(t => new
                {
                    t.Id,
                    t.Name,
                    Rate = Inventory.Taxes.RateText(t.Percentage),
                    Items = items.GetValueOrDefault(t.Id),
                    Lines = lines.GetValueOrDefault(t.Id)
                })
                .ToList();
        }
    }
}
