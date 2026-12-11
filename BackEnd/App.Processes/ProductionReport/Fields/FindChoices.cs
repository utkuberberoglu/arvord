using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.ProductionReport
{
    public sealed partial class ProductionReportProcess
    {
        /// <summary>Opens on the orders not finished, of all time (as the report did before it had a Period).</summary>
        [Defaults]
        public void StartFinding(PageRequest<ProductionReportFormData> request)
        {
            request.Form.Period ??= ReportPeriod.AllTime;
            request.Form.Show ??= ReportRules.NotFinished;
        }

        /// <summary>From and To show only for a Custom period; any other choice hides them (and they do not count).</summary>
        [FieldStates]
        public void FindStates(PageRequest<ProductionReportFormData> request) =>
            ReportPeriod.ShowDays(request, request.Form.Period, f => f.From, f => f.To);

        /// <summary>"Period": Last 30 days, Last 3 months, This year, All time, Custom (the reports' one Period, ReportPeriod).</summary>
        [Lookup("de19f904-b7d8-4f5e-af48-378de7a6d716")] // the field's Id (TemplateWorkflowFields.Id): "Period"
        public IEnumerable<LookupItem<ProductionReportFormData>> PeriodChoices(LookupRequest<ProductionReportFormData> request) =>
            ReportPeriod.Items<ProductionReportFormData>();

        /// <summary>"Show": Not finished, Made, Cancelled, All.</summary>
        [Lookup("fdf56493-da99-4d4e-86c3-11a9842d3194")] // the field's Id (TemplateWorkflowFields.Id): "Show"
        public IEnumerable<LookupItem<ProductionReportFormData>> ShowChoices(LookupRequest<ProductionReportFormData> request) =>
            ReportRules.ShowChoices.Select(s => new LookupItem<ProductionReportFormData>(s, s)).ToList();
    }
}
