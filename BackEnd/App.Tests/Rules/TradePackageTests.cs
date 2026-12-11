using App.Processes.Inventory;
using App.Processes.Purchase;
using App.Processes.Sale;
using App.Sdk;

namespace App.Tests.Rules
{
    /// <summary>
    /// The inventory and trade package's rules that need no database (BackEnd/CLAUDE.md "Inventory and trade package";
    /// EXPERIENCE.md "Decided"):
    /// - a supplier's price holds for an order of at least its "for quantity" (empty: any); an order gets the lowest valid
    ///   price that holds for it - a bulk price never reaches a small order, an expired or removed price never counts; a
    ///   purchase line points to the price at its own unit price, else to the best one it was bargained from; an order below
    ///   the supplier's least order is too small;
    /// - an order line's progress is derived: remaining = ordered - done, never below zero; an order is complete when it has
    ///   lines and every one is finished;
    /// - a count applies counted - the book of its sheet, so what moved in between stays counted once;
    /// - a production takes each part's quantity with its line's scrap and its recipe's loss (the share lost of what goes in),
    ///   rounded UP to the part's unit once for the whole order;
    /// - Done puts the logged good pieces on the shelf when the runs counted anything, else the whole quantity ordered
    ///   (question 10, the lead's working answer);
    /// - a reorder suggests the reorder quantity raised to the supplier's least order, nothing when what is on order covers
    ///   the level; open sales only make it Short;
    /// - money has its currency's decimals; the totals are the rounded lines added up, Total = Net + Tax; a line's tax is its
    ///   net x its tax's rate (up to four decimals), rounded per line; the totals have a Tax row only where a tax is in use or a
    ///   line has one;
    /// - taxes are the company's own (Inventory.Taxes): a tax no line uses changes in place; a tax a line uses never changes - a
    ///   different name or rate is a new tax, the items whose default it was move to it, the old one leaves use and its lines
    ///   keep it; a name is unique among the taxes in use, a rate 0-100 with at most four decimals; a line carries its tax by
    ///   Id, its name only shows which - an emptied Tax is no tax, a name typed over the chosen one is refused, a tax taken out
    ///   of use is kept by the document that has it and cannot be chosen anew; working the lines out never fills a tax;
    /// - receiving and delivering start with what remains of each line (a delivery never with more than is ready);
    /// - Receive part and Deliver part lead back to their own step while something is still to come or to go (Received in
    ///   part, Delivered in part); after the last one no path holds, so the order ends - Closed (2026-12-01: Buy and Sale have
    ///   no Condition steps; an action whose paths all fail ends its branch);
    /// - an item's history works "Ready after" back from what is Ready now; an unknown change makes every older one unknown;
    /// - the state words and their tones are one set; a running process's second line names its step and the people.
    /// </summary>
    public sealed class TradePackageTests
    {
        private static readonly DateTime Today = new(2026, 11, 24);
        private static readonly UnitOfMeasure Pieces = new() { Code = "pcs", Decimals = 0 };
        private static readonly UnitOfMeasure Kilograms = new() { Code = "kg", Decimals = 3 };
        private static readonly Currency Dollars = new() { Code = "USD", Decimals = 2 };
        private static readonly Currency Yen = new() { Code = "JPY", Decimals = 0 };

        private static SupplierPrice Price(decimal unitPrice, decimal? forQuantity = null, DateTime? validUntil = null, bool removed = false) =>
            new() { Id = Guid.NewGuid(), UnitPrice = unitPrice, Quantity = forQuantity, ValidUntil = validUntil, IsDeleted = removed };

        // ---- Supplier prices ----------------------------------------------------------------------

        [Fact]
        public void A_bulk_price_does_not_reach_a_small_order()
        {
            var any = Price(10m);
            var bulk = Price(8m, forQuantity: 100);
            Assert.Same(any, SupplierPrices.Best([any, bulk], 40, Today));
            Assert.Same(bulk, SupplierPrices.Best([any, bulk], 100, Today));
            Assert.Same(bulk, SupplierPrices.Best([any, bulk], 250, Today));
        }

        [Fact]
        public void An_expired_or_removed_price_never_counts()
        {
            var expired = Price(5m, validUntil: Today.AddDays(-1));
            var removed = Price(6m, removed: true);
            var lastDay = Price(9m, validUntil: Today);
            Assert.Same(lastDay, SupplierPrices.Best([expired, removed, lastDay], 1, Today));
            Assert.Null(SupplierPrices.Best([expired, removed], 1, Today));
        }

        [Fact]
        public void Equal_prices_go_to_the_largest_quantity_then_the_longest_valid()
        {
            var small = Price(7m, forQuantity: 10, validUntil: Today.AddDays(30));
            var large = Price(7m, forQuantity: 50, validUntil: Today.AddDays(5));
            var open = Price(7m, forQuantity: 50);
            Assert.Same(open, SupplierPrices.Best([small, large, open], 60, Today));
            Assert.Same(large, SupplierPrices.Best([small, large], 60, Today));
        }

        [Fact]
        public void A_line_points_to_the_price_at_its_own_unit_price_else_to_the_best_one()
        {
            var list = Price(10m);
            var deal = Price(9m, forQuantity: 20);
            Assert.Same(list, SupplierPrices.ChosenFrom([list, deal], 30, 10m, Today));
            Assert.Same(deal, SupplierPrices.ChosenFrom([list, deal], 30, 8.5m, Today)); // bargained down from the best
            Assert.Same(list, SupplierPrices.ChosenFrom([list, deal], 5, 9m, Today));    // the bulk price does not hold for 5
            Assert.Null(SupplierPrices.ChosenFrom([], 5, 9m, Today));
        }

        [Fact]
        public void An_order_below_the_least_order_is_too_small()
        {
            Assert.True(SupplierPrices.IsBelowMinimum(12, 10));
            Assert.False(SupplierPrices.IsBelowMinimum(12, 12));
            Assert.False(SupplierPrices.IsBelowMinimum(null, 1));
        }

        // ---- Order progress -----------------------------------------------------------------------

        private static LineProgress Line(decimal ordered, decimal done) => new(Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), ordered, done);

        [Fact]
        public void A_line_s_remaining_is_what_is_still_to_come_never_below_zero()
        {
            Assert.Equal(6m, Line(10, 4).Remaining);
            Assert.False(Line(10, 4).IsFinished);
            Assert.Equal(0m, Line(10, 12).Remaining);
            Assert.True(Line(10, 10).IsFinished);
        }

        [Fact]
        public void An_order_is_complete_when_every_line_came()
        {
            Assert.Equal(OrderFill.Nothing, OrderProgress.Fill([]));
            Assert.Equal(OrderFill.Nothing, OrderProgress.Fill([Line(10, 0), Line(3, 0)]));
            Assert.Equal(OrderFill.Part, OrderProgress.Fill([Line(10, 10), Line(3, 0)]));
            Assert.Equal(OrderFill.Part, OrderProgress.Fill([Line(10, 2)]));
            Assert.Equal(OrderFill.All, OrderProgress.Fill([Line(10, 10), Line(3, 4)]));
            Assert.False(OrderProgress.IsComplete([]));
            Assert.True(OrderProgress.IsComplete([Line(2.5m, 2.5m)]));
        }

        // ---- Counts -------------------------------------------------------------------------------

        [Fact]
        public void A_count_applies_its_difference_from_the_sheet_s_book()
        {
            // The sheet said 10, 8 were found; 5 came in before the count was approved: the shelf goes 15 -> 13, not 8.
            var difference = StockBook.CountDifference(book: 10, counted: 8);
            Assert.Equal(-2m, difference);
            Assert.Equal(13m, 15m + difference);
            Assert.Equal(1.5m, StockBook.CountDifference(book: 30.25m, counted: 31.75m));
            Assert.Equal(0m, StockBook.CountDifference(book: 7, counted: 7));
        }

        // ---- Production ---------------------------------------------------------------------------

        [Fact]
        public void Scrap_and_loss_gross_up_a_part_and_round_it_up_once_for_the_order()
        {
            // 6 desks x 16 bolts with 2% scrap: 96 / 0.98 = 97.96 -> 98 (not 6 x 17).
            Assert.Equal(98m, StockBook.PartQuantity(6, 16, scrapPercent: 2, lossPercent: null, decimals: 0));
            // 0.150 l of oil with 5% scrap: 0.1579 -> 0.158.
            Assert.Equal(0.158m, StockBook.PartQuantity(1, 0.150m, scrapPercent: 5, lossPercent: null, decimals: 3));
            // A 3% loss of what is started: 97 good need 100 started.
            Assert.Equal(100m, StockBook.PartQuantity(97, 1, scrapPercent: null, lossPercent: 3, decimals: 0));
            // Nothing given: the recipe as written.
            Assert.Equal(96m, StockBook.PartQuantity(6, 16, null, null, 0));
        }

        [Fact]
        public void A_part_is_rounded_up_never_down()
        {
            Assert.Equal(0.002m, StockBook.RoundUp(0.0015m, 3));
            Assert.Equal(1m, StockBook.RoundUp(0.000001m, 0));
            Assert.Equal(12m, StockBook.RoundUp(12m, 0));
            Assert.Equal(2.5m, StockBook.RoundUp(2.5m, 3));
        }

        [Fact]
        public void A_part_and_its_alternate_say_what_is_short()
        {
            var part = Guid.NewGuid();
            var alternate = Guid.NewGuid();
            var own = new ProductionPart(part, part, 6, 3);
            Assert.Null(own.ReplacesItemId);
            Assert.Equal(3m, own.Short);
            var instead = new ProductionPart(part, alternate, 6, 8);
            Assert.Equal(part, instead.ReplacesItemId);
            Assert.Equal(0m, instead.Short);
        }

        [Fact]
        public void Done_puts_the_logged_good_pieces_on_the_shelf_when_runs_counted_any()
        {
            Assert.Equal(10m, ProductionLogBook.MadeAtDone(10, []));
            Assert.Equal(10m, ProductionLogBook.MadeAtDone(10, [new ProductionLog()])); // an open or empty run counted nothing
            Assert.Equal(7m, ProductionLogBook.MadeAtDone(10, [new ProductionLog { Quantity = 4, ScrapQuantity = 1 }, new ProductionLog { Quantity = 3 }]));
            Assert.Equal(0m, ProductionLogBook.MadeAtDone(10, [new ProductionLog { ScrapQuantity = 2 }]));
            Assert.Equal(12m, ProductionLogBook.MadeAtDone(10, [new ProductionLog { Quantity = 12 }]));
        }

        // ---- Reorder ------------------------------------------------------------------------------

        [Fact]
        public void A_reorder_suggests_its_quantity_raised_to_the_least_order()
        {
            Assert.Equal(12m, Reordering.Suggest(reorderQuantity: 10, minOrder: 12, covered: false));
            Assert.Equal(10m, Reordering.Suggest(reorderQuantity: 10, minOrder: 4, covered: false));
            Assert.Equal(10m, Reordering.Suggest(reorderQuantity: 10, minOrder: null, covered: false));
            Assert.Null(Reordering.Suggest(reorderQuantity: 10, minOrder: 12, covered: true));
            Assert.Null(Reordering.Suggest(reorderQuantity: null, minOrder: 12, covered: false));
        }

        [Fact]
        public void Short_wins_then_on_order_covers_the_level_else_low()
        {
            Assert.Equal(ReorderState.Short, Reordering.StateOf(ready: 4, level: 8, onOrder: 10, toDeliver: 6));
            Assert.Equal(ReorderState.OnOrder, Reordering.StateOf(ready: 18, level: 20, onOrder: 16, toDeliver: 0));
            Assert.Equal(ReorderState.Low, Reordering.StateOf(ready: 3, level: 10, onOrder: 0, toDeliver: 0));
            Assert.Equal(ReorderState.Low, Reordering.StateOf(ready: 3, level: 10, onOrder: 7, toDeliver: 3)); // 3 + 7 is not above 10
        }

        [Fact]
        public void A_reorder_goes_to_a_priced_supplier_in_the_default_currency_cheapest_then_quickest()
        {
            SupplierOffer Offer(string name, decimal? price, bool inDefault = true, int? lead = null) =>
                new(Guid.NewGuid(), name, lead, null, 10, price is decimal p ? Price(p) : null, price is null ? null : inDefault ? "USD" : "EUR", inDefault);
            Assert.Equal("Cheap", Reordering.Pick([Offer("Dear", 12), Offer("Cheap", 9), Offer("Unpriced", null, lead: 1)])!.Name);
            Assert.Equal("Dollars", Reordering.Pick([Offer("Euros", 5, inDefault: false), Offer("Dollars", 9)])!.Name);
            Assert.Equal("Quick", Reordering.Pick([Offer("Slow", 9, lead: 20), Offer("Quick", 9, lead: 5)])!.Name);
            Assert.Null(Reordering.Pick([]));
        }

        [Fact]
        public void The_stock_report_says_short_before_low_and_nothing_when_fine()
        {
            Assert.Equal("Short 2", Reordering.StockState(ready: 4, level: 8, toDeliver: 6, Pieces)!.Text);
            Assert.Equal(TradeState.Low, Reordering.StockState(ready: 3, level: 10, toDeliver: 0, Pieces));
            Assert.Null(Reordering.StockState(ready: 30, level: 10, toDeliver: 6, Pieces));
            Assert.Null(Reordering.StockState(ready: 3, level: null, toDeliver: 0, Pieces));
        }

        // ---- Money and quantities -----------------------------------------------------------------

        [Fact]
        public void A_line_s_amount_and_the_totals_have_the_currency_s_decimals_and_add_up()
        {
            var standard = new TaxRate { Name = "KDV %20", Percentage = 20 };
            var oak = new DocumentLine(40, 86.50m, DiscountPercent: 5, Tax: standard);
            var glue = new DocumentLine(3, 4.335m, Tax: standard);
            Assert.Equal(new LineAmounts(3460.00m, 173.00m, 3287.00m, 657.40m), Money.Line(oak, Dollars));
            Assert.Equal(13.01m, Money.Line(glue, Dollars).Net); // 13.005 rounds half away from zero
            var totals = Money.Totals([oak, glue], Dollars);
            Assert.Equal(3473.01m, totals.Lines);
            Assert.Equal(-173.00m, totals.Discount);
            Assert.Equal(totals.Lines + totals.Discount, totals.Net);
            Assert.Equal(657.40m + 2.60m, totals.Tax);
            Assert.Equal(totals.Net + totals.Tax, totals.Total);
            Assert.Equal(1250m, Money.Totals([new DocumentLine(1, 1249.5m)], Yen).Total);
        }

        [Fact]
        public void Money_and_quantities_are_written_with_their_own_decimals()
        {
            Assert.Equal("3,287.00", Money.Text(3287m, Dollars));
            Assert.Equal("USD 3,287.00", Money.WithCode(3287m, Dollars));
            Assert.Equal("1,250", Money.Text(1249.5m, Yen));
            Assert.Equal("86.50", Money.PriceText(86.5m, Dollars));
            Assert.Equal("0.0125", Money.PriceText(0.0125m, Dollars));
            Assert.Equal("5,200", ItemLines.Text(5200m, Pieces));
            Assert.Equal("31.250 kg", ItemLines.Text(31.25m, Kilograms, withUnit: true));
            Assert.Equal("+1", ItemLines.Signed(1m, Pieces));
            Assert.Equal("-0.350", ItemLines.Signed(-0.35m, Kilograms));
            Assert.Equal("31.250", ItemLines.InUnit(31.25m, Kilograms).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        // ---- Item history -------------------------------------------------------------------------

        [Fact]
        public void Ready_after_is_worked_back_from_what_is_ready_now()
        {
            var day = new DateTime(2026, 11, 20, 9, 0, 0);
            var rows = ItemMoves.WithReadyAfter(13, [
                new ItemMove(day, "Received", 10, 10),
                new ItemMove(day.AddDays(1), "Moved", 4, 0),
                new ItemMove(day.AddDays(2), "Delivered", -3, -3),
                new ItemMove(day.AddDays(3), "Counted", 1, 1)
            ]);
            Assert.Equal(["Counted", "Delivered", "Moved", "Received"], rows.Select(r => r.Move.What));
            Assert.Equal([13m, 12m, 15m, 15m], rows.Select(r => r.ReadyAfter));
        }

        [Fact]
        public void A_movement_of_unknown_change_makes_every_older_ready_after_unknown()
        {
            var day = new DateTime(2026, 11, 20);
            var rows = ItemMoves.WithReadyAfter(8, [
                new ItemMove(day, "Received", 5, 5),
                new ItemMove(day.AddDays(1), "Counted", null, null),
                new ItemMove(day.AddDays(2), "Delivered", -2, -2)
            ]);
            Assert.Equal([8m, 10m, null], rows.Select(r => r.ReadyAfter));
        }

        // ---- States -------------------------------------------------------------------------------

        [Fact]
        public void The_state_words_carry_their_tones()
        {
            Assert.Equal(StateTone.Draft, TradeState.Quote.Tone);
            Assert.Equal(new CellState("Quote, valid until 10 Dec 2026", StateTone.Draft, null), TradeState.QuoteUntil(new DateTime(2026, 12, 10)).Cell());
            Assert.Equal(StateTone.Waiting, TradeState.WaitingForApproval.Tone);
            Assert.Equal(StateTone.Part, TradeState.ReceivedInPart.Tone);
            Assert.Equal(StateTone.Stopped, TradeState.Rejected.Tone);
            Assert.Equal(new CellState("Short 0.350", StateTone.Warning, "sale 1048"), TradeState.Short(0.35m, Kilograms).Cell("sale 1048"));
            Assert.Equal("Ends in 4 days", TradeState.EndsIn(4).Text);
            Assert.Equal("Ends in 1 day", TradeState.EndsIn(1).Text);
            Assert.Equal("Ends today", TradeState.EndsIn(0).Text);
        }

        [Fact]
        public void A_running_process_says_its_step_and_whom_it_waits_for()
        {
            static PersonInfo Person(string name) => new(Guid.NewGuid(), name, "", null, null, null, null);
            var approve = new WaitingStep(Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), "Approve", Today, [Person("Priya Nair")], null);
            var place = new ProcessPlace(Guid.Empty, 1045, ProcessStatus.Running, [approve], null, null, null);
            Assert.Equal(new CellState("Waiting for approval", StateTone.Waiting, "Approve · waits for Priya Nair"), place.Cell(TradeState.WaitingForApproval));
            Assert.True(place.IsWaitingAt(approve.StepId));

            var receive = new WaitingStep(Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), "Receive goods", Today, [Person("Daniel Moore"), Person("Ayşe Demir")], null);
            var nobody = new WaitingStep(Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), "Check", Today, [], "Nobody is in the position Buyer.");
            Assert.Equal("Receive goods · waits for Daniel Moore, Ayşe Demir; Check · Nobody is in the position Buyer.",
                new ProcessPlace(Guid.Empty, 1046, ProcessStatus.Running, [receive, nobody], null, null, null).Detail);

            var closed = new ProcessPlace(Guid.Empty, 1047, ProcessStatus.Completed, [], null, null, null);
            Assert.Null(closed.Detail);
            Assert.Equal(new CellState("Closed", StateTone.Done, null), closed.Cell(TradeState.Closed));
        }

        [Fact]
        public void A_step_named_as_the_state_s_word_is_not_said_again_under_it()
        {
            var quote = new WaitingStep(Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), "Quote", Today,
                [new PersonInfo(Guid.NewGuid(), "Hannah Ward", "", null, null, null, null)], null);
            var place = new ProcessPlace(Guid.Empty, 1048, ProcessStatus.Running, [quote], null, null, null);
            Assert.Equal(new CellState("Quote", StateTone.Draft, "waits for Hannah Ward"), place.Cell(TradeState.Quote));
            Assert.Equal(new CellState("Quote, valid until 10 Dec 2026", StateTone.Draft, "waits for Hannah Ward"),
                place.Cell(TradeState.QuoteUntil(new DateTime(2026, 12, 10))));
            // Another state over the same step names it; the second line alone still does.
            Assert.Equal("Quote · waits for Hannah Ward", place.Cell(TradeState.SentBack).Detail);
            Assert.Equal("Quote · waits for Hannah Ward", place.Detail);
        }

        // ---- Taxes (the company's own; Inventory.Taxes) ----------------------------------------------

        [Fact]
        public void A_tax_no_line_uses_changes_in_place()
        {
            var context = new MemoryContext(new MemoryData());
            var kdv = Taxes.Save(context, null, "KDV %18", 18m);
            var saved = Taxes.Save(context, kdv.Id, "KDV %20", 20m);
            Assert.Same(kdv, saved);
            Assert.Equal(("KDV %20", 20m, false), (kdv.Name, kdv.Percentage, kdv.IsDeleted));
            Assert.Equal(new[] { kdv.Id }, Taxes.InUse(context).Select(t => t.Id));
        }

        [Fact]
        public void A_tax_a_line_uses_never_changes_a_new_rate_is_a_new_tax_and_the_items_move_to_it()
        {
            var data = new MemoryData();
            var context = new MemoryContext(data);
            var kdv = Taxes.Save(context, null, "KDV", 18m);
            var desk = data.Set<Item>().Add(new Item { Code = "DK-140", Name = "Oak desk", TaxRateId = kdv.Id });
            var line = data.Set<SaleLine>().Add(new SaleLine { ItemId = desk.Id, Quantity = 1, UnitPrice = 100m, TaxRateId = kdv.Id });

            var now = Taxes.Save(context, kdv.Id, "KDV", 20m);

            Assert.NotEqual(kdv.Id, now.Id);
            Assert.Equal(("KDV", 18m, true), (kdv.Name, kdv.Percentage, kdv.IsDeleted)); // as it was, out of use
            Assert.Equal(("KDV", 20m, false), (now.Name, now.Percentage, now.IsDeleted));
            Assert.Equal(now.Id, desk.TaxRateId);
            Assert.Equal(kdv.Id, line.TaxRateId); // the document reads as it was issued
            Assert.Equal(new[] { now.Id }, Taxes.InUse(context).Select(t => t.Id));
            Assert.Equal(1, Taxes.ItemsUsing(context)[now.Id]);
            Assert.Equal(0, Taxes.LinesUsing(context)[now.Id]);
            Assert.Contains("inventory:taxes", data.Locks);
        }

        [Fact]
        public void A_tax_needs_a_name_no_tax_in_use_has_and_a_rate_from_0_to_100_with_at_most_four_decimals()
        {
            var context = new MemoryContext(new MemoryData());
            Taxes.Save(context, null, "GST", 5m);
            Assert.Equal("Give the tax a name.", Assert.Throws<StockException>(() => Taxes.Save(context, null, "  ", 5m)).Message);
            Assert.Equal("There is a tax named GST already; give this one another name.",
                Assert.Throws<StockException>(() => Taxes.Save(context, null, "gst", 7m)).Message);
            Assert.Throws<StockException>(() => Taxes.Save(context, null, "Luxury", 100.5m));
            Assert.Throws<StockException>(() => Taxes.Save(context, null, "Luxury", -1m));
            Assert.Equal("Give the rate with at most 4 decimals.", Assert.Throws<StockException>(() => Taxes.Save(context, null, "City", 4.50001m)).Message);
            Assert.Equal(8.875m, Taxes.Save(context, null, "Sales tax", 8.875m).Percentage);
            Assert.Equal("8.875%", Taxes.RateText(8.8750m));
        }

        [Fact]
        public void A_tax_taken_out_of_use_frees_its_name_and_an_item_whose_default_it_was_says_so()
        {
            var data = new MemoryData();
            var context = new MemoryContext(data);
            var gst = Taxes.Save(context, null, "GST", 5m);
            var lamp = data.Set<Item>().Add(new Item { Code = "LP-1", Name = "Lamp", TaxRateId = gst.Id });
            Taxes.TakeOutOfUse(context, gst.Id);
            Assert.False(Taxes.AnyInUse(context));
            Assert.Equal(gst.Id, lamp.TaxRateId);
            Assert.Equal("GST is no longer in use; choose another tax from the list, or leave it empty.", Taxes.DefaultProblem(context, gst.Id));
            Assert.Null(Taxes.DefaultProblem(context, null));
            var again = Taxes.Save(context, null, "GST", 9m);
            Assert.Null(Taxes.DefaultProblem(context, again.Id));
            Assert.Equal(again.Id, Taxes.Default(Taxes.InUseById(context), again.Id)?.Id);
            Assert.Null(Taxes.Default(Taxes.InUseById(context), gst.Id)); // an item's default out of use fills nothing
        }

        [Fact]
        public void A_line_s_tax_is_its_net_times_the_tax_s_rate_rounded_per_line()
        {
            var salesTax = new TaxRate { Name = "Sales tax 8.875%", Percentage = 8.875m };
            Assert.Equal(new LineAmounts(100.00m, 0m, 100.00m, 8.88m), Money.Line(new DocumentLine(1, 100m, Tax: salesTax), Dollars)); // 8.875 rounds away from zero
            var totals = Money.Totals([new DocumentLine(1, 100m, Tax: salesTax), new DocumentLine(1, 100m, Tax: salesTax)], Dollars);
            Assert.Equal(17.76m, totals.Tax); // each line rounded first
            Assert.Equal(217.76m, totals.Total);
        }

        [Fact]
        public void The_totals_have_a_tax_row_only_where_a_tax_is_in_use_or_on_a_line()
        {
            var data = new MemoryData();
            var context = new MemoryContext(data);
            var plain = new DocumentLine(2, 50m);
            Assert.False(Taxes.Shown(context, [plain]));
            Assert.Equal((0m, 100m), (Money.Totals([plain], Dollars).Tax, Money.Totals([plain], Dollars).Total));
            var old = new TaxRate { Name = "GST", Percentage = 5m, IsDeleted = true };
            Assert.True(Taxes.Shown(context, [plain, new DocumentLine(1, 100m, Tax: old)])); // a document that has one reads as it was
            Assert.Equal((5m, 205m), (Money.Totals([plain, new DocumentLine(1, 100m, Tax: old)], Dollars).Tax, Money.Totals([plain, new DocumentLine(1, 100m, Tax: old)], Dollars).Total));
            Taxes.Save(context, null, "Exempt", 0m);
            Assert.True(Taxes.Shown(context, [plain]));
        }

        [Fact]
        public void A_line_carries_its_tax_by_id_and_an_emptied_tax_is_no_tax()
        {
            var context = new MemoryContext(new MemoryData());
            var gst = Taxes.Save(context, null, "GST", 5m);
            var id = gst.Id.ToString();
            var taxes = Taxes.ForSale(context, [id]);
            Assert.Same(gst, taxes.Read("GST", id, "Lines, row 1"));
            Assert.Same(gst, taxes.Find(" gst ", id));
            Assert.Null(taxes.Read("", id, "Lines, row 1")); // emptied: no tax, whatever the Id cell still holds
            Assert.Null(taxes.IdFor(" ", id)); // and working the line out empties the Id too
            Assert.Equal(id, taxes.IdFor("GST", id));
            Assert.Equal("Lines, row 2: choose the tax from the list, or leave Tax empty.",
                Assert.Throws<StockException>(() => taxes.Read("GST", null, "Lines, row 2")).Message); // typed, not chosen
            Assert.Throws<StockException>(() => taxes.Read("Other", id, "Lines, row 2")); // a name that is not its Id's tax's
            Assert.Null(taxes.Find("Other", id));
        }

        [Fact]
        public void A_line_keeps_a_tax_taken_out_of_use_but_it_cannot_be_chosen_anew()
        {
            var data = new MemoryData();
            var sale = Guid.NewGuid();
            var context = new MemoryContext(data, sale);
            var gst = Taxes.Save(context, null, "GST", 5m);
            var id = gst.Id.ToString();
            data.Set<SaleLine>().Add(new SaleLine { SaleId = sale, ItemId = Guid.NewGuid(), Quantity = 1, UnitPrice = 10m, TaxRateId = gst.Id });
            Taxes.TakeOutOfUse(context, gst.Id);
            Assert.Same(gst, Taxes.ForSale(context, [id]).Read("GST", id, "Lines, row 1")); // the order under way keeps it
            var another = new MemoryContext(data, Guid.NewGuid());
            Assert.Equal("Lines, row 1: GST is no longer in use; choose another tax from the list, or leave Tax empty.",
                Assert.Throws<StockException>(() => Taxes.ForSale(another, [id]).Read("GST", id, "Lines, row 1")).Message);
            Assert.Empty(Taxes.InUse(another));
        }

        [Fact]
        public void Working_the_lines_out_never_fills_a_tax_so_an_emptied_one_stays_empty()
        {
            var data = new MemoryData();
            var context = new MemoryContext(data);
            data.Set<Currency>().Add(new Currency { Code = "USD", Decimals = 2, IsDefault = true });
            var pieces = data.Set<UnitOfMeasure>().Add(new UnitOfMeasure { Code = "pcs", Decimals = 0 });
            var kdv = Taxes.Save(context, null, "KDV %20", 20m);
            data.Set<Item>().Add(new Item { Code = "DK-140", Name = "Oak desk", UnitOfMeasureId = pieces.Id, TaxRateId = kdv.Id });
            var form = new PurchaseFormData
            {
                Currency = "USD",
                Lines = [new() { ItemCode = "DK-140", Quantity = 2, UnitPrice = 100m, Tax = null, TaxId = kdv.Id.ToString() }]
            };
            PurchaseLines.Work(context, form);
            var row = form.Lines![0];
            Assert.Equal(("Oak desk", 200.00m), (row.ItemName, row.Amount));
            Assert.Null(row.Tax); // the item's default is not put back
            Assert.Null(row.TaxId);
        }

        // ---- Receiving and delivering start with what remains -----------------------------------------

        [Fact]
        public void Receiving_and_delivering_start_with_what_remains_and_a_delivery_never_with_more_than_is_ready()
        {
            Assert.Equal(24m, PurchaseLines.ComingNow(24m, Pieces));
            Assert.Equal(31.250m, PurchaseLines.ComingNow(31.25m, Kilograms));
            Assert.Null(PurchaseLines.ComingNow(0m, Pieces)); // a finished line stays empty
            Assert.Equal(12m, SaleLines.LeavingNow(remaining: 12m, ready: 30m, Pieces));
            Assert.Equal(5m, SaleLines.LeavingNow(remaining: 12m, ready: 5m, Pieces));
            Assert.Null(SaleLines.LeavingNow(remaining: 12m, ready: 0m, Pieces));
            Assert.Null(SaleLines.LeavingNow(remaining: 0m, ready: 30m, Pieces));
        }

        // ---- Receiving and delivering in part come back to their step ----------------------------------

        // An order as WhereItIs reads it: waiting at its step after an action, or ended by one.
        private static ProcessPlace WaitingAt(Guid step, Guid lastAction) =>
            new(Guid.Empty, 1045, ProcessStatus.Running, [new WaitingStep(Guid.Empty, Guid.NewGuid(), step, "Step", Today, [], null)], step, lastAction, Today);

        private static ProcessPlace EndedBy(Guid step, Guid lastAction) => new(Guid.Empty, 1045, ProcessStatus.Completed, [], step, lastAction, Today);

        [Fact]
        public void A_part_received_comes_back_to_receive_goods_and_the_last_one_ends_the_purchase()
        {
            var data = new MemoryData();
            var purchase = Guid.NewGuid();
            var request = new TransitionRequest<PurchaseFormData>(new PurchaseFormData(), new MemoryContext(data, purchase));
            var oak = data.Set<PurchaseLine>().Add(new PurchaseLine { PurchaseId = purchase, ItemId = Guid.NewGuid(), Quantity = 16 });
            var glue = data.Set<PurchaseLine>().Add(new PurchaseLine { PurchaseId = purchase, ItemId = Guid.NewGuid(), Quantity = 3 });
            var buy = new PurchaseProcess();
            bool BackToReceiveGoods() => buy.GoToReceiveGoodsAfterReceiveGoodsReceivePart(request);
            OrderFill Fill() => OrderProgress.Fill(OrderProgress.OfPurchase(data, purchase));

            // Receive part with every row emptied: nothing came, the step comes back.
            Assert.True(BackToReceiveGoods());
            // 10 of the 16 oak tops and all the glue came: 6 are still to come - back to Receive goods, Received in part.
            data.Set<PurchaseReceipt>().Add(new PurchaseReceipt { PurchaseLineId = oak.Id, WorkflowStepId = Guid.NewGuid(), Quantity = 10 });
            data.Set<PurchaseReceipt>().Add(new PurchaseReceipt { PurchaseLineId = glue.Id, WorkflowStepId = Guid.NewGuid(), Quantity = 3 });
            Assert.True(BackToReceiveGoods());
            Assert.Equal(TradeState.ReceivedInPart, PurchaseFlow.StateOf(WaitingAt(PurchaseFlow.ReceiveStep, PurchaseFlow.ReceivePart), Fill()));
            // The last 6 came: no path of Receive part holds, so its branch ends and the purchase with it - Closed.
            data.Set<PurchaseReceipt>().Add(new PurchaseReceipt { PurchaseLineId = oak.Id, WorkflowStepId = Guid.NewGuid(), Quantity = 6 });
            Assert.False(BackToReceiveGoods());
            Assert.Equal(TradeState.Closed, PurchaseFlow.StateOf(EndedBy(PurchaseFlow.ReceiveStep, PurchaseFlow.ReceivePart), Fill()));
        }

        [Fact]
        public void A_part_delivered_comes_back_to_deliver_and_the_last_one_ends_the_sale()
        {
            var data = new MemoryData();
            var sale = Guid.NewGuid();
            var request = new TransitionRequest<SaleFormData>(new SaleFormData(), new MemoryContext(data, sale));
            var oil = data.Set<SaleLine>().Add(new SaleLine { SaleId = sale, ItemId = Guid.NewGuid(), Quantity = 12.5m });
            var process = new SaleProcess();
            bool BackToDeliver() => process.GoToDeliverAfterDeliverDeliverPart(request);
            OrderFill Fill() => OrderProgress.Fill(OrderProgress.OfSale(data, sale));

            // Deliver part with every row emptied: nothing went, the step comes back.
            Assert.True(BackToDeliver());
            // 5 of the 12.5 kg went: 7.5 are still to go - back to Deliver, Delivered in part.
            data.Set<SaleDelivery>().Add(new SaleDelivery { SaleLineId = oil.Id, WorkflowStepId = Guid.NewGuid(), Quantity = 5m });
            Assert.True(BackToDeliver());
            Assert.Equal(TradeState.DeliveredInPart, SaleFlow.StateOf(WaitingAt(SaleFlow.DeliverStep, SaleFlow.DeliverPart), Fill(), null));
            // The last 7.5 went: no path of Deliver part holds, so its branch ends and the sale with it - Closed.
            data.Set<SaleDelivery>().Add(new SaleDelivery { SaleLineId = oil.Id, WorkflowStepId = Guid.NewGuid(), Quantity = 7.5m });
            Assert.False(BackToDeliver());
            Assert.Equal(TradeState.Closed, SaleFlow.StateOf(EndedBy(SaleFlow.DeliverStep, SaleFlow.DeliverPart), Fill(), null));
        }
    }

    // ---- The module's tables in memory, for the rules that read and write them (no database) ----------------

    /// <summary>The process data of one test: each model's rows in a list; Query is LINQ over them, Lock only notes its key.</summary>
    file sealed class MemoryData : IProcessData
    {
        private readonly Dictionary<Type, System.Collections.IList> tables = new();

        public List<string> Locks { get; } = new();

        public IDataSet<T> Set<T>() where T : class, new() => new MemorySet<T>(Rows<T>());

        public IQueryable<T> Query<T>() where T : class => Rows<T>().AsQueryable();

        public void Lock(string key) => Locks.Add(key);

        private List<T> Rows<T>()
        {
            if (!tables.TryGetValue(typeof(T), out var rows))
                tables[typeof(T)] = rows = new List<T>();
            return (List<T>)rows;
        }
    }

    /// <summary>One model's rows: Add gives an empty Id a new one and the row its CreatedAt, as the store does.</summary>
    file sealed class MemorySet<T>(List<T> rows) : IDataSet<T> where T : class, new()
    {
        private static readonly System.Reflection.PropertyInfo Key = typeof(T).GetProperty("Id")!;
        private static readonly System.Reflection.PropertyInfo? Created = typeof(T).GetProperty("CreatedAt");

        public T? Find(Guid id) => rows.FirstOrDefault(r => (Guid)Key.GetValue(r)! == id);

        public IReadOnlyList<T> All() => rows.ToList();

        public IReadOnlyList<T> Where(string condition, object? args = null) =>
            throw new NotSupportedException("The tests' store answers LINQ (Query) only.");

        public T Add(T item)
        {
            if ((Guid)Key.GetValue(item)! == Guid.Empty)
                Key.SetValue(item, Guid.NewGuid());
            if (Created?.PropertyType == typeof(DateTime) && (DateTime)Created.GetValue(item)! == default)
                Created.SetValue(item, DateTime.UtcNow);
            rows.Add(item);
            return item;
        }

        public void Update(T item)
        {
            if (!rows.Contains(item))
                throw new InvalidOperationException($"{typeof(T).Name} was not found; add it first.");
        }

        public void Remove(Guid id) => rows.RemoveAll(r => (Guid)Key.GetValue(r)! == id);
    }

    /// <summary>A process call over the tests' data: which process (its Id: a purchase's or a sale's own) and its data only.</summary>
    file sealed class MemoryContext(MemoryData data, Guid instance = default) : IFlowContext
    {
        public Guid InstanceId => instance;
        public Guid TemplateId => Guid.Empty;
        public Guid StepId => Guid.Empty;
        public Guid? ActionId => null;
        public Guid RunStepId => Guid.Empty;
        public PersonInfo Initiator => throw new NotSupportedException();
        public PersonInfo Actor => throw new NotSupportedException();
        public ArrivedBy? ArrivedBy => null;
        public DateTime UtcNow => new(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc);
        public IOrganizationView Organization => throw new NotSupportedException();
        public IProcessData Data => data;
        public CancellationToken CancellationToken => CancellationToken.None;
        public IQueryable<T> Query<T>() where T : class => Enumerable.Empty<T>().AsQueryable();
        public TForm? FormOf<TForm>(Guid instanceId) where TForm : class => null;
        public IReadOnlyList<WaitingStep> WaitingSteps(IEnumerable<Guid> instanceIds) => [];
    }
}
