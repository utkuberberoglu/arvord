using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.PriceLists
{
    public sealed partial class PriceListsProcess
    {
        /// <summary>"Currency": the currencies in use whose code or name holds what is typed, the default first.</summary>
        [Lookup("07a4eea8-b685-49b2-a376-dc93ce57b153")] // the field's Id (TemplateWorkflowFields.Id): "Currency"
        public IEnumerable<LookupItem<PriceListsFormData>> CurrencyChoices(LookupRequest<PriceListsFormData> request)
        {
            var q = request.Query.Trim();
            return request.Context.Data.Query<Currency>()
                .Where(c => !c.IsDeleted && (q == "" || c.Code.Contains(q) || c.Name.Contains(q)))
                .OrderByDescending(c => c.IsDefault).ThenBy(c => c.Code)
                .ToList()
                .Select(c => new LookupItem<PriceListsFormData>(c.Code, c.Code, c.Name))
                .ToList();
        }
    }
}
