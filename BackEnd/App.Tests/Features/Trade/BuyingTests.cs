using App.Processes.Inventory;
using App.Processes.Prices;
using App.Processes.Purchase;
using App.Processes.PurchaseReport;
using App.Processes.QuoteNote;
using App.Processes.Reorder;
using App.Sdk;

namespace App.Tests.Features.Trade
{
    /// <summary>
    /// The Buying pages' rules (EXPERIENCE.md "Buying", "Decided"; DESIGN.md "The states"), on their own - the test API runs
    /// the tests' process code, not the package's, so these read the rules Buy and its reports share, without a database:
    /// - where a purchase is: a quote (or an order not yet sent) is Quote; at Approve, Waiting for approval; sent back to the
    ///   buyer, Sent back; at Receive goods, Ordered until something came, then Received in part; ended, Rejected when its last
    ///   action was Reject, Quote closed when it was Close quote (no order came of it, ended without effect), else Closed;
    ///   cancelled, Cancelled;
    /// - Send back, Reject and Close quote need a reason; Receive and close needs one only while something is still to come
    ///   once what came now is in (Q13) - more than remains is taken, never refused;
    /// - Approve checks again that the supplier is still a supplier in use and says what to do, as Sale's Approve does;
    /// - the Purchase report's Show: Not closed by default (every running one), Quote takes the sent-back ones too, Quote closed
    ///   the quotes closed, Cancelled an administrator's cancels, All takes the cancelled ones too; its Period: Last 30 days, Last 3 months, This year, All time, Custom
    ///   (From and To, both days in) - From and To are asked only for Custom (Q7) - in days on the company's clock;
    /// - a price's validity is quiet while far off, "Ends in N days" within 7 days, "Expired" once past - counted from the
    ///   company's today;
    /// - a reorder's suggested quantity says when the supplier's least order raised it, and nothing ("—") when none is suggested;
    /// - the lots a receipt gave read as one or two numbers, or the first and the last with how many.
    /// </summary>
    public sealed class BuyingTests
    {
        private static readonly DateTime Today = new(2026, 11, 25);
        private static readonly UnitOfMeasure Pieces = new() { Code = "pcs", Decimals = 0 };
        private static readonly UnitOfMeasure Kilograms = new() { Code = "kg", Decimals = 3 };

        private static ProcessPlace Running(Guid waitingAt, Guid? lastAction = null) =>
            new(Guid.NewGuid(), 1045, ProcessStatus.Running,
                [new WaitingStep(Guid.Empty, Guid.NewGuid(), waitingAt, "Step", Today, [], null)], null, lastAction, Today);

        private static ProcessPlace Ended(string status, Guid? lastAction) =>
            new(Guid.NewGuid(), 1029, status, [], null, lastAction, Today);

        // ---- Where a purchase is ------------------------------------------------------------------

        [Fact]
        public void A_quote_and_an_order_not_yet_sent_are_quotes()
        {
            Assert.Equal(TradeState.Quote, PurchaseFlow.StateOf(Running(PurchaseFlow.QuoteStep, PurchaseFlow.SaveQuote), OrderFill.Nothing));
            Assert.Equal(TradeState.Quote, PurchaseFlow.StateOf(Running(PurchaseFlow.OrderStep, PurchaseFlow.MakeItAnOrder), OrderFill.Nothing));
            Assert.Equal(StateTone.Draft, TradeState.Quote.Tone);
        }

        [Fact]
        public void An_order_sent_back_to_the_buyer_says_so()
        {
            Assert.Equal(TradeState.SentBack, PurchaseFlow.StateOf(Running(PurchaseFlow.OrderStep, PurchaseFlow.SendBack), OrderFill.Nothing));
            Assert.Equal(TradeState.WaitingForApproval, PurchaseFlow.StateOf(Running(PurchaseFlow.ApproveStep, PurchaseFlow.SendForApproval), OrderFill.Nothing));
        }

        [Fact]
        public void Receiving_is_ordered_until_something_came()
        {
            Assert.Equal(TradeState.Ordered, PurchaseFlow.StateOf(Running(PurchaseFlow.ReceiveStep, PurchaseFlow.Approve), OrderFill.Nothing));
            Assert.Equal(TradeState.ReceivedInPart, PurchaseFlow.StateOf(Running(PurchaseFlow.ReceiveStep, PurchaseFlow.ReceivePart), OrderFill.Part));
        }

        [Fact]
        public void An_ended_purchase_is_rejected_closed_or_cancelled()
        {
            Assert.Equal(TradeState.Rejected, PurchaseFlow.StateOf(Ended(ProcessStatus.Completed, PurchaseFlow.Reject), OrderFill.Nothing));
            Assert.Equal(TradeState.Closed, PurchaseFlow.StateOf(Ended(ProcessStatus.Completed, PurchaseFlow.ReceiveAndClose), OrderFill.Part));
            Assert.Equal(TradeState.Closed, PurchaseFlow.StateOf(Ended(ProcessStatus.Completed, PurchaseFlow.ReceivePart), OrderFill.All));
            Assert.Equal(TradeState.Cancelled, PurchaseFlow.StateOf(Ended(ProcessStatus.Cancelled, PurchaseFlow.Approve), OrderFill.Nothing));
        }

        [Fact]
        public void A_closed_quote_ended_without_an_order_and_a_saved_one_is_still_a_quote()
        {
            var closed = PurchaseFlow.StateOf(Ended(ProcessStatus.Completed, PurchaseFlow.CloseQuote), OrderFill.Nothing);
            Assert.Equal(TradeState.QuoteClosed, closed);
            Assert.Equal("Quote closed", closed.Text);
            Assert.Equal(StateTone.Stopped, closed.Tone);
            Assert.NotEqual(TradeState.Closed, closed);
            Assert.NotEqual(TradeState.Rejected, closed);
            // An administrator's cancel of a quote is still Cancelled.
            Assert.Equal(TradeState.Cancelled, PurchaseFlow.StateOf(Ended(ProcessStatus.Cancelled, PurchaseFlow.SaveQuote), OrderFill.Nothing));
            // Saved again, it waits at Quote: a quote.
            Assert.Equal(TradeState.Quote, PurchaseFlow.StateOf(Running(PurchaseFlow.QuoteStep, PurchaseFlow.SaveQuote), OrderFill.Nothing));
        }

        // ---- Reasons ------------------------------------------------------------------------------

        [Fact]
        public void Sending_back_and_rejecting_need_a_reason_approving_does_not()
        {
            Assert.True(PurchaseFlow.NeedsReason(PurchaseFlow.SendBack));
            Assert.True(PurchaseFlow.NeedsReason(PurchaseFlow.Reject));
            Assert.False(PurchaseFlow.NeedsReason(PurchaseFlow.Approve));
            Assert.False(PurchaseFlow.NeedsReason(null));
        }

        [Fact]
        public void Closing_a_quote_needs_a_reason_saving_it_does_not()
        {
            Assert.True(PurchaseFlow.NeedsReason(PurchaseFlow.CloseQuote));
            Assert.False(PurchaseFlow.NeedsReason(PurchaseFlow.SaveQuote));
            Assert.False(PurchaseFlow.NeedsReason(PurchaseFlow.MakeItAnOrder));
        }

        // ---- Approve checks again -----------------------------------------------------------------

        [Fact]
        public void Approve_refuses_a_supplier_no_longer_in_use_and_says_what_to_do()
        {
            Assert.Null(StillInUse.PartyProblem(new Company { Name = "Larkspur Wood Supplies", IsSupplier = true }, OrderParty.Supplier));
            const string Advice = "send the order back to choose another one, or reject it.";
            Assert.Equal($"Larkspur Wood Supplies is no longer a supplier in use: {Advice}",
                StillInUse.PartyProblem(new Company { Name = "Larkspur Wood Supplies", IsSupplier = true, IsDeleted = true }, OrderParty.Supplier));
            Assert.Equal($"Harborview Hotels Group is no longer a supplier in use: {Advice}",
                StillInUse.PartyProblem(new Company { Name = "Harborview Hotels Group", IsCustomer = true }, OrderParty.Supplier));
            Assert.Equal($"The supplier is no longer a supplier in use: {Advice}", StillInUse.PartyProblem((Company?)null, OrderParty.Supplier));
            Assert.Equal("TP-140 is removed from use: send the order back to take it off, or reject it.", StillInUse.ItemProblem("TP-140"));
        }

        [Fact]
        public void Closing_needs_a_reason_only_while_something_is_still_to_come()
        {
            Assert.True(OrderFlow.ClosingNeedsReason([(16m, 10m), (0m, 0m)]));   // 6 of the oak tops are still to come
            Assert.True(OrderFlow.ClosingNeedsReason([(12m, 0m)]));             // nothing of it came now
            Assert.False(OrderFlow.ClosingNeedsReason([(16m, 16m), (0m, 0m)])); // the rest came now
            Assert.False(OrderFlow.ClosingNeedsReason([(16m, 18m)]));           // more than remained: taken, no reason
            Assert.False(OrderFlow.ClosingNeedsReason([]));
        }

        // ---- The Purchase report's Find row --------------------------------------------------------

        [Fact]
        public void Not_closed_is_the_default_and_shows_every_running_purchase()
        {
            foreach (var show in new string?[] { null, "", "Not closed", "not closed", "something else" })
            {
                Assert.True(PurchaseFind.Shows(show, TradeState.Quote));
                Assert.True(PurchaseFind.Shows(show, TradeState.ReceivedInPart));
                Assert.False(PurchaseFind.Shows(show, TradeState.Closed));
                Assert.False(PurchaseFind.Shows(show, TradeState.Rejected));
                Assert.False(PurchaseFind.Shows(show, TradeState.QuoteClosed));
                Assert.False(PurchaseFind.Shows(show, TradeState.Cancelled));
            }
        }

        [Fact]
        public void Show_picks_one_state_quote_takes_the_sent_back_ones_and_all_takes_every_one()
        {
            Assert.True(PurchaseFind.Shows("Quote", TradeState.SentBack));
            Assert.False(PurchaseFind.Shows("Quote", TradeState.WaitingForApproval));
            Assert.True(PurchaseFind.Shows("Waiting for approval", TradeState.WaitingForApproval));
            Assert.True(PurchaseFind.Shows("Ordered", TradeState.Ordered));
            Assert.False(PurchaseFind.Shows("Ordered", TradeState.ReceivedInPart));
            Assert.True(PurchaseFind.Shows("Rejected", TradeState.Rejected));
            Assert.False(PurchaseFind.Shows("Closed", TradeState.Rejected));
            Assert.True(PurchaseFind.Shows("All", TradeState.Cancelled));
            // An administrator's cancel is found by its own word.
            Assert.True(PurchaseFind.Shows("Cancelled", TradeState.Cancelled));
            Assert.False(PurchaseFind.Shows("Cancelled", TradeState.Rejected));
            Assert.False(PurchaseFind.Shows("Rejected", TradeState.Cancelled));
            Assert.Equal(["Not closed", "Quote", "Waiting for approval", "Ordered", "Received in part", "Closed", "Rejected", "Quote closed", "Cancelled", "All"], PurchaseFind.ShowChoices);
        }

        [Fact]
        public void A_closed_quote_is_found_by_its_own_word_and_sorts_with_the_ended_ones()
        {
            Assert.True(PurchaseFind.Shows("Quote closed", TradeState.QuoteClosed));
            Assert.True(PurchaseFind.Shows("quote closed", TradeState.QuoteClosed));
            Assert.False(PurchaseFind.Shows("Quote", TradeState.QuoteClosed));
            Assert.False(PurchaseFind.Shows("Closed", TradeState.QuoteClosed));
            Assert.False(PurchaseFind.Shows("Rejected", TradeState.QuoteClosed));
            Assert.False(PurchaseFind.Shows("Quote closed", TradeState.Closed));
            Assert.True(PurchaseFind.Shows("All", TradeState.QuoteClosed));
            Assert.True(PurchaseFind.IsEnded(TradeState.QuoteClosed));
            Assert.False(PurchaseFind.IsEnded(TradeState.Quote));
        }

        [Fact]
        public void A_period_counts_the_company_s_days_as_stored_moments()
        {
            var plusThree = new CompanyClock(TimeZoneInfo.CreateCustomTimeZone("Test +03", TimeSpan.FromHours(3), "Test +03", "Test +03"));
            // 22:30 UTC on 24 November is already 25 November for the company: the last 30 days start on its 26 October,
            // at its midnight - 21:00 UTC the day before.
            var now = new DateTime(2026, 11, 24, 22, 30, 0, DateTimeKind.Utc);
            Assert.Equal(((DateTime?)new DateTime(2026, 10, 25, 21, 0, 0), (DateTime?)null), ReportPeriod.Bounds("Last 30 days", plusThree, now, null, null));
            // Custom: from the company's From to the end of its To.
            Assert.Equal(((DateTime?)new DateTime(2026, 10, 31, 21, 0, 0), (DateTime?)new DateTime(2026, 11, 20, 21, 0, 0)),
                ReportPeriod.Bounds("Custom", plusThree, now, new DateTime(2026, 11, 1), new DateTime(2026, 11, 20)));
            Assert.Equal(((DateTime?)null, (DateTime?)null), ReportPeriod.Bounds("All time", plusThree, now, new DateTime(2026, 11, 1), null));
            // On UTC the stored moments are the days themselves.
            Assert.Equal(((DateTime?)new DateTime(2026, 1, 1), (DateTime?)null), ReportPeriod.Bounds("This year", new CompanyClock(TimeZoneInfo.Utc), now, null, null));
        }

        [Fact]
        public void A_period_is_a_range_of_start_days()
        {
            static (DateTime? From, DateTime? To) Days(DateTime? from, DateTime? to) => (from, to);
            Assert.Equal(Days(Today.AddDays(-30), null), ReportPeriod.Days("Last 30 days", Today, null, null));
            Assert.Equal(Days(new DateTime(2026, 8, 25), null), ReportPeriod.Days("Last 3 months", Today, null, null));
            Assert.Equal(Days(new DateTime(2026, 1, 1), null), ReportPeriod.Days("This year", Today, null, null));
            Assert.Equal(Days(null, null), ReportPeriod.Days("All time", Today, null, null));
            Assert.Equal(Days(null, null), ReportPeriod.Days(null, Today, new DateTime(2026, 1, 1), null));
            // Custom: From and To, both days in (To's day ends at the next midnight).
            Assert.Equal(Days(new DateTime(2026, 11, 1), new DateTime(2026, 11, 21)),
                ReportPeriod.Days("Custom", Today, new DateTime(2026, 11, 1, 15, 0, 0), new DateTime(2026, 11, 20)));
        }

        [Fact]
        public void From_and_to_are_asked_only_for_a_custom_period()
        {
            Assert.True(ReportPeriod.IsCustom("Custom"));
            Assert.True(ReportPeriod.IsCustom(" custom "));
            Assert.False(ReportPeriod.IsCustom("Last 3 months"));
            Assert.False(ReportPeriod.IsCustom(null));
            Assert.Equal(["Last 30 days", "Last 3 months", "This year", "All time", "Custom"], ReportPeriod.Choices);
        }

        // ---- Prices -------------------------------------------------------------------------------

        [Fact]
        public void A_valid_price_is_quiet_until_its_last_week_and_an_expired_one_says_so()
        {
            Assert.Equal("15 Jan 2027", PricesProcess.Validity(new DateTime(2027, 1, 15), Today));
            Assert.Equal("No end", PricesProcess.Validity(null, Today));
            Assert.Equal(new CellState("Ends in 4 days", StateTone.Warning, "29 Nov 2026"), PricesProcess.Validity(new DateTime(2026, 11, 29), Today));
            Assert.Equal(new CellState("Ends in 7 days", StateTone.Warning, "2 Dec 2026"), PricesProcess.Validity(new DateTime(2026, 12, 2), Today));
            Assert.Equal("3 Dec 2026", PricesProcess.Validity(new DateTime(2026, 12, 3), Today));
            Assert.Equal(new CellState("Ends today", StateTone.Warning, "25 Nov 2026"), PricesProcess.Validity(Today, Today));
            Assert.Equal(new CellState("Expired", StateTone.Stopped, "24 Nov 2026"), PricesProcess.Validity(Today.AddDays(-1), Today));
        }

        [Fact]
        public void A_price_s_last_day_is_counted_from_the_company_s_today()
        {
            var plusThree = new CompanyClock(TimeZoneInfo.CreateCustomTimeZone("Test +03", TimeSpan.FromHours(3), "Test +03", "Test +03"));
            var now = new DateTime(2026, 11, 24, 22, 30, 0, DateTimeKind.Utc); // 25 November for the company
            var today = plusThree.Today(now);
            Assert.Equal(new CellState("Ends in 4 days", StateTone.Warning, "29 Nov 2026"), PricesProcess.Validity(new DateTime(2026, 11, 29), today));
            Assert.Equal(new CellState("Expired", StateTone.Stopped, "24 Nov 2026"), PricesProcess.Validity(new DateTime(2026, 11, 24), today));
            // Buy takes a price on the same day: one ending on the company's yesterday is no longer valid.
            var lastDayYesterday = new SupplierPrice { UnitPrice = 10m, ValidUntil = new DateTime(2026, 11, 24) };
            Assert.False(SupplierPrices.IsValid(lastDayYesterday, today));
            Assert.Null(SupplierPrices.Best([lastDayYesterday], 1, today));
        }

        [Fact]
        public void A_price_reads_with_its_currency_s_decimals()
        {
            var dollars = new Currency { Code = "USD", Decimals = 2 };
            Assert.Equal("Lift motor 24 V · Northgate Drives · USD 96.00", QuoteNoteProcess.QuoteText("Lift motor 24 V", "Northgate Drives", dollars, 96m));
            Assert.Equal("M8 bolt · Meridian Fasteners · USD 0.0450", QuoteNoteProcess.QuoteText("M8 bolt", "Meridian Fasteners", dollars, 0.045m));
        }

        // ---- Reorder suggestions ------------------------------------------------------------------

        [Fact]
        public void A_suggestion_says_when_the_least_order_raised_it_and_nothing_when_none_is_suggested()
        {
            Assert.Equal("12 (min. order)", ReorderProcess.SuggestedText(12, 10, Pieces));
            Assert.Equal("10", ReorderProcess.SuggestedText(10, 10, Pieces));
            Assert.Equal("25.000 (min. order)", ReorderProcess.SuggestedText(25, 20, Kilograms));
            Assert.Equal("—", ReorderProcess.SuggestedText(null, 10, Pieces));
            Assert.Equal("—", ReorderProcess.SuggestedText(null, null, Pieces));
        }

        [Fact]
        public void What_is_on_order_names_its_purchases()
        {
            Assert.Equal("16 (No. 1045)", ReorderProcess.OnOrderText(16, [1045], Pieces));
            Assert.Equal("12.000 (No. 1045, 1052)", ReorderProcess.OnOrderText(12, [1045, 1052], Kilograms));
            Assert.Equal("0", ReorderProcess.OnOrderText(0, [], Pieces));
            Assert.Equal("21 days", ReorderProcess.LeadTimeText(21));
            Assert.Equal("1 day", ReorderProcess.LeadTimeText(1));
            Assert.Equal("—", ReorderProcess.LeadTimeText(null));
        }

        // ---- Receiving ----------------------------------------------------------------------------

        [Fact]
        public void The_lots_a_receipt_gave_read_short()
        {
            Assert.Null(PurchaseLines.LotText([]));
            Assert.Equal("TP-0000012", PurchaseLines.LotText(["TP-0000012"]));
            Assert.Equal("SD-0004127, SD-0004128", PurchaseLines.LotText(["SD-0004127", "SD-0004128"]));
            Assert.Equal("TP-0000001 – TP-0000024 (24)", PurchaseLines.LotText(Enumerable.Range(1, 24).Select(n => $"TP-{n:D7}").ToList()));
        }
    }
}
