using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.SalesReport
{
    public sealed partial class SalesReportProcess
    {
        /// <summary>The report opens on the sales not closed, of every period (as it opened on the open ones before).</summary>
        [Defaults]
        public void StartNotClosed(PageRequest<SalesReportFormData> request)
        {
            request.Form.Show ??= SalesFind.NotClosed;
            request.Form.Period ??= ReportPeriod.AllTime;
        }

        /// <summary>From and To are asked only for a Custom period (Q7; the reports' one Period, ReportPeriod).</summary>
        [FieldStates]
        public void CustomDays(PageRequest<SalesReportFormData> request) =>
            ReportPeriod.ShowDays(request, request.Form.Period, f => f.From, f => f.To);

        /// <summary>"Item": the items with this code or name (the package's one way), for the sales that have it on a line.</summary>
        [Lookup("9d8961b7-7a11-4bff-a4ff-fdf78574dc7e")] // the field's Id (TemplateWorkflowFields.Id): "Item"
        public IEnumerable<LookupItem<SalesReportFormData>> ItemFindChoices(LookupRequest<SalesReportFormData> request) =>
            ItemChoices.For(request, new ItemColumns<SalesReportFormData>());

        /// <summary>"Period": Last 30 days, Last 3 months, This year, All time, Custom.</summary>
        [Lookup("07394ee6-7822-4131-ba9f-a6718222cc02")] // the field's Id (TemplateWorkflowFields.Id): "Period"
        public IEnumerable<LookupItem<SalesReportFormData>> PeriodChoices(LookupRequest<SalesReportFormData> request) =>
            ReportPeriod.Items<SalesReportFormData>();

        /// <summary>"Show": Not closed, Quote, Waiting for approval, Ordered, Delivered in part, Closed, Rejected, Quote closed, Cancelled, All.</summary>
        [Lookup("edc41331-0713-47cb-9af5-54af36a1c11c")] // the field's Id (TemplateWorkflowFields.Id): "Show"
        public IEnumerable<LookupItem<SalesReportFormData>> ShowChoices(LookupRequest<SalesReportFormData> request) =>
            SalesFind.ShowChoices.Select(s => new LookupItem<SalesReportFormData>(s, s));
    }
}
