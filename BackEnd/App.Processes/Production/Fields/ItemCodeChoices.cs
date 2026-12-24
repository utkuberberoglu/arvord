using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Production
{
    public sealed partial class ProductionProcess
    {
        /// <summary>
        /// "Item": the items in use whose code or name holds what is typed (the exact code first, then by code); the value is the
        /// code, shown with the name. Choosing one fills Recipe with the item's default recipe - so a "Make" button that fills the
        /// code (Stock report, Reorder suggestions) brings the recipe too.
        /// </summary>
        [Lookup("c2bfaa91-6c66-53c9-9869-c7acef9455b0")] // the field's Id (TemplateWorkflowFields.Id): "Item"
        public IEnumerable<LookupItem<ProductionFormData>> ItemCodeChoices(LookupRequest<ProductionFormData> request)
        {
            var q = request.Query.Trim();
            var data = request.Context.Data;
            var items = data.Query<Item>()
                .Where(i => !i.IsDeleted && (q == "" || i.Code.Contains(q) || i.Name.Contains(q)))
                .OrderBy(i => i.Code == q ? 0 : 1)
                .ThenBy(i => i.Code)
                .Take(ItemChoices.Listed)
                .ToList();
            var ids = items.Select(i => i.Id).ToList();
            var defaults = data.Query<ItemRecipe>().Where(r => ids.Contains(r.ItemId) && r.IsDefault && !r.IsDeleted).ToList()
                .GroupBy(r => r.ItemId)
                .ToDictionary(g => g.Key, g => g.First());
            return items.Select(i => new LookupItem<ProductionFormData>(i.Code, i.Code, i.Name)
                .Fill(f => f.Recipe, defaults.TryGetValue(i.Id, out var recipe) ? new Reference(recipe.Id, recipe.Name) : null));
        }
    }
}
