using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Production
{
    public sealed partial class ProductionProcess
    {
        /// <summary>
        /// What the code works out on the page, on every load and change (shown read-only, kept with the step's values - so an
        /// order that ended still shows them). Order: the item's name and unit, and "Parts it will take" - what the order would
        /// take with the recipe chosen (its default when none is), scrap and loss in, each part's Ready and state, the
        /// alternates chosen applied (OrderCheck). Production: the item's name and unit, the runs and the parts this order took
        /// when it was sent (OrderWork).
        /// </summary>
        [FieldStates]
        public void PageStates(PageRequest<ProductionFormData> request)
        {
            var form = request.Form;
            request.Computed(f => f.ItemName);
            request.Computed(f => f.Unit);
            if (request.Context.StepId == ProductionStepId)
            {
                request.Computed(f => f.Runs);
                request.Computed(f => f.Taken);
                if (OrderWork.Read(request.Context) is not { } work)
                    return;
                form.ItemName = work.Item.Name;
                form.Unit = work.Unit.Code;
                form.Runs = work.RunRows(CompanyClock.Of(request.Context));
                form.Taken = work.TakenRows();
                return;
            }
            var check = OrderCheck.Of(request.Context, form);
            form.ItemName = check.Item?.Name;
            form.Unit = check.Unit?.Code;
            // A block the order does not need yet is not there: the parts before the item and the quantity are given, the
            // alternates while no part has one (and none is chosen - a choice left over stays in sight, to be taken away).
            if (check.Parts.Count == 0)
                request.Hide(f => f.Parts);
            else
            {
                request.Computed(f => f.Parts);
                form.Parts = check.PartRows();
            }
            var chosen = (form.Instead ?? []).Any(r => !string.IsNullOrWhiteSpace(r.Part) || !string.IsNullOrWhiteSpace(r.UseInstead));
            if (!chosen && check.Parts.All(p => p.Alternates.Count == 0))
                request.Hide(f => f.Instead);
        }
    }
}
