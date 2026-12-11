using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.SalesReport
{
    public sealed partial class SalesReportProcess
    {
        /// <summary>"Customer": the active customers with this code or name.</summary>
        [Lookup("58c15914-040f-594c-9655-e59fd6674759")] // the field's Id (TemplateWorkflowFields.Id): "Customer"
        public IEnumerable<LookupItem<SalesReportFormData>> CustomerChoices(LookupRequest<SalesReportFormData> request)
        {
            var q = request.Query.Trim();
            return request.Context.Data.Query<Company>()
                .Where(c => !c.IsDeleted && c.IsCustomer && (q == "" || c.Code.Contains(q) || c.Name.Contains(q)))
                .OrderBy(c => c.Name)
                .Take(20)
                .ToList()
                .Select(c => new LookupItem<SalesReportFormData>(new Reference(c.Id, c.Name), c.Name, c.Code));
        }
    }
}
