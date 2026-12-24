using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Warehouses
{
    public sealed partial class WarehousesProcess
    {
        /// <summary>"Type": the warehouse types in use (main, production, finished goods...).</summary>
        [Lookup("a1e06a13-86bf-4535-b8ef-7582f0e372de")] // the field's Id (TemplateWorkflowFields.Id): "Type"
        public IEnumerable<LookupItem<WarehousesFormData>> TypeChoices(LookupRequest<WarehousesFormData> request)
        {
            var q = request.Query.Trim();
            return request.Context.Data.Query<WarehouseType>()
                .Where(t => !t.IsDeleted && (q == "" || t.Name.Contains(q)))
                .OrderBy(t => t.Name)
                .Take(ItemChoices.Listed)
                .ToList()
                .Select(t => new LookupItem<WarehousesFormData>(t.Name, t.Name))
                .ToList();
        }

        /// <summary>"Country": the countries (ISO list) whose name or code holds what is typed.</summary>
        [Lookup("66d60a03-2866-44ab-a9c2-da158feed071")] // the field's Id: "Country"
        public IEnumerable<LookupItem<WarehousesFormData>> CountryChoices(LookupRequest<WarehousesFormData> request)
        {
            var q = request.Query.Trim();
            return request.Context.Data.Query<Country>()
                .Where(c => q == "" || c.Name.Contains(q) || c.Code == q)
                .OrderBy(c => c.Name)
                .Take(ItemChoices.Listed)
                .ToList()
                .Select(c => new LookupItem<WarehousesFormData>(c.Name, c.Name, c.Code))
                .ToList();
        }
    }
}
