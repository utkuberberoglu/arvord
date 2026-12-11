using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.ItemCard
{
    public sealed partial class ItemCardProcess
    {
        // How many choices a list holds (as the Code list).
        private const int Listed = ItemChoices.Listed;

        /// <summary>"Unit": the units in use (pcs, kg...); every quantity of the item is in it.</summary>
        [Lookup("befca942-6227-5f76-a19d-1f9b0fe7033a")] // the field's Id (TemplateWorkflowFields.Id): "Unit"
        public IEnumerable<LookupItem<ItemCardFormData>> UnitChoices(LookupRequest<ItemCardFormData> request) => Units(request, exceptOwn: false);

        /// <summary>"Other units" -> "Unit": the units in use but the item's own.</summary>
        [Lookup("09f75302-d330-4c40-81c6-20ecfaa05628")] // the column's Id: "Other units" -> "Unit"
        public IEnumerable<LookupItem<ItemCardFormData>> OtherUnitChoices(LookupRequest<ItemCardFormData> request) => Units(request, exceptOwn: true);

        /// <summary>"Barcodes" -> "Unit": the item's own unit and the other units on the card (a box's barcode is the box's).</summary>
        [Lookup("bdbb8e6d-fd94-4280-9812-249cef7f7e41")] // the column's Id: "Barcodes" -> "Unit"
        public IEnumerable<LookupItem<ItemCardFormData>> BarcodeUnitChoices(LookupRequest<ItemCardFormData> request)
        {
            var form = request.Form;
            var codes = new[] { form.Unit }.Concat((form.OtherUnits ?? []).Select(u => u.Unit))
                .Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var q = request.Query.Trim();
            return codes.Where(c => q == "" || c.Contains(q, StringComparison.OrdinalIgnoreCase))
                .Select(c => new LookupItem<ItemCardFormData>(c, c, string.Equals(c, form.Unit?.Trim(), StringComparison.OrdinalIgnoreCase) ? "The item's own unit" : null))
                .ToList();
        }

        private static List<LookupItem<ItemCardFormData>> Units(LookupRequest<ItemCardFormData> request, bool exceptOwn)
        {
            var q = request.Query.Trim();
            var own = exceptOwn ? request.Form.Unit?.Trim() ?? "" : "";
            return request.Context.Data.Query<UnitOfMeasure>()
                .Where(u => !u.IsDeleted && (q == "" || u.Code.Contains(q) || u.Name.Contains(q)))
                .OrderBy(u => u.Code)
                .ToList()
                .Where(u => !string.Equals(u.Code, own, StringComparison.OrdinalIgnoreCase))
                .Take(Listed)
                .Select(u => new LookupItem<ItemCardFormData>(u.Code, u.Code, u.Name))
                .ToList();
        }

        /// <summary>"Tracking": how the item's pieces are followed - not at all, by lot, or each by a serial number.</summary>
        [Lookup("6c6107a5-4bfd-4c1a-a0e1-102abf64cba1")] // the field's Id: "Tracking"
        public IEnumerable<LookupItem<ItemCardFormData>> TrackingChoices(LookupRequest<ItemCardFormData> request) =>
        [
            new(nameof(ItemTracking.None), nameof(ItemTracking.None), "No lot or serial"),
            new(nameof(ItemTracking.Lot), nameof(ItemTracking.Lot), "A lot number for what comes in or is made at once"),
            new(nameof(ItemTracking.Serial), nameof(ItemTracking.Serial), "A serial number for each piece")
        ];

        /// <summary>"Tax": the item's default tax, one of the company's taxes in use (Inventory.Taxes), chosen by its Id.</summary>
        [Lookup("4b151c62-410c-4adc-8796-52d953c51bb7")] // the field's Id: "Tax"
        public IEnumerable<LookupItem<ItemCardFormData>> TaxRateChoices(LookupRequest<ItemCardFormData> request) =>
            Inventory.Taxes.Choices(request);

        /// <summary>"Brand": the brands in use; a name not among them is added when the item is saved.</summary>
        [Lookup("af50cc73-71f6-4d1c-b3a2-dba9c328c98b")] // the field's Id: "Brand"
        public IEnumerable<LookupItem<ItemCardFormData>> BrandChoices(LookupRequest<ItemCardFormData> request)
        {
            var q = request.Query.Trim();
            return request.Context.Data.Query<Brand>()
                .Where(b => !b.IsDeleted && (q == "" || b.Name.Contains(q)))
                .OrderBy(b => b.Name)
                .Take(Listed)
                .ToList()
                .Select(b => new LookupItem<ItemCardFormData>(b.Name, b.Name))
                .ToList();
        }

        /// <summary>"Reorder levels" -> "Warehouse": the warehouses in use, the default first.</summary>
        [Lookup("dad7428e-1239-4db3-83db-9a4dc09e653b")] // the column's Id: "Reorder levels" -> "Warehouse"
        public IEnumerable<LookupItem<ItemCardFormData>> WarehouseChoices(LookupRequest<ItemCardFormData> request)
        {
            var q = request.Query.Trim();
            return WarehouseStock.InUse(request.Context.Data)
                .Where(w => q == "" || w.Name.Contains(q, StringComparison.OrdinalIgnoreCase))
                .Take(Listed)
                .Select(w => new LookupItem<ItemCardFormData>(w.Name, w.Name, w.IsDefault ? w.TypeName + " · default" : w.TypeName))
                .ToList();
        }

        /// <summary>"Sale prices" -> "Price list": the price lists in use, with their currency.</summary>
        [Lookup("1d027c98-fd21-4381-9e87-c3cbede77d94")] // the column's Id: "Sale prices" -> "Price list"
        public IEnumerable<LookupItem<ItemCardFormData>> PriceListChoices(LookupRequest<ItemCardFormData> request)
        {
            var q = request.Query.Trim();
            var data = request.Context.Data;
            var currencies = Currencies.All(data);
            return PriceListUse.InUse(data)
                .Where(l => q == "" || l.Name.Contains(q, StringComparison.OrdinalIgnoreCase))
                .Take(Listed)
                .Select(l => new LookupItem<ItemCardFormData>(l.Name, l.Name, currencies.GetValueOrDefault(l.CurrencyId)?.Code))
                .ToList();
        }

        /// <summary>"Recipes" -> "Part": an item in use, by code or name (the package's one item choice).</summary>
        [Lookup("cfce89cf-b0d7-4b4e-8137-3c59acf02eff")] // the column's Id: "Recipes" -> "Part"
        public IEnumerable<LookupItem<ItemCardFormData>> PartChoices(LookupRequest<ItemCardFormData> request) =>
            ItemChoices.For(request, new ItemColumns<ItemCardFormData.RecipesRow>());

        /// <summary>"Alternates" -> "Item": an item in use, by code or name.</summary>
        [Lookup("a0a8a397-e1c7-4b30-b095-0a65307ce469")] // the column's Id: "Alternates" -> "Item"
        public IEnumerable<LookupItem<ItemCardFormData>> AlternateChoices(LookupRequest<ItemCardFormData> request) =>
            ItemChoices.For(request, new ItemColumns<ItemCardFormData.AlternatesRow>());

        /// <summary>"Suppliers" -> "Supplier": the suppliers in use, by code or name.</summary>
        [Lookup("a37dabb8-93bd-5f59-99b1-80d9cbebd957")] // the column's Id: "Suppliers" -> "Supplier"
        public IEnumerable<LookupItem<ItemCardFormData>> SupplierChoices(LookupRequest<ItemCardFormData> request)
        {
            var q = request.Query.Trim();
            return request.Context.Data.Query<Company>()
                .Where(c => !c.IsDeleted && c.IsSupplier && (q == "" || c.Code.Contains(q) || c.Name.Contains(q)))
                .OrderBy(c => c.Name)
                .Take(Listed)
                .ToList()
                .Select(c => new LookupItem<ItemCardFormData>(c.Code, c.Code, c.Name))
                .ToList();
        }
    }
}
