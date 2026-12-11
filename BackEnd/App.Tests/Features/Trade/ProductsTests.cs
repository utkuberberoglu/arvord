using App.Processes.Inventory;
using App.Processes.ItemCard;
using App.Processes.ItemHistory;
using App.Processes.StockCount;
using App.Processes.StockReport;

namespace App.Tests.Features.Trade
{
    /// <summary>
    /// The Products pages' rules that need no database (EXPERIENCE.md "Item", "Stock report", "Item history", "Warehouses",
    /// "Count"; Decided Q1, Q8, Q9, Q12, Q18):
    /// - an item has several recipes and exactly one default (a lone recipe is it); a part is in a recipe once; scrap and loss
    ///   are a share below 100%; nothing goes inside itself, at any depth;
    /// - the card's alternates are what it shows: an item on the card may go in its place ("either way": it may also go in
    ///   theirs), one taken off may no longer, and what the other card says is kept;
    /// - a closed section reads its values back in one line, "None" when it holds nothing;
    /// - a count counts what is on the shelf: a line left empty is not counted, a line differs when what was found is not its
    ///   book, the difference is signed in the item's unit; the counter's sentence after a send back quotes the approver;
    /// - the reports' Period and Show: the days a period means, In / Out / Counts, Low or short;
    /// - a state's second line says why: the sales that need more, the level and what is on order.
    /// </summary>
    public sealed class ProductsTests
    {
        private static readonly UnitOfMeasure Pieces = new() { Code = "pcs", Decimals = 0 };
        private static readonly UnitOfMeasure Kilograms = new() { Code = "kg", Decimals = 3 };

        private static ItemCardFormData.RecipesRow Recipe(string? name, string? part = null, decimal? perPiece = null, decimal? scrap = null,
            bool isDefault = false, decimal? loss = null, decimal? minutes = null) =>
            new() { RecipeName = name, PartCode = part, PerPiece = perPiece, ScrapPercent = scrap, IsDefault = isDefault, LossPercent = loss, MinutesPerPiece = minutes };

        // ---- Recipes ------------------------------------------------------------------------------

        [Fact]
        public void The_rows_of_one_name_are_one_recipe_with_its_parts()
        {
            var (recipes, problem) = RecipeRows.Read([
                Recipe("Standard", "FR-140", 1, isDefault: true, loss: 2, minutes: 35),
                Recipe("Standard", "OIL-05", 0.150m, scrap: 5),
                Recipe("Walnut top", "FR-140", 1),
                Recipe(null)
            ]);
            Assert.Null(problem);
            Assert.Equal(["Standard", "Walnut top"], recipes.Select(r => r.Name));
            var standard = recipes[0];
            Assert.True(standard.IsDefault);
            Assert.Equal(2m, standard.LossPercent);
            Assert.Equal(35m, standard.MinutesPerPiece);
            Assert.Equal(["FR-140", "OIL-05"], standard.Parts.Select(p => p.Code));
            Assert.Equal(5m, standard.Parts[1].ScrapPercent);
            Assert.False(recipes[1].IsDefault);
        }

        [Fact]
        public void A_lone_recipe_is_the_default_and_a_recipe_may_have_no_parts_yet()
        {
            var (recipes, problem) = RecipeRows.Read([Recipe("Main")]);
            Assert.Null(problem);
            var only = Assert.Single(recipes);
            Assert.True(only.IsDefault);
            Assert.Empty(only.Parts);
        }

        [Fact]
        public void Several_recipes_need_exactly_one_default()
        {
            Assert.Equal("Recipes: choose the default recipe (Make default on one of them).",
                RecipeRows.Read([Recipe("A", "X", 1), Recipe("B", "Y", 1)]).Problem);
            Assert.Equal("Recipes: only one recipe can be the default.",
                RecipeRows.Read([Recipe("A", "X", 1, isDefault: true), Recipe("B", "Y", 1, isDefault: true)]).Problem);
        }

        [Fact]
        public void A_recipe_needs_a_name_a_part_once_and_a_share_below_100()
        {
            Assert.Equal("Recipes, row 1: give the recipe a name.", RecipeRows.Read([Recipe(null, "X", 1)]).Problem);
            Assert.Contains("is already in A on row 1", RecipeRows.Read([Recipe("A", "X", 1), Recipe("A", "x", 2)]).Problem);
            Assert.Equal("Recipes, row 1: the scrap is 0% or more and below 100%.", RecipeRows.Read([Recipe("A", "X", 1, scrap: 100)]).Problem);
            Assert.Equal("Recipes, A: the loss is 0% or more and below 100%.", RecipeRows.Read([Recipe("A", "X", 1, loss: -1)]).Problem);
            Assert.Equal("Recipes, row 1: choose the part.", RecipeRows.Read([Recipe("A", null, 1)]).Problem);
        }

        [Fact]
        public void Nothing_goes_inside_itself_at_any_depth()
        {
            Guid a = Guid.NewGuid(), b = Guid.NewGuid(), c = Guid.NewGuid();
            var parts = new[] { (a, b), (b, c) }.ToLookup(x => x.Item1, x => x.Item2); // A is made of B, B of C
            Assert.True(StockBook.IsInside(c, a, parts));  // C is inside A: A cannot be a part of C
            Assert.False(StockBook.IsInside(a, c, parts)); // A is not inside C: C may be a part of A
        }

        // ---- Alternates ---------------------------------------------------------------------------

        private static readonly Guid A = Guid.NewGuid();
        private static readonly Guid B = Guid.NewGuid();

        [Fact]
        public void An_alternate_on_the_card_is_one_row_either_way_or_one_way()
        {
            var both = AlternateRows.Plan(A, [], new Dictionary<Guid, bool> { [B] = true });
            Assert.Equal([(A, B, true)], both.Add);
            var oneWay = AlternateRows.Plan(A, [], new Dictionary<Guid, bool> { [B] = false });
            Assert.Equal([(A, B, false)], oneWay.Add);
        }

        [Fact]
        public void An_alternate_taken_off_keeps_what_the_other_card_says()
        {
            var row = new AlternateRow(Guid.NewGuid(), A, B, IsTwoWay: true); // each may go in place of the other
            var plan = AlternateRows.Plan(A, [row], new Dictionary<Guid, bool>());
            Assert.Equal([row.Id], plan.Remove);
            Assert.Equal([(B, A, false)], plan.Add); // A may still go in place of B (B's card says so)
        }

        [Fact]
        public void Either_way_on_an_existing_pair_changes_its_row_and_an_unchanged_card_changes_nothing()
        {
            var reverse = new AlternateRow(Guid.NewGuid(), B, A, IsTwoWay: false); // only A in place of B
            var plan = AlternateRows.Plan(A, [reverse], new Dictionary<Guid, bool> { [B] = true });
            Assert.Empty(plan.Remove);
            Assert.Equal([(reverse.Id, true)], plan.Update);

            var same = new AlternateRow(Guid.NewGuid(), A, B, IsTwoWay: false);
            var nothing = AlternateRows.Plan(A, [same], new Dictionary<Guid, bool> { [B] = false });
            Assert.Empty(nothing.Remove);
            Assert.Empty(nothing.Update);
            Assert.Empty(nothing.Add);
        }

        // ---- The card's closed sections -----------------------------------------------------------

        [Fact]
        public void A_closed_section_reads_its_values_back()
        {
            Assert.Equal("No lot or serial · reorder at 20, order 10 in Finished goods · 1 barcode",
                ItemCardSummary.Stock(ItemTracking.None, null, null, [ItemCardSummary.Reorder("Finished goods", 20, 10)], 1, []));
            Assert.Equal("Serial numbers from DK- · 30 days shelf life · 1 box = 4 pcs",
                ItemCardSummary.Stock(ItemTracking.Serial, "DK-", 30, [], 0, [ItemCardSummary.OtherUnit("box", 4, "pcs")]));
            Assert.Equal("KDV %20 · Standard USD 655.00 · 38 kg · 1400 × 700 × 750 mm",
                ItemCardSummary.PriceTaxSize("KDV %20", ["Standard USD 655.00"], 38, 1400, 700, 750));
            Assert.Equal("Fernside · model DK-140 · 2 files", ItemCardSummary.BrandModelFiles("Fernside", "DK-140", 2));
            Assert.Equal("FR-141 either way · FR-142 only in place of this one", ItemCardSummary.Alternates([("FR-141", true), ("FR-142", false)]));
        }

        [Fact]
        public void An_empty_section_says_none_and_an_item_made_here_says_so()
        {
            Assert.Equal(ItemCardSummary.Nothing, ItemCardSummary.Alternates([]));
            Assert.Equal(ItemCardSummary.Nothing, ItemCardSummary.Recipes([]));
            Assert.Equal("None — made here", ItemCardSummary.Suppliers([], madeHere: true));
            Assert.Equal("Larkspur Wood Supplies 14 days · Bramble Adhesives",
                ItemCardSummary.Suppliers([("Larkspur Wood Supplies", 14), ("Bramble Adhesives", null)], madeHere: false));
            var (recipes, _) = RecipeRows.Read([Recipe("Standard", "A", 1, isDefault: true), Recipe("Standard", "B", 1), Recipe("Walnut top")]);
            Assert.Equal("2 recipes · Standard is the default · 2 parts", ItemCardSummary.Recipes(recipes));
        }

        // ---- Counts -------------------------------------------------------------------------------

        private static SheetLine Line(string name, UnitOfMeasure unit, decimal? book, decimal? counted, int index) =>
            new(name, name, unit, book, counted, index);

        [Fact]
        public void A_difference_is_signed_in_the_item_s_unit_and_a_line_left_empty_is_not_counted()
        {
            Assert.Equal("-2", CountRules.DifferenceText(412, 410, Pieces));
            Assert.Equal("+1", CountRules.DifferenceText(18, 19, Pieces));
            Assert.Equal("0", CountRules.DifferenceText(5200, 5200, Pieces));
            Assert.Equal("-0.350", CountRules.DifferenceText(31.25m, 30.9m, Kilograms));
            Assert.Equal(CountRules.NotCounted, CountRules.DifferenceText(47, null, Pieces));
        }

        [Fact]
        public void The_sheet_says_its_lines_what_was_counted_and_what_changes_the_stock()
        {
            List<SheetLine> lines =
            [
                Line("Steel leg 72 cm", Pieces, 412, 410, 0),
                Line("M8 bolt", Pieces, 5200, 5200, 1),
                Line("Wood glue", Kilograms, 31.25m, 30.9m, 2),
                Line("Oak top 140 × 70", Pieces, 18, 19, 3),
                Line("Cable tray", Pieces, 47, null, 4)
            ];
            Assert.Equal((5, 4, 3), CountRules.Totals(lines));
            Assert.Equal("-2 pcs Steel leg 72 cm · -0.350 kg Wood glue · +1 pcs Oak top 140 × 70", CountRules.Change(lines));
            Assert.Equal([0, 2, 3], lines.Where(l => l.Differs).Select(l => l.Index));
            Assert.False(lines[4].IsCounted);
            Assert.Null(lines[4].Difference);
        }

        [Fact]
        public void After_a_send_back_the_counter_s_sentence_quotes_the_approver()
        {
            Assert.StartsWith("Your step: write what you find on the shelves.", CountRules.CountSentence(null, null, null));
            Assert.Equal("Your step: count again. Priya Nair sent it back on 23 Nov 2026: “Count the steel legs again.”",
                CountRules.CountSentence("Priya Nair", new DateTime(2026, 11, 23, 16, 5, 0), "  Count the steel legs again. "));
        }

        [Fact]
        public void A_count_s_lines_say_how_many_differ_and_apply_counted_less_the_book()
        {
            var sheet = new CountSheet(Guid.NewGuid(), 1058, ProcessStatus.Running, new DateTime(2026, 11, 23), Guid.NewGuid(), null, null,
            [
                new CountSheetLine("LG-72", 412, 410),
                new CountSheetLine("BR-08", 5200, 5200),
                new CountSheetLine("TP-140", 18, 19),
                new CountSheetLine("CB-02", 47, null),
                new CountSheetLine("OLD-1", null, 34) // a count before 2026-11-25: no book, no known change
            ]);
            Assert.Equal(4, sheet.Counted);
            Assert.Equal(2, sheet.Differ);
            Assert.Equal("5 lines, 2 differ", sheet.LinesText(approved: false));
            Assert.Equal("5 lines, 2 differed", sheet.LinesText(approved: true));
            Assert.Equal(-2m, sheet.Lines[0].Difference);
            Assert.Null(sheet.Lines[3].Difference);
            Assert.Null(sheet.Lines[4].Difference);
        }

        [Fact]
        public void Only_a_plain_code_narrows_the_read_of_the_count_forms()
        {
            Assert.True(CountSheets.StoredAsIs("DK-140"));
            Assert.True(CountSheets.StoredAsIs("GL.01/B"));
            Assert.False(CountSheets.StoredAsIs("ŞT-1")); // stored escaped in the form
            Assert.False(CountSheets.StoredAsIs("A&B"));
            Assert.False(CountSheets.StoredAsIs(""));
        }

        // ---- Item history -------------------------------------------------------------------------

        private static readonly DateTime Today = new(2026, 11, 25, 9, 30, 0);

        [Fact]
        public void A_period_is_its_days()
        {
            static void Is(DateTime? from, DateTime? before, (DateTime? From, DateTime? Before) days)
            {
                Assert.Equal(from, days.From);
                Assert.Equal(before, days.Before);
            }
            Is(new DateTime(2026, 10, 26), null, ReportPeriod.Days(ReportPeriod.Last30Days, Today, null, null));
            Is(new DateTime(2026, 8, 25), null, ReportPeriod.Days(ReportPeriod.Last3Months, Today, null, null));
            Is(new DateTime(2026, 1, 1), null, ReportPeriod.Days(ReportPeriod.ThisYear, Today, null, null));
            Is(new DateTime(2026, 11, 1), new DateTime(2026, 11, 11),
                ReportPeriod.Days(ReportPeriod.Custom, Today, new DateTime(2026, 11, 1), new DateTime(2026, 11, 10)));
            Is(null, null, ReportPeriod.Days(ReportPeriod.AllTime, Today, new DateTime(2026, 11, 1), null));
            Assert.True(ReportPeriod.IsCustom("custom"));
            Assert.False(ReportPeriod.IsCustom(ReportPeriod.Last30Days));
        }

        [Fact]
        public void Show_lets_in_out_or_counts_through_and_a_move_between_warehouses_is_neither()
        {
            var received = new ItemMove(Today, "Received", 10, 10);
            var delivered = new ItemMove(Today, "Delivered", -3, -3);
            var moved = new ItemMove(Today, "Moved", 4, 0);
            var counted = new ItemMove(Today, "Counted: book 35, found 34", -1, -1);
            Assert.True(HistoryRules.Shows(HistoryRules.In, received, isCount: false));
            Assert.False(HistoryRules.Shows(HistoryRules.In, moved, isCount: false));
            Assert.True(HistoryRules.Shows(HistoryRules.Out, delivered, isCount: false));
            Assert.False(HistoryRules.Shows(HistoryRules.Out, moved, isCount: false));
            Assert.True(HistoryRules.Shows(HistoryRules.Counts, counted, isCount: true));
            Assert.False(HistoryRules.Shows(HistoryRules.Counts, delivered, isCount: false));
            Assert.True(HistoryRules.Shows(HistoryRules.Every, moved, isCount: false));
        }

        [Fact]
        public void A_movement_s_quantity_is_signed_in_the_item_s_unit()
        {
            Assert.Equal("+20", HistoryRules.Quantity(new ItemMove(Today, "Made", 20, 20), Pieces));
            Assert.Equal("-0.350", HistoryRules.Quantity(new ItemMove(Today, "Counted", -0.35m, -0.35m), Kilograms));
            Assert.Equal("4", HistoryRules.Quantity(new ItemMove(Today, "Moved", 4, 0), Pieces));
            Assert.Equal("—", HistoryRules.Quantity(new ItemMove(Today, "Counted: found 34", null, null), Pieces));
        }

        // ---- Stock report -------------------------------------------------------------------------

        [Fact]
        public void Show_lists_for_sale_not_for_sale_or_only_low_and_short_items()
        {
            Assert.True(StockRules.Shows(StockRules.ForSale, isForSale: true, hasState: false));
            Assert.False(StockRules.Shows(StockRules.NotForSale, isForSale: true, hasState: false));
            Assert.True(StockRules.Shows(StockRules.LowOrShort, isForSale: false, hasState: true));
            Assert.False(StockRules.Shows(StockRules.LowOrShort, isForSale: true, hasState: false));
            Assert.True(StockRules.Shows("All", isForSale: false, hasState: false)); // the report's word before 2026-11-25
            Assert.True(StockRules.IsAll(null));
            Assert.True(StockRules.IsAll(StockRules.AllWarehouses));
            Assert.False(StockRules.IsAll("Main"));
        }

        [Fact]
        public void A_state_s_second_line_says_why()
        {
            Assert.Equal("sale 1048 needs 6", StockRules.SalesNeed([1048], 6, Pieces));
            Assert.Equal("sales 1048, 1050 and 1052 need 9", StockRules.SalesNeed([1048, 1050, 1052], 9, Pieces));
            Assert.Equal("level 20 · 16 on order", StockRules.LowDetail([("Main", 20m)], named: false, 16, Pieces));
            Assert.Equal("level 40.000", StockRules.LowDetail([("Main", 40m)], named: false, 0, Kilograms));
            Assert.Equal("level 5 in East depot; level 20 in Main", StockRules.LowDetail([("East depot", 5m), ("Main", 20m)], named: true, 0, Pieces));
        }

        // ---- Warehouses ---------------------------------------------------------------------------

        [Fact]
        public void A_warehouse_s_address_reads_in_one_line()
        {
            Assert.Equal("Unit 4, Brookside Park, Leeds LS9 0PQ",
                CompanyRecords.AddressText(new Address { AddressLine = "Unit 4, Brookside Park", City = "Leeds", PostalCode = "LS9 0PQ" }, null));
            Assert.Equal("Hull", CompanyRecords.AddressText(new Address { City = "Hull" }, null));
        }
    }
}
