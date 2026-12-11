using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.ItemCard
{
    public sealed partial class ItemCardProcess
    {
        // The card's lengths: the columns' (Item, Brand).
        private const int CodeLength = 50;
        private const int NameLength = 200;
        private const int LotPrefixLength = 20;
        private const int ModelLength = 100;
        private const int BrandLength = 100;

        /// <summary>
        /// "Item" --Save-->: a new code adds the item, a known one changes it, a removed one is put back (its "Remove from use"
        /// unticked). What the card shows is what is saved (EXPERIENCE.md "Item"): the item's own values, its picture and
        /// documents, reorder levels, other units and barcodes, sale prices, recipes, alternates and suppliers - a row taken
        /// off a table (or a table emptied) is removed. Rows the card does not show are kept: a removed warehouse's reorder
        /// level, a removed price list's price, a removed company's link, an alternate removed from use.
        /// "Remove from use" (set only by the page's confirmation) takes the item out of the lists - its history stays -
        /// unless RemoveFromUse.ItemProblem says why it cannot go; nothing else is changed then. Anything refused rolls the
        /// whole save back.
        /// A known code saves only the card that was opened for it (OpenedItem, which choosing the code from the list fills
        /// with the item's Id): a code typed over an empty card - or over another item's card - would write that card over the
        /// item and wipe its recipes, suppliers and pictures, so it is refused with what to do.
        /// </summary>
        [Action("da370f21-9b89-59f7-94d5-f2144fb18c31")] // the action's Id (TemplateWorkflowStepActions.Id): "Item" -> "Save"
        public ActionResult SaveItemOnSave(ActionRequest<ItemCardFormData> request)
        {
            var form = request.Form;
            var context = request.Context;
            var data = context.Data;
            var stock = new StockBook(context);
            try
            {
                var code = form.ItemCode?.Trim() ?? "";
                if (code.Length == 0)
                    return ActionResult.Reject("Give the item a code.");
                if (code.Length > CodeLength)
                    return ActionResult.Reject($"An item's code is at most {CodeLength} characters.");
                var items = data.Set<Item>();
                var item = stock.ItemByCode(code) ?? RemovedItem(data, code);
                if (item is not null && !RecordForms.IsOpened(form.OpenedItem, item.Id))
                    return ActionResult.Reject($"{item.Code} is an item already. Choose it from the Code list to open its card, then change it and save.");

                if (form.RemoveFromUse == true)
                {
                    if (item is null)
                        return ActionResult.Reject($"There is no item with the code \"{code}\" to remove.");
                    if (item.IsDeleted)
                        return ActionResult.Continue(); // already removed: it stays so
                    if (RemoveFromUse.ItemProblem(context, item.Id) is string problem)
                        return ActionResult.Reject(problem);
                    item.IsDeleted = true;
                    items.Update(item);
                    return ActionResult.Continue();
                }

                var name = form.ItemName?.Trim() ?? "";
                if (name.Length == 0)
                    return ActionResult.Reject("Give the item a name.");
                if (name.Length > NameLength)
                    return ActionResult.Reject($"An item's name is at most {NameLength} characters.");
                var unit = stock.UnitByCode(form.Unit);
                if (unit is null && !string.IsNullOrWhiteSpace(form.Unit))
                    return ActionResult.Reject($"There is no unit \"{form.Unit.Trim()}\". Use one of: {stock.UnitCodes()}.");
                if (unit is null && item is null)
                    return ActionResult.Reject($"Give the item's unit: one of {stock.UnitCodes()}.");

                var isNew = item is null;
                item ??= new Item { Code = code };
                item.Name = name;
                item.UnitOfMeasureId = unit?.Id ?? item.UnitOfMeasureId;
                item.IsForSale = form.ForSale == true;
                item.Tracking = Tracking(form.Tracking);
                item.LotPrefix = Text(form.LotPrefix, LotPrefixLength, "Lot prefix");
                item.ShelfLifeDays = form.ShelfLifeDays switch
                {
                    null => (int?)null,
                    < 0 => throw new StockException("Shelf life (days) cannot be negative."),
                    > int.MaxValue => throw new StockException("Shelf life (days) is too large."),
                    long days => (int)days
                };
                if (Inventory.Taxes.DefaultProblem(context, form.TaxRateId) is string taxProblem)
                    return ActionResult.Reject("Tax: " + taxProblem);
                item.TaxRateId = form.TaxRateId;
                item.WeightKg = NotNegative(form.WeightKg, "Weight (kg)");
                item.LengthMm = NotNegative(form.LengthMm, "Length (mm)");
                item.WidthMm = NotNegative(form.WidthMm, "Width (mm)");
                item.HeightMm = NotNegative(form.HeightMm, "Height (mm)");
                item.BrandId = BrandId(data, form.Brand);
                item.Model = Text(form.Model, ModelLength, "Model");
                item.IsDeleted = false; // a removed item saved with "Remove from use" unticked is put back
                if (isNew)
                {
                    item = items.Add(item);
                    stock.AddItem(item.Id);
                }
                else
                    items.Update(item);

                SaveFiles(data, item.Id, form.Images, form.Documents);
                SaveReorderLevels(data, stock, item, form.ReorderLevels);
                SaveUnitsAndBarcodes(data, stock, item, form.OtherUnits, form.Barcodes);
                SavePrices(data, item.Id, form.Prices);
                SaveRecipes(stock, item, form.Recipes);
                SaveAlternates(data, stock, item, form.Alternates);
                SaveSuppliers(data, stock, item, form.Suppliers);
                return ActionResult.Continue();
            }
            catch (StockException problem)
            {
                return ActionResult.Reject(problem.Message);
            }
        }

        // "None", "Lot" or "Serial" (empty: None).
        private static ItemTracking Tracking(string? text)
        {
            var value = text?.Trim() ?? "";
            if (value.Length == 0)
                return ItemTracking.None;
            foreach (var tracking in Enum.GetValues<ItemTracking>())
                if (string.Equals(tracking.ToString(), value, StringComparison.OrdinalIgnoreCase))
                    return tracking;
            throw new StockException($"Tracking is one of {string.Join(", ", Enum.GetNames<ItemTracking>())}.");
        }

        // A text value, trimmed (empty: none), at most so long.
        private static string? Text(string? value, int length, string field)
        {
            var text = value?.Trim() ?? "";
            if (text.Length > length)
                throw new StockException($"{field} is at most {length} characters.");
            return text.Length == 0 ? null : text;
        }

        private static decimal? NotNegative(decimal? value, string field) =>
            value is < 0 ? throw new StockException($"{field} cannot be negative.") : value;

        // The brand in use with this name; a new name adds the brand (a brand is entered once). Empty: none.
        private static Guid? BrandId(IProcessData data, string? name)
        {
            var text = Text(name, BrandLength, "Brand");
            if (text is null)
                return null;
            return data.Query<Brand>().Where(b => !b.IsDeleted && b.Name == text).Select(b => (Guid?)b.Id).FirstOrDefault()
                ?? data.Set<Brand>().Add(new Brand { Name = text }).Id;
        }
    }
}
