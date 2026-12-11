using App.Processes.Inventory;
using App.Processes.Production;
using App.Processes.ProductionReport;
using App.Sdk;

namespace App.Tests.Features.Trade
{
    /// <summary>
    /// Produce and the Production report (EXPERIENCE.md "Produce", "Production report", "State Patterns", "Decided"; BackEnd/CLAUDE.md
    /// "Inventory and trade package"), the rules that need no database - the process code's own (ProductionRules, ReportRules)
    /// and the module's they use (ReportPeriod, CompanyClock); the test API runs the tests' process code, not the package's:
    /// - a short part is amber "Short N", never red, with "no alternate" when it has none to choose; an alternate that is enough
    ///   covers it; while a part is short the order cannot be sent, and the note says what is short and what to do;
    /// - an alternate is chosen for a part on a row of its own; a half row or a part on two rows is said;
    /// - performance is (good + scrap) x the target over the time, as totals - never an average of percentages - and may pass
    ///   100; quality is good / (good + scrap); a run still open counts in neither;
    /// - an order is made after its Done, cancelled after its Cancel or an administrator's cancel (never open), and while it runs
    ///   it is made in part once its runs logged good pieces;
    /// - Done puts the logged good pieces on the shelf, else the whole order (the module's rule, as the report reads it); a
    ///   cancelled order made nothing;
    /// - Show: Not finished is the open orders; Period: Custom shows From and To, both days included; This year from 1 January;
    /// - the product's lots in one cell; times on the company's clock.
    /// </summary>
    public sealed class ProductionTests
    {
        private static readonly DateTime Today = new(2026, 11, 24);
        private static readonly DateTime Start = new(2026, 11, 21, 9, 0, 0);
        private static readonly UnitOfMeasure Pieces = new() { Code = "pcs", Decimals = 0 };
        private static readonly UnitOfMeasure Kilograms = new() { Code = "kg", Decimals = 3 };

        // A run that ended after so many minutes, with its good and scrap pieces and its target seconds per piece.
        private static ProductionLog Run(int minutes, decimal good, decimal scrap, decimal? target) =>
            new() { StartedAt = Start, EndedAt = Start.AddMinutes(minutes), Quantity = good, ScrapQuantity = scrap, StandardSeconds = target };

        // A run started and not finished.
        private static ProductionLog OpenRun() => new() { StartedAt = Start, StandardSeconds = 600 };

        private static ProcessPlace Place(string status, Guid? lastAction, params WaitingStep[] waiting) =>
            new(Guid.Empty, 1052, status, waiting, null, lastAction, null);

        // ---- The order: its parts ---------------------------------------------------------------

        [Fact]
        public void A_short_part_says_how_many_are_missing_in_amber()
        {
            Assert.Equal("Short 3", ProductionRules.PartState(3, replaced: false, hasAlternates: true, choiceProblem: null, Pieces));
            Assert.Equal("Short 0.350", ProductionRules.PartState(0.35m, replaced: false, hasAlternates: true, choiceProblem: null, Kilograms));
            Assert.Equal("Short 3 · no alternate", ProductionRules.PartState(3, replaced: false, hasAlternates: false, choiceProblem: null, Pieces));
            Assert.Equal(StateTone.Warning, TradeState.Short(3, Pieces).Tone); // amber, never the product's red
        }

        [Fact]
        public void An_alternate_that_is_enough_covers_its_part_and_a_part_that_is_enough_is_quiet()
        {
            Assert.Equal(ProductionRules.CoveredByAlternate, ProductionRules.PartState(0, replaced: true, hasAlternates: true, choiceProblem: null, Pieces));
            Assert.Null(ProductionRules.PartState(0, replaced: false, hasAlternates: true, choiceProblem: null, Pieces));
            Assert.Equal("Short 2", ProductionRules.PartState(2, replaced: true, hasAlternates: true, choiceProblem: null, Pieces)); // the alternate is short too
            Assert.Equal("TP-160X is not one of its alternates",
                ProductionRules.PartState(3, replaced: false, hasAlternates: true, choiceProblem: "TP-160X is not one of its alternates", Pieces));
        }

        [Fact]
        public void An_order_with_a_short_part_cannot_be_sent_and_the_note_says_what_to_do()
        {
            Assert.Null(ProductionRules.ShortSentence([], anyAlternate: true));
            Assert.Equal("Can't be sent yet: Lift motor 24 V is short by 3 pcs. Make fewer, or order what is missing first.",
                ProductionRules.ShortSentence([("Lift motor 24 V", "3 pcs")], anyAlternate: false));
            var two = ProductionRules.ShortSentence([("Oak top 160", "3 pcs"), ("Wood glue", "0.250 kg")], anyAlternate: true);
            Assert.NotNull(two);
            Assert.StartsWith("Can't be sent yet: Oak top 160 is short by 3 pcs, Wood glue by 0.250 kg.", two);
            Assert.Contains("Alternates chosen", two);
        }

        [Fact]
        public void An_alternate_is_chosen_for_a_part_on_a_row_of_its_own()
        {
            var (chosen, problem) = ProductionRules.ChosenAlternates([("TP-160", "TP-160W"), (null, null), (" mt-24 ", "MT-24B")]);
            Assert.Null(problem);
            Assert.Equal("TP-160W", chosen["tp-160"]); // codes compare without regard to case
            Assert.Equal("MT-24B", chosen["MT-24"]);
            Assert.Equal(2, chosen.Count);

            Assert.Contains("row 2: TP-160 is already on another row",
                ProductionRules.ChosenAlternates([("TP-160", "TP-160W"), ("tp-160", "TP-160X")]).Problem);
            Assert.Contains("choose what goes instead of TP-160", ProductionRules.ChosenAlternates([("TP-160", " ")]).Problem);
            Assert.Contains("choose the part TP-160W goes instead of", ProductionRules.ChosenAlternates([(null, "TP-160W")]).Problem);
        }

        // ---- The Production step: runs ----------------------------------------------------------

        [Fact]
        public void Performance_is_a_ratio_of_totals_never_an_average_of_percentages()
        {
            // 4 desks of 35 minutes each in 155 minutes: 90%.
            Assert.Equal((long?)90, ProductionRules.Performance([Run(155, 4, 0, 35 * 60)]));
            // 1 piece of 10 minutes in 10 minutes (100%) and 1 in 90 minutes (11%): 20 of 100 minutes is 20%, not the 56% average.
            Assert.Equal((long?)20, ProductionRules.Performance([Run(10, 1, 0, 600), Run(90, 1, 0, 600)]));
            // Scrap took time too; faster than the target passes 100.
            Assert.Equal((long?)120, ProductionRules.Performance([Run(50, 5, 1, 600)]));
            // A run still open and a run without a target do not count; with none left there is no performance.
            Assert.Null(ProductionRules.Performance([OpenRun(), Run(60, 5, 0, null)]));
            Assert.Null(ProductionRules.Performance([]));
        }

        [Fact]
        public void Quality_is_the_good_share_of_what_came_out()
        {
            Assert.Equal((long?)80, ProductionRules.Quality([Run(10, 4, 1, null)]));
            Assert.Equal((long?)100, ProductionRules.Quality([Run(10, 4, 0, null), OpenRun()]));
            Assert.Null(ProductionRules.Quality([OpenRun()]));
            Assert.Null(ProductionRules.Quality([Run(10, 0, 0, null)]));
        }

        [Fact]
        public void The_step_says_how_far_the_order_has_come_and_what_Done_puts_on_the_shelf()
        {
            Assert.Equal("4 of 8 pcs made · 0 scrap · 4 to go", ProductionRules.Progress(4, 0, 8, Pieces));
            Assert.Equal("8 of 8 pcs made · 1 scrap", ProductionRules.Progress(8, 1, 8, Pieces));
            Assert.Equal("1.500 of 2.000 kg made · 0.100 scrap · 0.500 to go", ProductionRules.Progress(1.5m, 0.1m, 2, Kilograms));
            var sentence = ProductionRules.WorkSentence("4 pcs");
            Assert.Contains("Start run, then Finish run", sentence);
            Assert.Contains("Done closes the order and puts 4 pcs on the shelf; Cancel puts the parts back.", sentence);
        }

        // ---- How an order stands ----------------------------------------------------------------

        [Fact]
        public void An_order_is_made_after_Done_and_cancelled_after_its_Cancel_or_an_administrator_s_cancel()
        {
            Assert.Equal(ProductionOutcome.Open, ProductionRules.Outcome(Place(ProcessStatus.Running, null)));
            Assert.Equal(ProductionOutcome.Made, ProductionRules.Outcome(Place(ProcessStatus.Completed, ProductionProcess.DoneActionId)));
            Assert.Equal(ProductionOutcome.Cancelled, ProductionRules.Outcome(Place(ProcessStatus.Completed, ProductionProcess.CancelActionId)));
            // Cancelled by an administrator: never open, whatever was done last.
            Assert.Equal(ProductionOutcome.Cancelled, ProductionRules.Outcome(Place(ProcessStatus.Cancelled, null)));
            Assert.Equal(ProductionOutcome.Cancelled, ProductionRules.Outcome(Place(ProcessStatus.Cancelled, ProductionProcess.DoneActionId)));
            Assert.Equal(ProductionOutcome.Ended, ProductionRules.Outcome(Place(ProcessStatus.Completed, Guid.NewGuid())));
        }

        [Fact]
        public void Where_an_order_is_says_its_state_its_step_and_whom_it_waits_for()
        {
            Assert.Equal(TradeState.InProduction, ProductionRules.State(ProductionOutcome.Open, 0));
            Assert.Equal(TradeState.MadeInPart, ProductionRules.State(ProductionOutcome.Open, 4));
            Assert.Equal(TradeState.Made, ProductionRules.State(ProductionOutcome.Made, 8));
            Assert.Equal(StateTone.Stopped, ProductionRules.State(ProductionOutcome.Cancelled, 0).Tone);
            Assert.Equal(TradeState.Closed, ProductionRules.State(ProductionOutcome.Ended, 0));

            var person = new PersonInfo(Guid.NewGuid(), "Ayşe Demir", "", null, null, null, null);
            var waits = new WaitingStep(Guid.Empty, Guid.NewGuid(), ProductionProcess.ProductionStepId, "Production", Today, [person], null);
            var place = Place(ProcessStatus.Running, null, waits);
            Assert.Equal(new CellState("Made in part", StateTone.Part, "Production · waits for Ayşe Demir"),
                place.Cell(ProductionRules.State(ProductionRules.Outcome(place), 4)));
            Assert.Equal(new CellState("Cancelled", StateTone.Stopped, null),
                Place(ProcessStatus.Cancelled, null).Cell(ProductionRules.State(ProductionOutcome.Cancelled, 0)));
        }

        [Fact]
        public void Done_makes_the_logged_good_pieces_else_the_whole_order_and_a_cancelled_order_made_nothing()
        {
            Assert.Equal((decimal?)8m, ProductionRules.Made(ProductionOutcome.Made, 8, [])); // no run counted: the whole order
            Assert.Equal((decimal?)4m, ProductionRules.Made(ProductionOutcome.Made, 8, [Run(60, 4, 1, null)]));
            Assert.Equal((decimal?)4m, ProductionRules.Made(ProductionOutcome.Open, 8, [Run(60, 4, 1, null), OpenRun()])); // so far
            Assert.Equal((decimal?)0m, ProductionRules.Made(ProductionOutcome.Cancelled, 8, [Run(60, 4, 0, null)]));
            Assert.Null(ProductionRules.Made(ProductionOutcome.Ended, 8, []));
        }

        // ---- The report's Find row and cells ------------------------------------------------------

        [Fact]
        public void Show_not_finished_lists_the_open_orders_only()
        {
            Assert.Equal(ReportRules.NotFinished, ReportRules.ShowChoices[0]);
            Assert.True(ReportRules.Shows(ReportRules.NotFinished, ProductionOutcome.Open));
            Assert.False(ReportRules.Shows(ReportRules.NotFinished, ProductionOutcome.Made));
            Assert.False(ReportRules.Shows(ReportRules.NotFinished, ProductionOutcome.Cancelled));
            Assert.True(ReportRules.Shows(null, ProductionOutcome.Open));
            Assert.True(ReportRules.Shows("made", ProductionOutcome.Made));
            Assert.False(ReportRules.Shows(ReportRules.Made, ProductionOutcome.Cancelled));
            Assert.True(ReportRules.Shows(ReportRules.Cancelled, ProductionOutcome.Cancelled));
            Assert.True(ReportRules.Shows(ReportRules.All, ProductionOutcome.Ended));
            Assert.True(ReportRules.OnlyOpen(ReportRules.NotFinished));
            Assert.False(ReportRules.OnlyOpen(ReportRules.All));
            Assert.False(ReportRules.OnlyOpen(ReportRules.Cancelled));
            Assert.True(ReportRules.OnlyEnded(ReportRules.Made));
            Assert.False(ReportRules.OnlyEnded(ReportRules.All));
            Assert.False(ReportRules.OnlyEnded(null));
        }

        [Fact]
        public void A_period_is_one_choice_and_custom_takes_both_its_days()
        {
            Assert.Equal(((DateTime?)new DateTime(2026, 10, 25), (DateTime?)null), ReportPeriod.Days(ReportPeriod.Last30Days, Today, null, null));
            Assert.Equal(((DateTime?)new DateTime(2026, 8, 24), (DateTime?)null), ReportPeriod.Days(ReportPeriod.Last3Months, Today, null, null));
            Assert.Equal(((DateTime?)new DateTime(2026, 1, 1), (DateTime?)null), ReportPeriod.Days(ReportPeriod.ThisYear, Today, null, null));
            Assert.Equal(((DateTime?)null, (DateTime?)null), ReportPeriod.Days(ReportPeriod.AllTime, Today, new DateTime(2026, 11, 1), null));
            Assert.Equal(((DateTime?)new DateTime(2026, 11, 1), (DateTime?)new DateTime(2026, 11, 25)),
                ReportPeriod.Days(ReportPeriod.Custom, Today, new DateTime(2026, 11, 1), new DateTime(2026, 11, 24)));
            Assert.Equal(((DateTime?)null, (DateTime?)new DateTime(2026, 11, 25)), ReportPeriod.Days("custom", Today, null, new DateTime(2026, 11, 24)));
            Assert.Equal(((DateTime?)null, (DateTime?)null), ReportPeriod.Days("Next week", Today, null, null));
            Assert.True(ReportPeriod.IsCustom("Custom"));
            Assert.False(ReportPeriod.IsCustom(ReportPeriod.AllTime));
        }

        [Fact]
        public void The_product_s_lots_fit_one_cell()
        {
            Assert.Equal("—", ReportRules.LotText([]));
            Assert.Equal("DK0000318", ReportRules.LotText(["DK0000318"]));
            Assert.Equal("SN0000101–SN0000120", ReportRules.LotText(["SN0000120", "SN0000101", "SN0000105"]));
        }

        [Fact]
        public void Times_are_read_on_the_company_s_clock()
        {
            var plusThree = new CompanyClock(TimeZoneInfo.CreateCustomTimeZone("Test +03", TimeSpan.FromHours(3), "Test +03", "Test +03"));
            var stored = new DateTime(2026, 11, 21, 21, 30, 0, DateTimeKind.Utc);
            Assert.Equal("22 Nov 2026 00:30", plusThree.Moment(stored));
            Assert.Equal("22 Nov 2026", plusThree.Day(stored));
            Assert.Equal(new DateTime(2026, 11, 22), plusThree.Today(stored));
            // The company's 22 November begins at 21:00 UTC the day before: a period's day is counted from there.
            Assert.Equal(new DateTime(2026, 11, 21, 21, 0, 0), plusThree.Utc(new DateTime(2026, 11, 22)));
            Assert.Equal("21 Nov 2026 21:30", new CompanyClock(TimeZoneInfo.Utc).Moment(stored));
        }
    }
}
