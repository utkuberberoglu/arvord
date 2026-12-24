using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Production
{
    public sealed partial class ProductionProcess
    {
        /// <summary>
        /// "Recipe": the chosen item's recipes in use, the default first (marked so), then by name - all of them, whatever is
        /// typed (an item has a few). None before an item is chosen. Left empty, the order goes with the default.
        /// </summary>
        [Lookup("90161309-dc0d-4cc1-b411-319831f28904")] // the field's Id (TemplateWorkflowFields.Id): "Recipe"
        public IEnumerable<LookupItem<ProductionFormData>> RecipeChoices(LookupRequest<ProductionFormData> request)
        {
            var stock = new StockBook(request.Context);
            if (stock.ItemByCode(request.Form.ItemCode) is not { } item)
                return [];
            return stock.RecipesOf(item.Id)
                .Select(r => new LookupItem<ProductionFormData>(new Reference(r.Id, r.Name), r.IsDefault ? $"{r.Name} (default)" : r.Name))
                .ToList();
        }
    }
}
