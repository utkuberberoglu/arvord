using System.Linq.Expressions;
using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// The company's taxes, the one door to them (owner's decision 2026-11-25), as <see cref="StockBook"/> is stock's: nothing
    /// else writes <see cref="TaxRate"/>, and every page and line reads the taxes through here. A tax is the company's own - a
    /// name it types and a rate, 0-100 with up to <see cref="RateDecimals"/> decimals; the package builds in none. Any number of
    /// them, one list for buying and selling, none required. A line, an item and a field point to a tax by its Id, never by its
    /// name: a name is freed when its tax is taken out of use and may be given to another.
    /// A tax a document line uses never changes (<see cref="Save"/>: a different name or rate is a new tax, the items whose
    /// default it was move to the new one, the old one is taken out of use), so an old document reads as it was issued; a line
    /// keeps its tax after the tax is taken out of use. The writes take the taxes' lock (<see cref="Hold"/>), as the lines'
    /// writers do before they link a tax, so "a line uses it" cannot change between the check and the write.
    /// Problems are thrown as <see cref="StockException"/>, a sentence that says what to do.
    /// Beside it is the Taxes page's folder (App.Processes.Taxes): outside this module the class is written Inventory.Taxes, as
    /// the folder's namespace takes the bare name.
    /// </summary>
    public static class Taxes
    {
        /// <summary>The longest name a tax keeps (TaxRate.Name).</summary>
        public const int NameLength = 100;

        /// <summary>The decimals a rate keeps (TaxRate.Percentage, DECIMAL(7,4)).</summary>
        public const int RateDecimals = 4;

        // ---- Reading ----------------------------------------------------------------------------

        /// <summary>The taxes in use, by name.</summary>
        public static IReadOnlyList<TaxRate> InUse(IFlowContext context) =>
            context.Data.Query<TaxRate>().Where(t => !t.IsDeleted).ToList()
                .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).ThenBy(t => t.Percentage)
                .ToList();

        /// <summary>
        /// Whether any tax is in use: a company that defined none has no tax to choose on its lines and no Tax row in its totals
        /// (worked out from the data, no setting).
        /// </summary>
        public static bool AnyInUse(IFlowContext context) => context.Data.Query<TaxRate>().Any(t => !t.IsDeleted);

        /// <summary>The taxes in use by Id, read once for a list: an item's default is looked up in it (<see cref="Default"/>).</summary>
        public static IReadOnlyDictionary<Guid, TaxRate> InUseById(IFlowContext context) => InUse(context).ToDictionary(t => t.Id);

        /// <summary>An item's default tax when it is in use (null: none, or taken out of use - then nothing is filled).</summary>
        public static TaxRate? Default(IReadOnlyDictionary<Guid, TaxRate> inUse, Guid? taxRateId) =>
            taxRateId is Guid id ? inUse.GetValueOrDefault(id) : null;

        /// <summary>These taxes by Id, those taken out of use too: what stored lines and items point to.</summary>
        public static Dictionary<Guid, TaxRate> Of(IFlowContext context, IEnumerable<Guid?> taxIds)
        {
            var wanted = taxIds.OfType<Guid>().Distinct().ToList();
            return wanted.Count == 0
                ? new Dictionary<Guid, TaxRate>()
                : context.Data.Query<TaxRate>().Where(t => wanted.Contains(t.Id)).ToList().ToDictionary(t => t.Id);
        }

        /// <summary>The tax a stored line or an item points to, from <see cref="Of"/> (null: none).</summary>
        public static TaxRate? Find(IReadOnlyDictionary<Guid, TaxRate> taxes, Guid? taxRateId) =>
            taxRateId is Guid id ? taxes.GetValueOrDefault(id) : null;

        /// <summary>Per tax in use, how many items in use have it as their default (0 when none).</summary>
        public static IReadOnlyDictionary<Guid, int> ItemsUsing(IFlowContext context)
        {
            var counts = context.Data.Query<Item>().Where(i => !i.IsDeleted && i.TaxRateId != null).Select(i => i.TaxRateId).ToList()
                .OfType<Guid>().GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
            return InUse(context).ToDictionary(t => t.Id, t => counts.GetValueOrDefault(t.Id));
        }

        /// <summary>Per tax in use, how many purchase and sale lines point to it (0 when none).</summary>
        public static IReadOnlyDictionary<Guid, int> LinesUsing(IFlowContext context)
        {
            var data = context.Data;
            var counts = data.Query<PurchaseLine>().Where(l => l.TaxRateId != null).Select(l => l.TaxRateId).ToList()
                .Concat(data.Query<SaleLine>().Where(l => l.TaxRateId != null).Select(l => l.TaxRateId).ToList())
                .OfType<Guid>().GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
            return InUse(context).ToDictionary(t => t.Id, t => counts.GetValueOrDefault(t.Id));
        }

        /// <summary>Whether a purchase's or a sale's line points to this tax: then its name and rate never change.</summary>
        public static bool IsUsed(IFlowContext context, Guid taxId) =>
            context.Data.Query<PurchaseLine>().Any(l => l.TaxRateId == taxId) || context.Data.Query<SaleLine>().Any(l => l.TaxRateId == taxId);

        /// <summary>A rate as the pages write it: "20%", "8.875%".</summary>
        public static string RateText(decimal percentage) => ItemLines.Number(percentage) + "%";

        /// <summary>
        /// Whether a document's totals have a Tax row: a tax is in use, or one of its lines has a tax (a document written while
        /// one was in use reads as it was).
        /// </summary>
        public static bool Shown(IFlowContext context, IEnumerable<DocumentLine> lines) => lines.Any(l => l.Tax is not null) || AnyInUse(context);

        // ---- Choosing ---------------------------------------------------------------------------

        /// <summary>A Tax field's choices (a Reference to the tax, its name shown): the taxes in use whose name holds what is typed, with their rate.</summary>
        public static List<LookupItem<TForm>> Choices<TForm>(LookupRequest<TForm> request) where TForm : class =>
            Matching(request).Select(t => new LookupItem<TForm>(new Reference(t.Id, t.Name), t.Name, RateText(t.Percentage))).ToList();

        /// <summary>
        /// A lines table's Tax column's choices: the taxes in use whose name holds what is typed, with their rate. The cell shows
        /// the tax's name; the row's Tax Id column (taxId) gets its Id, which is what the line is written from (<see cref="LineTaxes"/>).
        /// </summary>
        public static List<LookupItem<TForm>> LineChoices<TForm, TRow>(LookupRequest<TForm> request, Expression<Func<TRow, object?>> taxId)
            where TForm : class where TRow : class =>
            Matching(request).Select(t => new LookupItem<TForm>(t.Name, t.Name, RateText(t.Percentage)).FillColumn(taxId, t.Id.ToString())).ToList();

        private static IEnumerable<TaxRate> Matching<TForm>(LookupRequest<TForm> request) where TForm : class
        {
            var q = request.Query.Trim();
            return InUse(request.Context).Where(t => q.Length == 0 || t.Name.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>What a purchase's Tax cells stand for, its own lines' taxes kept (taxIds: the rows' Tax Id cells).</summary>
        public static LineTaxes ForPurchase(IFlowContext context, IEnumerable<string?> taxIds)
        {
            var purchase = context.InstanceId;
            var kept = context.Data.Query<PurchaseLine>().Where(l => l.PurchaseId == purchase && l.TaxRateId != null).Select(l => l.TaxRateId).ToList();
            return ForLines(context, taxIds, kept);
        }

        /// <summary>What a sale's Tax cells stand for, its own lines' taxes kept (taxIds: the rows' Tax Id cells).</summary>
        public static LineTaxes ForSale(IFlowContext context, IEnumerable<string?> taxIds)
        {
            var sale = context.InstanceId;
            var kept = context.Data.Query<SaleLine>().Where(l => l.SaleId == sale && l.TaxRateId != null).Select(l => l.TaxRateId).ToList();
            return ForLines(context, taxIds, kept);
        }

        private static LineTaxes ForLines(IFlowContext context, IEnumerable<string?> taxIds, IReadOnlyCollection<Guid?> kept)
        {
            var given = taxIds.Select(LineTaxes.IdOf).ToList();
            return new LineTaxes(Of(context, given.Concat(kept)), kept.OfType<Guid>().ToHashSet());
        }

        /// <summary>
        /// Why a Tax field holding this tax cannot be saved (null: it can - empty, or a tax in use): an item's default taken out
        /// of use stays on its card until it is changed, and the card says so.
        /// </summary>
        public static string? DefaultProblem(IFlowContext context, Guid? taxRateId)
        {
            if (taxRateId is not Guid id)
                return null;
            var tax = Of(context, [id]).GetValueOrDefault(id);
            return tax is null ? "choose the tax from the list, or leave it empty."
                : tax.IsDeleted ? $"{tax.Name} is no longer in use; choose another tax from the list, or leave it empty."
                : null;
        }

        // ---- Writing (a [Command] or an action: the call's transaction) ---------------------------

        /// <summary>
        /// Saves a tax and returns the one in use afterwards. id null: a new tax. A tax no line uses is renamed or re-rated in
        /// place. A tax lines use keeps its name and rate: a different name or rate makes a new tax, the items whose default it
        /// was (removed ones too) move to the new one, and the old one is taken out of use - its lines keep it. Refused: an empty
        /// or too long name, a name another tax in use has (case does not matter), a rate outside 0-100 or with more than
        /// <see cref="RateDecimals"/> decimals, a tax that is not there or was taken out of use. The same name and rate change nothing.
        /// </summary>
        public static TaxRate Save(IFlowContext context, Guid? id, string name, decimal percentage)
        {
            var data = context.Data;
            var text = name?.Trim() ?? "";
            if (text.Length == 0)
                throw new StockException("Give the tax a name.");
            if (text.Length > NameLength)
                throw new StockException($"A tax's name is at most {NameLength} characters.");
            if (percentage < 0m || percentage > 100m)
                throw new StockException("Give the rate from 0 to 100%.");
            if (decimal.Round(percentage, RateDecimals) != percentage)
                throw new StockException($"Give the rate with at most {RateDecimals} decimals.");
            Hold(context);
            var taxes = data.Set<TaxRate>();
            TaxRate? tax = null;
            if (id is Guid known)
            {
                tax = taxes.Find(known) ?? throw new StockException("This tax is not there any more; open the list again.");
                if (tax.IsDeleted)
                    throw new StockException($"{tax.Name} was taken out of use; add it as a new tax.");
                if (tax.Name == text && tax.Percentage == percentage)
                    return tax;
            }
            if (InUse(context).FirstOrDefault(t => t.Id != tax?.Id && string.Equals(t.Name.Trim(), text, StringComparison.OrdinalIgnoreCase)) is { } same)
                throw new StockException($"There is a tax named {same.Name} already; give this one another name.");
            if (tax is null)
                return taxes.Add(new TaxRate { Name = text, Percentage = percentage });
            if (!IsUsed(context, tax.Id))
            {
                tax.Name = text;
                tax.Percentage = percentage;
                taxes.Update(tax);
                return tax;
            }
            // Used: the old one leaves use first (its name is free then: one name among the taxes in use), the new one takes
            // its place on the items.
            tax.IsDeleted = true;
            taxes.Update(tax);
            var made = taxes.Add(new TaxRate { Name = text, Percentage = percentage });
            var items = data.Set<Item>();
            var old = tax.Id;
            foreach (var item in data.Query<Item>().Where(i => i.TaxRateId == old).ToList())
            {
                item.TaxRateId = made.Id;
                items.Update(item);
            }
            return made;
        }

        /// <summary>
        /// Takes a tax out of use (soft delete; its name is free again): it leaves every list. The lines that have it keep it;
        /// the items whose default it is keep pointing to it, and their card says it is no longer in use (<see cref="DefaultProblem"/>).
        /// One already out of use stays so.
        /// </summary>
        public static void TakeOutOfUse(IFlowContext context, Guid id)
        {
            Hold(context);
            var taxes = context.Data.Set<TaxRate>();
            var tax = taxes.Find(id) ?? throw new StockException("This tax is not there any more; open the list again.");
            if (tax.IsDeleted)
                return;
            tax.IsDeleted = true;
            taxes.Update(tax);
        }

        /// <summary>
        /// The taxes' lock, until the call's transaction ends: taken by every write here and by a document's writer before it
        /// links its lines to taxes (only where data is written).
        /// </summary>
        public static void Hold(IFlowContext context) => context.Data.Lock("inventory:taxes");
    }

    /// <summary>
    /// What one document's Tax cells stand for (<see cref="Taxes.ForPurchase"/>, <see cref="Taxes.ForSale"/>). A lines table
    /// carries a row's tax by its Id in the Tax Id cell, which the page never shows, and shows the tax's name in the Tax cell;
    /// both are filled together when a tax is chosen from the list (<see cref="Taxes.LineChoices"/>) or an item's default is
    /// filled (<see cref="ItemChoices"/>). The Id is what counts, the name only says which: a row whose Tax is empty has no
    /// tax, whatever its Tax Id holds (<see cref="IdFor"/> empties it); one whose Tax is not the name of its Id's tax - typed or
    /// pasted, not chosen - is refused when it is written (<see cref="Read"/>). A tax taken out of use counts only where the
    /// document's own stored lines have it (an order under way keeps its tax); it cannot be chosen anew.
    /// </summary>
    public sealed class LineTaxes
    {
        private readonly IReadOnlyDictionary<Guid, TaxRate> known;
        private readonly IReadOnlySet<Guid> kept;

        internal LineTaxes(IReadOnlyDictionary<Guid, TaxRate> known, IReadOnlySet<Guid> kept)
        {
            this.known = known;
            this.kept = kept;
        }

        /// <summary>A Tax Id cell's tax Id (null: empty or not an Id).</summary>
        public static Guid? IdOf(string? cell) => Guid.TryParse(cell?.Trim(), out var id) ? id : null;

        /// <summary>What a row's Tax Id cell keeps: its tax's Id while Tax shows that tax's name, else nothing (Tax emptied or typed over).</summary>
        public string? IdFor(string? shown, string? taxId) => Chosen(shown, taxId)?.Id.ToString();

        /// <summary>The tax a row stands for as it is typed (null: none, or a row <see cref="Read"/> would refuse): the totals.</summary>
        public TaxRate? Find(string? shown, string? taxId) => Problem(shown, taxId, out var tax) is null ? tax : null;

        /// <summary>The tax a row is written with (null: none); a row that cannot be taken is refused with what to do, after where.</summary>
        public TaxRate? Read(string? shown, string? taxId, string where) =>
            Problem(shown, taxId, out var tax) is string problem ? throw new StockException($"{where}: {problem}") : tax;

        // The tax of the row's Id when Tax shows its name (case and spaces aside).
        private TaxRate? Chosen(string? shown, string? taxId)
        {
            var text = shown?.Trim() ?? "";
            return text.Length > 0 && IdOf(taxId) is Guid id && known.TryGetValue(id, out var tax)
                   && string.Equals(tax.Name.Trim(), text, StringComparison.OrdinalIgnoreCase)
                ? tax
                : null;
        }

        private string? Problem(string? shown, string? taxId, out TaxRate? tax)
        {
            tax = null;
            if (string.IsNullOrWhiteSpace(shown))
                return null;
            var chosen = Chosen(shown, taxId);
            if (chosen is null)
                return "choose the tax from the list, or leave Tax empty.";
            if (chosen.IsDeleted && !kept.Contains(chosen.Id))
                return $"{chosen.Name} is no longer in use; choose another tax from the list, or leave Tax empty.";
            tax = chosen;
            return null;
        }
    }
}
