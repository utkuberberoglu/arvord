using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.ItemHistory
{
    public sealed partial class ItemHistoryProcess
    {
        /// <summary>Opens on the last 30 days and every movement (the item comes filled from the Stock report row).</summary>
        [Defaults]
        public void FindDefaults(PageRequest<ItemHistoryFormData> request)
        {
            request.Form.Period ??= ReportPeriod.Last30Days;
            request.Form.Show ??= HistoryRules.ShowChoices[0];
        }

        /// <summary>From and To show only for a Custom period; any other choice hides them (and they do not count).</summary>
        [FieldStates]
        public void FindStates(PageRequest<ItemHistoryFormData> request) =>
            ReportPeriod.ShowDays(request, request.Form.Period, f => f.From, f => f.To);

        /// <summary>"Item": an item in use, by code or name (the package's one item choice).</summary>
        [Lookup("1c3f1923-43c7-49a7-af83-53dc3f8bb321")] // the field's Id (TemplateWorkflowFields.Id): "Item"
        public IEnumerable<LookupItem<ItemHistoryFormData>> ItemChoicesOf(LookupRequest<ItemHistoryFormData> request) =>
            ItemChoices.For(request, new ItemColumns<ItemHistoryFormData>());

        /// <summary>"Period": Last 30 days, Last 3 months, This year, All time, Custom (the reports' one Period, ReportPeriod).</summary>
        [Lookup("0d383288-45c0-468a-8e5b-3ad5dc910919")] // the field's Id: "Period"
        public IEnumerable<LookupItem<ItemHistoryFormData>> PeriodChoices(LookupRequest<ItemHistoryFormData> request) =>
            ReportPeriod.Items<ItemHistoryFormData>();

        /// <summary>"Show": Every movement, In, Out, Counts.</summary>
        [Lookup("acfcf1ed-03a1-4ceb-98b0-460234e3d3bd")] // the field's Id: "Show"
        public IEnumerable<LookupItem<ItemHistoryFormData>> ShowChoices(LookupRequest<ItemHistoryFormData> request) =>
            HistoryRules.ShowChoices.Select(s => new LookupItem<ItemHistoryFormData>(s, s)).ToList();
    }
}
