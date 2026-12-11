using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>One price a supplier gave: the item, its unit price and the quantity it is for (null: any quantity).</summary>
    public sealed record QuotedPrice(Item Item, decimal UnitPrice, decimal? Quantity);

    /// <summary>
    /// The one writer of the prices suppliers give (Q16: one store, two ways in - the Quote page and Buy's Quote step; read by
    /// <see cref="SupplierPrices"/>, taken out of use by Add note to a quote):
    /// each becomes a <see cref="SupplierPrice"/> of the calling step (its WorkflowStepId: who and when), in the given
    /// currency, valid until the given day (null: no end), and the supplier is linked to the item (<see cref="SupplierItem"/>,
    /// added when missing) so "who sells what" is said once. Buy's quote may be saved more than once: with replaceOwn the
    /// prices this same process wrote before are changed instead of added again, and the ones whose item left the quote are
    /// taken out of use; with skipKnown a price the supplier already has - valid, at exactly that unit price, holding for
    /// the quantity (<see cref="SupplierPrices.ChosenFrom"/>) - is not written a second time (an order filled from Prices
    /// brings its price along). Write in an action handler (it writes).
    /// </summary>
    public static class QuotedPrices
    {
        /// <summary>The prices written or changed now, in the order given (the ones already known left out).</summary>
        public static List<SupplierPrice> Write(IFlowContext context, Guid supplierId, Currency currency, DateTime? validUntil,
            IReadOnlyList<QuotedPrice> prices, bool replaceOwn, bool skipKnown)
        {
            var data = context.Data;
            var set = data.Set<SupplierPrice>();
            var today = CompanyClock.TodayOf(context);
            var own = replaceOwn ? OwnOf(context) : [];
            var written = new List<SupplierPrice>();
            foreach (var quoted in prices)
            {
                var mine = own.FirstOrDefault(p => p.ItemId == quoted.Item.Id);
                var others = SupplierPrices.Of(data, supplierId, quoted.Item.Id, currency.Id).Where(p => mine is null || p.Id != mine.Id).ToList();
                if (skipKnown && SupplierPrices.ChosenFrom(others, quoted.Quantity ?? 0, quoted.UnitPrice, today) is { } known && known.UnitPrice == quoted.UnitPrice)
                {
                    if (mine is not null && !mine.IsDeleted)
                    {
                        mine.IsDeleted = true; // what this quote said before is said by the known price now
                        set.Update(mine);
                    }
                    Link(data, supplierId, quoted.Item.Id);
                    continue;
                }
                var price = mine ?? new SupplierPrice { CompanyId = supplierId, ItemId = quoted.Item.Id };
                price.UnitPrice = quoted.UnitPrice;
                price.CurrencyId = currency.Id;
                price.Quantity = quoted.Quantity;
                price.ValidUntil = validUntil?.Date;
                price.WorkflowStepId = context.RunStepId;
                price.IsDeleted = false;
                if (mine is null)
                    set.Add(price);
                else
                    set.Update(price);
                Link(data, supplierId, quoted.Item.Id);
                written.Add(price);
            }
            // This process's own prices for items no longer on its quote leave Prices (their notes and orders keep them).
            foreach (var gone in own.Where(p => !p.IsDeleted && prices.All(q => q.Item.Id != p.ItemId)))
            {
                gone.IsDeleted = true;
                set.Update(gone);
            }
            return written;
        }

        /// <summary>
        /// A price taken out of use (Add note to a quote): it leaves Prices and new orders no longer take it; its notes and the
        /// orders made at it keep it. Refused when there is no such price in use.
        /// </summary>
        public static void TakeOutOfUse(IProcessData data, Guid priceId)
        {
            var set = data.Set<SupplierPrice>();
            var price = set.Find(priceId);
            if (price is null || price.IsDeleted)
                throw new StockException("There is no such price in use; choose another one.");
            price.IsDeleted = true;
            set.Update(price);
        }

        // The prices the steps of this process wrote, as whole rows (an update writes every column).
        private static List<SupplierPrice> OwnOf(IFlowContext context)
        {
            var instance = context.InstanceId;
            var ids = (from p in context.Data.Query<SupplierPrice>()
                       join s in context.Query<WorkflowStep>() on p.WorkflowStepId equals s.Id
                       where s.WorkflowInstanceId == instance
                       select p.Id).ToList();
            var set = context.Data.Set<SupplierPrice>();
            return ids.Select(id => set.Find(id)).OfType<SupplierPrice>().ToList();
        }

        // The supplier sells the item: its SupplierItem row, added when there is none (code, lead time and least order are
        // the Item card's to give).
        private static void Link(IProcessData data, Guid supplierId, Guid itemId)
        {
            if (!data.Query<SupplierItem>().Any(s => s.CompanyId == supplierId && s.ItemId == itemId))
                data.Set<SupplierItem>().Add(new SupplierItem { CompanyId = supplierId, ItemId = itemId });
        }
    }
}
