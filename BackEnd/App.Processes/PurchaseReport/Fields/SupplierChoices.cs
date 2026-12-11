using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.PurchaseReport
{
    public sealed partial class PurchaseReportProcess
    {
        /// <summary>Opens on the purchases not closed, started in the last three months.</summary>
        [Defaults]
        public void StartNotClosed(PageRequest<PurchaseReportFormData> request)
        {
            request.Form.Show ??= PurchaseFind.NotClosed;
            request.Form.Period ??= ReportPeriod.Last3Months;
        }

        /// <summary>From and To are asked only when the period is Custom (Q7; the reports' one Period, ReportPeriod).</summary>
        [FieldStates]
        public void Days(PageRequest<PurchaseReportFormData> request) =>
            ReportPeriod.ShowDays(request, request.Form.Period, f => f.From, f => f.To);

        /// <summary>"Supplier": the active suppliers with this code or name.</summary>
        [Lookup("80067fc8-3a73-5cd1-a502-7f52135468a0")] // the field's Id (TemplateWorkflowFields.Id): "Supplier"
        public IEnumerable<LookupItem<PurchaseReportFormData>> SupplierChoices(LookupRequest<PurchaseReportFormData> request)
        {
            var q = request.Query.Trim();
            return request.Context.Data.Query<Company>()
                .Where(c => !c.IsDeleted && c.IsSupplier && (q == "" || c.Code.Contains(q) || c.Name.Contains(q)))
                .OrderBy(c => c.Name)
                .Take(20)
                .ToList()
                .Select(c => new LookupItem<PurchaseReportFormData>(new Reference(c.Id, c.Name), c.Name, c.Code));
        }

        /// <summary>"Item": an item by code or name (the package's one item choice); the purchases that have it on a line.</summary>
        [Lookup("fd0d3bde-fffb-4bac-981d-66ab157aa9f9")] // the field's Id (TemplateWorkflowFields.Id): "Item"
        public IEnumerable<LookupItem<PurchaseReportFormData>> ItemToFind(LookupRequest<PurchaseReportFormData> request) =>
            ItemChoices.For(request, new ItemColumns<PurchaseReportFormData>());

        /// <summary>"Period": when the purchases were started.</summary>
        [Lookup("4d92d302-75ce-4609-94ac-4907347f7d58")] // the field's Id (TemplateWorkflowFields.Id): "Period"
        public IEnumerable<LookupItem<PurchaseReportFormData>> PeriodChoices(LookupRequest<PurchaseReportFormData> request) =>
            ReportPeriod.Items<PurchaseReportFormData>();

        /// <summary>"Show": which purchases, by where they are.</summary>
        [Lookup("14086be0-907f-4949-82cf-b7a5ce91eab7")] // the field's Id (TemplateWorkflowFields.Id): "Show"
        public IEnumerable<LookupItem<PurchaseReportFormData>> ShowChoices(LookupRequest<PurchaseReportFormData> request) =>
            PurchaseFind.ShowChoices.Select(s => new LookupItem<PurchaseReportFormData>(s, s));
    }
}
