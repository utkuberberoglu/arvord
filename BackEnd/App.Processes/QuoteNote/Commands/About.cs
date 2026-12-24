using App.Processes.Inventory;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.QuoteNote
{
    public sealed partial class QuoteNoteProcess
    {
        /// <summary>
        /// What the chosen price is, for the person writing the note (read only): "Lift motor 24 V · USD 96.00 for 12 pcs",
        /// valid until when; null when no price is chosen.
        /// </summary>
        [Command("about", ReadOnly = true)]
        public object? About(CommandRequest<QuoteNoteFormData> request)
        {
            var data = request.Context.Data;
            var id = request.Form.Quote?.Id;
            var price = id is null ? null : data.Query<SupplierPrice>().FirstOrDefault(p => p.Id == id);
            if (price is null)
                return null;
            var item = data.Query<Item>().First(i => i.Id == price.ItemId);
            var unit = data.Query<UnitOfMeasure>().First(u => u.Id == item.UnitOfMeasureId);
            var currency = Currencies.All(data)[price.CurrencyId];
            var amount = price.Quantity is decimal quantity ? $"for {ItemLines.Text(quantity, unit, withUnit: true)}" : "for any quantity";
            return new
            {
                Price = $"{item.Name} · {currency.Code} {Money.PriceText(price.UnitPrice, currency)} {amount}",
                ValidUntil = price.IsDeleted ? "Out of use" : price.ValidUntil is DateTime until ? TradeState.Day(until) : "No end"
            };
        }

        /// <summary>"Notes so far" on the chosen price, newest first: when, who wrote it (the step that wrote it), the note.</summary>
        [Command("notes", ReadOnly = true)]
        public object Notes(CommandRequest<QuoteNoteFormData> request)
        {
            if (request.Form.Quote?.Id is not Guid price)
                return Array.Empty<object>();
            return (from n in request.Context.Data.Query<SupplierPriceNote>()
                    where n.SupplierPriceId == price
                    join s in request.Context.Query<WorkflowStep>() on n.WorkflowStepId equals s.Id
                    join a in request.Context.Query<WorkflowStepAction>() on s.WorkflowStepActionId equals a.Id
                    join u in request.Context.Query<User>() on a.UserId equals u.Id
                    orderby a.CreatedAt descending
                    select new { n.Id, When = a.CreatedAt, u.FirstName, u.LastName, n.Text })
                .ToList()
                // Stored UTC and read back without its zone: marked UTC, the list shows it in the viewer's time (as the product's own lists do).
                .Select(n => new { n.Id, When = DateTime.SpecifyKind(n.When, DateTimeKind.Utc), By = $"{n.FirstName} {n.LastName}", Note = n.Text });
        }
    }
}
