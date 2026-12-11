using App.Processes.Inventory;

namespace App.Processes.ItemCard
{
    public sealed partial class ItemCardProcess
    {
        /// <summary>
        /// The item's recipes become the card's (RecipeRows: several, exactly one default; each with its loss %, time per piece
        /// and parts with per piece and scrap %), written by the module (StockBook.SetRecipes: a recipe matched by its name, one
        /// taken off the card removed from use, no loop through any recipe at any depth - the one loop rule). Here only what
        /// the card typed is read and checked against its rows: each part an item in use, a per piece and a time the columns
        /// keep.
        /// </summary>
        private static void SaveRecipes(StockBook stock, Item item, List<ItemCardFormData.RecipesRow>? rows)
        {
            var (drafts, problem) = RecipeRows.Read(rows);
            if (problem is not null)
                throw new StockException(problem);
            var recipes = new List<RecipeSpec>();
            foreach (var draft in drafts)
            {
                if (draft.MinutesPerPiece is decimal minutes && (minutes * 60m > ItemLines.MaxQuantity || !FitsDecimals(minutes * 60m, 6)))
                    throw new StockException($"Recipes, {draft.Name}: the time per piece is too large or has too many decimals.");
                var parts = new List<RecipePartSpec>();
                foreach (var part in draft.Parts)
                {
                    var where = $"Recipes, row {part.Row}";
                    var found = stock.ItemByCode(part.Code) ?? throw new StockException($"{where}: there is no item with the code \"{part.Code}\".");
                    if (part.PerPiece is not decimal per || per <= 0 || per > ItemLines.MaxQuantity || !FitsDecimals(per, 6))
                        throw new StockException($"{where}: give how many {found.Code} go into one piece (more than zero, at most 6 decimals).");
                    parts.Add(new RecipePartSpec(found.Id, per, part.ScrapPercent));
                }
                recipes.Add(new RecipeSpec(draft.Name, draft.IsDefault, draft.LossPercent,
                    draft.MinutesPerPiece is decimal time ? time * 60m : null, parts));
            }
            stock.SetRecipes(item.Id, recipes);
        }
    }
}
