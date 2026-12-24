using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A supplier's prices (<see cref="SupplierPrice"/>) for an order, the one place: which price an order of a quantity gets,
    /// which price a purchase line was chosen from, and the supplier's least order (<see cref="SupplierItem.MinOrderQuantity"/>).
    ///
    /// A price is valid on a day when it is not removed from use and its ValidUntil is empty or not before that day. Its
    /// Quantity is "for quantity": the price holds for an order of at least that many (a bulk price); empty, for any
    /// quantity. An order of a quantity gets the lowest valid price that holds for it; among equal prices the one for the
    /// largest quantity, then the one valid longest (no end first), then the lowest Id - so the same rows always give the
    /// same answer.
    /// </summary>
    public static class SupplierPrices
    {
        /// <summary>Whether a price can be taken on this day (in use, not past its last day).</summary>
        public static bool IsValid(SupplierPrice price, DateTime today) =>
            !price.IsDeleted && (price.ValidUntil is null || price.ValidUntil.Value.Date >= today.Date);

        /// <summary>Whether a price holds for an order of this many (its "for quantity" is empty or not above it).</summary>
        public static bool Holds(SupplierPrice price, decimal quantity) => price.Quantity is null || price.Quantity <= quantity;

        /// <summary>
        /// The price an order of this many gets among these rows (give one supplier's rows for one item in one currency):
        /// the lowest valid one that holds for the quantity, ties as the class says. Null when none.
        /// </summary>
        public static SupplierPrice? Best(IEnumerable<SupplierPrice> prices, decimal quantity, DateTime today) =>
            prices.Where(p => IsValid(p, today) && Holds(p, quantity))
                .OrderBy(p => p.UnitPrice)
                .ThenByDescending(p => p.Quantity ?? 0)
                .ThenByDescending(p => p.ValidUntil ?? DateTime.MaxValue)
                .ThenBy(p => p.Id)
                .FirstOrDefault();

        /// <summary>
        /// The price a purchase line of this many at this unit price was chosen from (PurchaseLine.SupplierPriceId): a valid
        /// price that holds for the quantity at exactly the line's price (the best such, when several); else the best price
        /// for the quantity - the one it was bargained from; null when the supplier has none.
        /// </summary>
        public static SupplierPrice? ChosenFrom(IEnumerable<SupplierPrice> prices, decimal quantity, decimal unitPrice, DateTime today)
        {
            var usable = prices.Where(p => IsValid(p, today) && Holds(p, quantity)).ToList();
            return Best(usable.Where(p => p.UnitPrice == unitPrice), quantity, today) ?? Best(usable, quantity, today);
        }

        /// <summary>Whether an order of this many is below a supplier's least order (none given: never).</summary>
        public static bool IsBelowMinimum(decimal? minOrderQuantity, decimal quantity) => minOrderQuantity is decimal least && quantity < least;

        /// <summary>A supplier's prices for an item in a currency, the removed ones left out.</summary>
        public static List<SupplierPrice> Of(IProcessData data, Guid companyId, Guid itemId, Guid currencyId) =>
            data.Query<SupplierPrice>()
                .Where(p => !p.IsDeleted && p.CompanyId == companyId && p.ItemId == itemId && p.CurrencyId == currencyId)
                .ToList();

        /// <summary>
        /// The supplier's price an order of this many gets today (null: none) - for a line's price left empty. today: the
        /// company's (<see cref="CompanyClock.TodayOf"/>, read once by the caller).
        /// </summary>
        public static SupplierPrice? Best(IFlowContext context, Guid companyId, Guid itemId, Guid currencyId, decimal quantity, DateTime today) =>
            Best(Of(context.Data, companyId, itemId, currencyId), quantity, today);

        /// <summary>The Id a purchase line points to (PurchaseLine.SupplierPriceId): <see cref="ChosenFrom"/> today (the company's).</summary>
        public static Guid? LinkFor(IFlowContext context, Guid companyId, Guid itemId, Guid currencyId, decimal quantity, decimal unitPrice, DateTime today) =>
            ChosenFrom(Of(context.Data, companyId, itemId, currencyId), quantity, unitPrice, today)?.Id;

        /// <summary>
        /// Why an order of this many of an item is too small for the supplier, for the person ("LG-72 Steel leg: Northgate
        /// Drives sells at least 12 pcs; order 12 or more."); null when it is not (or the supplier gives no least order).
        /// </summary>
        public static string? BelowMinimum(IFlowContext context, Guid companyId, Item item, decimal quantity)
        {
            var data = context.Data;
            var least = data.Query<SupplierItem>().Where(s => s.CompanyId == companyId && s.ItemId == item.Id)
                .Select(s => s.MinOrderQuantity).FirstOrDefault();
            if (!IsBelowMinimum(least, quantity))
                return null;
            var supplier = data.Query<Company>().Where(c => c.Id == companyId).Select(c => c.Name).FirstOrDefault() ?? "The supplier";
            var unit = data.Query<UnitOfMeasure>().First(u => u.Id == item.UnitOfMeasureId);
            var amount = ItemLines.Text(least!.Value, unit);
            return $"{item.Code} {item.Name}: {supplier} sells at least {amount} {unit.Code}; order {amount} or more.";
        }
    }
}
