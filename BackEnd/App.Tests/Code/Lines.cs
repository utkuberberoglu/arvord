using App.Sdk;

namespace App.Tests.Code.Lines
{
    /// <summary>
    /// The tests' process whose form carries a document's lines (SDK 1.17): a table whose item code is chosen per row from
    /// the code's list (filling the row's name), whose total the code works out (read-only in the editable table), and whose
    /// supplier is a Dropdown column (2026-12-04: a record chosen per row, its Id kept; a nut's choice fills its usual one). Its
    /// design is made once per test API with these Ids (CodedDesigns.LinesAsync): Start ("Send") -> Check (the initiator).
    /// </summary>
    [Process(LinesProcess.Id)]
    public sealed class LinesProcess : ProcessDefinition<LinesForm>
    {
        public const string Id = "0cf2835b-0c9a-4d3f-8293-25bc13e69bfe";
        public const string LinesId = "d6d71c4e-2944-4689-8001-44fc116414bd";
        public const string ItemCodeId = "e6b1d07d-4751-46aa-9439-26095820a5b0";
        public const string ItemNameId = "2c6ff8ab-3c28-4a39-bcd3-90b899d58ae8";
        public const string QuantityId = "96526835-bae4-4f3b-abef-134d4ef4449c";
        public const string TotalId = "e3fd4e6f-2aa1-404e-b9aa-3337e9832a50";
        public const string SupplierId = "7a4e2c91-5b3d-4f6a-8e1c-2d9b0f7a6c35";

        public static readonly Reference Acme = new(Guid.Parse("1f6b8d24-3c5e-4a7f-9b0d-6e2c4a8f1b93"), "Acme");
        public static readonly Reference Globex = new(Guid.Parse("8c3a5e17-9d2f-4b6c-a1e8-4f7b0d2c9e56"), "Globex");

        private static readonly (string Code, string Name, Reference? Supplier)[] Items = [("A-1", "Bolt", null), ("B-2", "Nut", Globex)];

        // A row's item: by code or name; choosing one fills the row's name - and a nut's its usual supplier (a Dropdown column).
        [Lookup(ItemCodeId)]
        public IEnumerable<LookupItem<LinesForm>> ItemChoices(LookupRequest<LinesForm> request) =>
            Items.Where(i => i.Code.Contains(request.Query, StringComparison.OrdinalIgnoreCase) || i.Name.Contains(request.Query, StringComparison.OrdinalIgnoreCase))
                .Select(i =>
                {
                    var item = new LookupItem<LinesForm>(i.Code, $"{i.Code} {i.Name}").FillColumn<LineRow>(r => r.ItemName, i.Name);
                    return i.Supplier is { } usual ? item.FillColumn<LineRow>(r => r.Supplier, usual) : item;
                });

        // A row's supplier: chosen by name, its Id kept.
        [Lookup(SupplierId)]
        public IEnumerable<LookupItem<LinesForm>> SupplierChoices(LookupRequest<LinesForm> request) =>
            new[] { Acme, Globex }.Where(s => s.Text.Contains(request.Query, StringComparison.OrdinalIgnoreCase))
                .Select(s => new LookupItem<LinesForm>(s, s.Text));

        // Every row's total is twice its quantity, worked out here.
        [FieldStates]
        public void States(PageRequest<LinesForm> request)
        {
            request.ComputedColumn<LineRow>(r => r.Total);
            foreach (var line in request.Form.Lines ?? [])
                line.Total = line.Quantity * 2;
        }

        // What the code reads of each row's supplier: the chosen record's Id (null: none chosen).
        [Command("suppliers", ReadOnly = true)]
        public object Suppliers(CommandRequest<LinesForm> request) => (request.Form.Lines ?? []).Select(l => l.SupplierId).ToList();
    }

    public sealed class LinesForm
    {
        [Field(LinesProcess.LinesId)] public List<LineRow>? Lines { get; set; }
    }

    public sealed class LineRow
    {
        [Field(LinesProcess.ItemCodeId)] public string? ItemCode { get; set; }
        [Field(LinesProcess.ItemNameId)] public string? ItemName { get; set; }
        [Field(LinesProcess.QuantityId)] public decimal? Quantity { get; set; }
        [Field(LinesProcess.TotalId)] public decimal? Total { get; set; }
        [Field(LinesProcess.SupplierId)] public Reference? Supplier { get; set; }
        public Guid? SupplierId => Supplier?.Id;
    }
}
