using App.Processes.Inventory;

namespace App.Processes.ItemCard
{
    /// <summary>A recipe as the card's Recipes table holds it: its rows grouped by the recipe's name, in the table's order.</summary>
    public sealed record RecipeDraft(string Name, bool IsDefault, decimal? LossPercent, decimal? MinutesPerPiece, IReadOnlyList<RecipePartDraft> Parts);

    /// <summary>A part of a recipe as typed: its code, how many go into one piece, its scrap % and its row in the table (from 1).</summary>
    public sealed record RecipePartDraft(string Code, decimal? PerPiece, decimal? ScrapPercent, int Row);

    /// <summary>
    /// The card's Recipes table read as recipes (EXPERIENCE.md "Item": several recipes, one default; each with its loss % and
    /// time per piece, its parts with per piece and scrap %). The table is one level (the package's trade-recipes component
    /// draws it as recipes and parts): each row is one part of one recipe and carries its recipe's name, default, loss % and
    /// minutes; a recipe without parts is a row without a part. The rows of one name are one recipe (names compare without
    /// regard to case, as the database's unique name does). Pure: what needs the items (their units) is Save's.
    /// </summary>
    public static class RecipeRows
    {
        /// <summary>A recipe's name holds at most this many characters (ItemRecipe.Name).</summary>
        public const int NameLength = 100;

        /// <summary>The recipes, or the first problem as a sentence for the person (then no recipe).</summary>
        public static (List<RecipeDraft> Recipes, string? Problem) Read(IEnumerable<ItemCardFormData.RecipesRow>? rows)
        {
            var names = new List<string>();
            var groups = new List<List<(ItemCardFormData.RecipesRow Row, int Number)>>();
            var number = 0;
            foreach (var row in rows ?? [])
            {
                number++;
                var name = row.RecipeName?.Trim() ?? "";
                var part = row.PartCode?.Trim() ?? "";
                if (name.Length == 0 && part.Length == 0 && row.PerPiece is null && row.ScrapPercent is null
                    && row.LossPercent is null && row.MinutesPerPiece is null)
                    continue; // an empty row
                if (name.Length == 0)
                    return Fail($"Recipes, row {number}: give the recipe a name.");
                if (name.Length > NameLength)
                    return Fail($"Recipes, row {number}: a recipe's name is at most {NameLength} characters.");
                var index = names.FindIndex(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
                if (index < 0)
                {
                    names.Add(name);
                    groups.Add(new List<(ItemCardFormData.RecipesRow Row, int Number)>());
                    index = names.Count - 1;
                }
                groups[index].Add((row, number));
            }

            var recipes = new List<RecipeDraft>();
            for (var g = 0; g < groups.Count; g++)
            {
                var name = names[g];
                var lines = groups[g];
                // The recipe's own values are on every row of it; the first given counts.
                var loss = lines.Select(l => l.Row.LossPercent).FirstOrDefault(v => v is not null);
                var minutes = lines.Select(l => l.Row.MinutesPerPiece).FirstOrDefault(v => v is not null);
                if (loss is decimal lost && !IsShare(lost))
                    return Fail($"Recipes, {name}: the loss is 0% or more and below 100%.");
                if (minutes is decimal time && time < 0m)
                    return Fail($"Recipes, {name}: the time per piece cannot be negative.");
                var parts = new List<RecipePartDraft>();
                foreach (var (row, at) in lines)
                {
                    var code = row.PartCode?.Trim() ?? "";
                    if (code.Length == 0)
                    {
                        if (row.PerPiece is not null || row.ScrapPercent is not null)
                            return Fail($"Recipes, row {at}: choose the part.");
                        continue; // the recipe's own row, without a part
                    }
                    if (parts.FirstOrDefault(p => string.Equals(p.Code, code, StringComparison.OrdinalIgnoreCase)) is { } same)
                        return Fail($"Recipes, row {at}: {same.Code} is already in {name} on row {same.Row}; put it on one row.");
                    if (row.ScrapPercent is decimal scrap && !IsShare(scrap))
                        return Fail($"Recipes, row {at}: the scrap is 0% or more and below 100%.");
                    parts.Add(new RecipePartDraft(code, row.PerPiece, row.ScrapPercent, at));
                }
                recipes.Add(new RecipeDraft(name, lines.Any(l => l.Row.IsDefault == true), loss, minutes, parts));
            }

            // Exactly one default: a lone recipe is it; among several, the one marked.
            var defaults = recipes.Count(r => r.IsDefault);
            if (recipes.Count == 1 && defaults == 0)
                recipes[0] = recipes[0] with { IsDefault = true };
            else if (recipes.Count > 1 && defaults == 0)
                return Fail("Recipes: choose the default recipe (Make default on one of them).");
            else if (defaults > 1)
                return Fail("Recipes: only one recipe can be the default.");
            return (recipes, null);
        }

        private static (List<RecipeDraft> Recipes, string? Problem) Fail(string problem) => (new List<RecipeDraft>(), problem);

        // A share of what goes in that is lost (StockBook.PartQuantity): 0 or more and below 100.
        private static bool IsShare(decimal percent) => percent >= 0m && percent < 100m;
    }

    /// <summary>A saved alternate row (ItemAlternate): AlternateItemId may go in place of ItemId; IsTwoWay, each in place of the other.</summary>
    public sealed record AlternateRow(Guid Id, Guid ItemId, Guid AlternateItemId, bool IsTwoWay);

    /// <summary>What saving one card's alternates does to the rows: remove these, change these rows' IsTwoWay, add these.</summary>
    public sealed record AlternatePlan(List<Guid> Remove, List<(Guid Id, bool IsTwoWay)> Update, List<(Guid ItemId, Guid AlternateItemId, bool IsTwoWay)> Add);

    /// <summary>
    /// An item card's Alternates as rows of ItemAlternate (user decision 2026-10-16: one row per pair - (B, A) is never added
    /// next to (A, B) -, IsTwoWay by default, not passed on). The card of A lists every X that may go in place of A: "either
    /// way" when A may also go in place of X, "only in place of this one" when not. What is shown is what is saved: X on the
    /// card makes "X in place of A" true and "A in place of X" what the box says; X taken off the card makes "X in place of A"
    /// false and leaves "A in place of X" as it was (that is X's card's). A pair that is left with neither has no row.
    /// </summary>
    public static class AlternateRows
    {
        /// <summary>shown: each alternate on the card (its item) and whether it goes either way.</summary>
        public static AlternatePlan Plan(Guid itemId, IReadOnlyList<AlternateRow> current, IReadOnlyDictionary<Guid, bool> shown)
        {
            var plan = new AlternatePlan([], [], []);
            var others = current.Where(r => r.ItemId == itemId || r.AlternateItemId == itemId)
                .Select(r => r.ItemId == itemId ? r.AlternateItemId : r.ItemId)
                .Concat(shown.Keys)
                .Where(o => o != itemId)
                .Distinct()
                .ToList();
            foreach (var other in others)
            {
                var rows = current.Where(r => (r.ItemId == itemId && r.AlternateItemId == other) || (r.ItemId == other && r.AlternateItemId == itemId)).ToList();
                // Now: the other may go in place of this one (in), this one in place of the other (out).
                var outNow = rows.Any(r => r.ItemId == other || (r.ItemId == itemId && r.IsTwoWay));
                var wantIn = shown.ContainsKey(other);
                var wantOut = shown.TryGetValue(other, out var eitherWay) ? eitherWay : outNow;

                // The one row the pair needs: (this, other) says "other in place of this", (other, this) the opposite.
                (Guid ItemId, Guid AlternateItemId, bool IsTwoWay)? wanted = (wantIn, wantOut) switch
                {
                    (true, true) => (rows.FirstOrDefault()?.ItemId ?? itemId, rows.FirstOrDefault()?.AlternateItemId ?? other, true),
                    (true, false) => (itemId, other, false),
                    (false, true) => (other, itemId, false),
                    _ => null
                };
                var keep = wanted is { } w ? rows.FirstOrDefault(r => r.ItemId == w.ItemId && r.AlternateItemId == w.AlternateItemId) : null;
                foreach (var row in rows.Where(r => r != keep))
                    plan.Remove.Add(row.Id);
                if (wanted is not { } want)
                    continue;
                if (keep is null)
                    plan.Add.Add(want);
                else if (keep.IsTwoWay != want.IsTwoWay)
                    plan.Update.Add((keep.Id, want.IsTwoWay));
            }
            return plan;
        }
    }

    /// <summary>
    /// The one-line summaries a closed section of the Item page shows after its title (EXPERIENCE.md "Closed sections": the
    /// section's own values read back, so a closed section still shows its state; "None" when it holds nothing). Pure: the
    /// card command reads the values typed on the page and gives them here.
    /// </summary>
    public static class ItemCardSummary
    {
        public const string Nothing = "None";

        /// <summary>The pieces that are given, joined with " · "; "None" when none is.</summary>
        public static string Join(IEnumerable<string?> parts)
        {
            var given = parts.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
            return given.Count == 0 ? Nothing : string.Join(" · ", given);
        }

        /// <summary>"1 barcode", "3 barcodes".</summary>
        public static string Count(int count, string one, string many) => count == 1 ? $"1 {one}" : $"{count} {many}";

        /// <summary>How the pieces are followed: "No lot or serial", "Lot numbers from DK-", "Serial numbers".</summary>
        public static string Tracking(ItemTracking tracking, string? lotPrefix) => tracking switch
        {
            ItemTracking.Lot => string.IsNullOrWhiteSpace(lotPrefix) ? "Lot numbers" : $"Lot numbers from {lotPrefix.Trim()}",
            ItemTracking.Serial => string.IsNullOrWhiteSpace(lotPrefix) ? "Serial numbers" : $"Serial numbers from {lotPrefix.Trim()}",
            _ => "No lot or serial"
        };

        /// <summary>One reorder level: "reorder at 20, order 10 in Finished goods" (no quantity: "reorder at 20 in Main").</summary>
        public static string Reorder(string warehouse, decimal level, decimal? quantity) =>
            quantity is decimal order
                ? $"reorder at {ItemLines.Number(level)}, order {ItemLines.Number(order)} in {warehouse}"
                : $"reorder at {ItemLines.Number(level)} in {warehouse}";

        /// <summary>Another unit: "1 box = 4 pcs".</summary>
        public static string OtherUnit(string unit, decimal factor, string itemUnit) => $"1 {unit} = {ItemLines.Number(factor)} {itemUnit}";

        /// <summary>"Stock and tracking": how it is followed, its shelf life, its reorder levels, its barcodes and other units.</summary>
        public static string Stock(ItemTracking tracking, string? lotPrefix, long? shelfLifeDays, IEnumerable<string> reorder, int barcodes,
            IEnumerable<string> otherUnits) =>
            Join([
                Tracking(tracking, lotPrefix),
                shelfLifeDays is long days ? $"{Count((int)Math.Min(days, int.MaxValue), "day", "days")} shelf life" : null,
                .. reorder,
                barcodes > 0 ? Count(barcodes, "barcode", "barcodes") : null,
                .. otherUnits
            ]);

        /// <summary>"Price, tax and size": "KDV %20 · Standard USD 655.00 · 38 kg · 1400 × 700 × 750 mm" (the default tax by its own name).</summary>
        public static string PriceTaxSize(string? taxRate, IEnumerable<string> prices, decimal? weightKg, decimal? lengthMm,
            decimal? widthMm, decimal? heightMm) =>
            Join([
                taxRate,
                .. prices,
                weightKg is decimal kg ? $"{ItemLines.Number(kg)} kg" : null,
                Size(lengthMm, widthMm, heightMm)
            ]);

        /// <summary>The size in millimetres: "1400 × 700 × 750 mm" when all three are given, else the ones that are.</summary>
        public static string? Size(decimal? lengthMm, decimal? widthMm, decimal? heightMm)
        {
            if (lengthMm is decimal l && widthMm is decimal w && heightMm is decimal h)
                return $"{ItemLines.Number(l)} × {ItemLines.Number(w)} × {ItemLines.Number(h)} mm";
            var given = new[] { ("length", lengthMm), ("width", widthMm), ("height", heightMm) }
                .Where(d => d.Item2 is not null)
                .Select(d => $"{d.Item1} {ItemLines.Number(d.Item2!.Value)} mm")
                .ToList();
            return given.Count == 0 ? null : string.Join(", ", given);
        }

        /// <summary>"Recipes": "2 recipes · Standard is the default · 6 parts" (the default's parts); "None" without one.</summary>
        public static string Recipes(IReadOnlyList<RecipeDraft> recipes)
        {
            if (recipes.Count == 0)
                return Nothing;
            var main = recipes.FirstOrDefault(r => r.IsDefault);
            return Join([
                Count(recipes.Count, "recipe", "recipes"),
                main is null ? null : $"{main.Name} is the default",
                main is null ? null : Count(main.Parts.Count, "part", "parts")
            ]);
        }

        /// <summary>"Alternates": "FR-141 either way · FR-142 only in place of this one"; "None".</summary>
        public static string Alternates(IEnumerable<(string Code, bool EitherWay)> alternates) =>
            Join(alternates.Select(a => a.EitherWay ? $"{a.Code} either way" : $"{a.Code} only in place of this one"));

        /// <summary>"Suppliers": "Larkspur Wood Supplies 14 days · Bramble Adhesives"; none: "None", or "None — made here" when it has a recipe.</summary>
        public static string Suppliers(IEnumerable<(string Name, long? LeadTimeDays)> suppliers, bool madeHere)
        {
            var text = Join(suppliers.Select(s => s.LeadTimeDays is long days ? $"{s.Name} {Count((int)Math.Min(days, int.MaxValue), "day", "days")}" : s.Name));
            return text == Nothing && madeHere ? "None — made here" : text;
        }

        /// <summary>"Brand, model and files": "Fernside · model DK-140 · 2 files"; "None".</summary>
        public static string BrandModelFiles(string? brand, string? model, int documents) =>
            Join([brand?.Trim(), string.IsNullOrWhiteSpace(model) ? null : $"model {model.Trim()}", documents > 0 ? Count(documents, "file", "files") : null]);
    }
}
