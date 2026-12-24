using App.Processes.Companies;
using App.Processes.CompanyCard;
using App.Processes.Inventory;
using App.Processes.Sale;
using App.Processes.SalesReport;
using App.Sdk;

namespace App.Tests.Features.Trade
{
    /// <summary>
    /// The Sales area's rules (EXPERIENCE.md "Sale", "Sales report", "Companies", "Company", "Decided"; DESIGN.md's states),
    /// read from the design, on the rule classes the pages and the steps share (no database):
    /// - where a sale is: a quote (with its last day) until it is sent, Sent back after the approver sent it back, Waiting for
    ///   approval, Ordered until something went, Delivered in part, Closed, Rejected (its last action), Quote closed (its Close
    ///   quote: no order came of it), Cancelled;
    /// - Send back, Reject and Close quote need a reason; Deliver and close needs one only while something is still to go;
    ///   delivering more than remains is a warning, never a refusal; a line the shelf cannot cover says "Short N" and stops
    ///   nothing; Approve checks again that the customer is still a customer in use;
    /// - the Sales report's Show (Quote closed and Cancelled among them) and Period (Custom alone asks From and To), the Companies list's
    ///   Show, Search and kinds - our own company is "Our company", never "Supplier";
    /// - the Company page: one main contact among those still there; a person a document points to is marked as left, never
    ///   taken off; an address that changed is a new address row (the old link goes, the old row stays); the first address of
    ///   a kind is its default; the closed sections read their values back.
    /// </summary>
    public sealed class SalesTests
    {
        private static readonly DateTime Today = new(2026, 11, 25);
        private static readonly UnitOfMeasure Pieces = new() { Code = "pcs", Decimals = 0 };
        private static readonly UnitOfMeasure Kilograms = new() { Code = "kg", Decimals = 3 };

        // A sale as WhereItIs reads it: its status, the step it waits on (none: it ended), its last action.
        private static ProcessPlace Place(string status, Guid? waitingAt = null, Guid? lastAction = null)
        {
            IReadOnlyList<WaitingStep> waiting = waitingAt is Guid step
                ? new[] { new WaitingStep(Guid.Empty, Guid.NewGuid(), step, "Step", Today, Array.Empty<PersonInfo>(), null) }
                : Array.Empty<WaitingStep>();
            return new ProcessPlace(Guid.Empty, 1048, status, waiting, null, lastAction, null);
        }

        // ---- Where a sale is ----------------------------------------------------------------------

        [Fact]
        public void A_sale_is_a_quote_until_it_is_sent_with_its_last_day_when_it_has_one()
        {
            Assert.Equal(TradeState.Quote, SaleFlow.StateOf(Place(ProcessStatus.Running, SaleFlow.QuoteStep), OrderFill.Nothing, null));
            var until = SaleFlow.StateOf(Place(ProcessStatus.Running, SaleFlow.QuoteStep, SaleFlow.SaveQuote), OrderFill.Nothing, new DateTime(2026, 12, 8));
            Assert.Equal("Quote, valid until 8 Dec 2026", until.Text);
            Assert.Equal(StateTone.Draft, until.Tone);
            // Made an order but not sent yet: nothing is ordered.
            Assert.Equal(TradeState.Quote, SaleFlow.StateOf(Place(ProcessStatus.Running, SaleFlow.OrderStep, SaleFlow.MakeItAnOrder), OrderFill.Nothing, null));
        }

        [Fact]
        public void An_order_sent_back_waits_for_its_seller_and_a_sent_one_for_approval()
        {
            Assert.Equal(TradeState.SentBack, SaleFlow.StateOf(Place(ProcessStatus.Running, SaleFlow.OrderStep, SaleFlow.SendBack), OrderFill.Nothing, null));
            Assert.Equal(TradeState.WaitingForApproval, SaleFlow.StateOf(Place(ProcessStatus.Running, SaleFlow.ApproveStep, SaleFlow.SendForApproval), OrderFill.Nothing, null));
        }

        [Fact]
        public void An_approved_sale_is_ordered_until_something_went_then_delivered_in_part()
        {
            Assert.Equal(TradeState.Ordered, SaleFlow.StateOf(Place(ProcessStatus.Running, SaleFlow.DeliverStep, SaleFlow.Approve), OrderFill.Nothing, null));
            Assert.Equal(TradeState.DeliveredInPart, SaleFlow.StateOf(Place(ProcessStatus.Running, SaleFlow.DeliverStep, SaleFlow.DeliverPart), OrderFill.Part, null));
        }

        [Fact]
        public void An_ended_sale_is_rejected_by_its_last_action_else_closed_and_a_cancelled_one_cancelled()
        {
            Assert.Equal(TradeState.Rejected, SaleFlow.StateOf(Place(ProcessStatus.Completed, lastAction: SaleFlow.Reject), OrderFill.Nothing, null));
            Assert.Equal(TradeState.Closed, SaleFlow.StateOf(Place(ProcessStatus.Completed, lastAction: SaleFlow.DeliverAndClose), OrderFill.Part, null));
            Assert.Equal(TradeState.Closed, SaleFlow.StateOf(Place(ProcessStatus.Completed, lastAction: SaleFlow.DeliverPart), OrderFill.All, null));
            Assert.Equal(TradeState.Cancelled, SaleFlow.StateOf(Place(ProcessStatus.Cancelled, lastAction: SaleFlow.Approve), OrderFill.Nothing, null));
        }

        [Fact]
        public void A_quote_the_customer_declined_ends_as_quote_closed_never_closed()
        {
            var closed = SaleFlow.StateOf(Place(ProcessStatus.Completed, lastAction: SaleFlow.CloseQuote), OrderFill.Nothing, new DateTime(2026, 12, 8));
            Assert.Equal(TradeState.QuoteClosed, closed);
            Assert.Equal(StateTone.Stopped, closed.Tone);
            Assert.NotEqual(TradeState.Closed, closed);
            // Saved again, it waits at Quote with its last day.
            Assert.Equal("Quote, valid until 8 Dec 2026",
                SaleFlow.StateOf(Place(ProcessStatus.Running, SaleFlow.QuoteStep, SaleFlow.SaveQuote), OrderFill.Nothing, new DateTime(2026, 12, 8)).Text);
        }

        [Fact]
        public void Approve_refuses_a_customer_no_longer_in_use_and_says_what_to_do()
        {
            Assert.Null(StillInUse.PartyProblem(new Company { Name = "Harborview Hotels Group", IsCustomer = true }, OrderParty.Customer));
            Assert.Equal("Harborview Hotels Group is no longer a customer in use: send the order back to choose another one, or reject it.",
                StillInUse.PartyProblem(new Company { Name = "Harborview Hotels Group", IsCustomer = true, IsDeleted = true }, OrderParty.Customer));
            Assert.Equal("Larkspur Wood Supplies is no longer a customer in use: send the order back to choose another one, or reject it.",
                StillInUse.PartyProblem(new Company { Name = "Larkspur Wood Supplies", IsSupplier = true }, OrderParty.Customer));
            Assert.Equal("The customer is no longer a customer in use: send the order back to choose another one, or reject it.",
                StillInUse.PartyProblem((Company?)null, OrderParty.Customer));
        }

        // ---- Reasons --------------------------------------------------------------------------------

        [Fact]
        public void Sending_back_and_rejecting_need_a_reason_approving_does_not()
        {
            Assert.True(SaleFlow.NeedsReason(SaleFlow.SendBack));
            Assert.True(SaleFlow.NeedsReason(SaleFlow.Reject));
            Assert.True(SaleFlow.NeedsReason(SaleFlow.CloseQuote));
            Assert.False(SaleFlow.NeedsReason(SaleFlow.SaveQuote));
            Assert.False(SaleFlow.NeedsReason(SaleFlow.Approve));
            Assert.False(SaleFlow.NeedsReason(null));
        }

        [Fact]
        public void Deliver_and_close_needs_a_reason_only_while_something_is_still_to_go()
        {
            Assert.True(OrderFlow.ClosingNeedsReason([(6m, 4m)]));
            Assert.False(OrderFlow.ClosingNeedsReason([(6m, 6m), (0m, 0m)]));
            Assert.False(OrderFlow.ClosingNeedsReason([(2m, 5m)])); // more than remains: nothing is left to go
            Assert.False(OrderFlow.ClosingNeedsReason([]));
        }

        [Fact]
        public void The_quote_and_the_order_write_the_sale_from_the_quote_on()
        {
            Assert.True(SaleFlow.WritesTheSale(SaleFlow.SaveQuote));
            Assert.True(SaleFlow.WritesTheSale(SaleFlow.MakeItAnOrder));
            Assert.True(SaleFlow.WritesTheSale(SaleFlow.SendForApproval));
            Assert.False(SaleFlow.WritesTheSale(SaleFlow.Approve));
        }

        // ---- Lines and deliveries ---------------------------------------------------------------------

        [Fact]
        public void A_line_the_shelf_cannot_cover_says_short_and_nothing_else()
        {
            Assert.Equal("Short 2", SaleLines.ShortText(6, 4, Pieces));
            Assert.Null(SaleLines.ShortText(4, 4, Pieces));
            Assert.Null(SaleLines.ShortText(null, 0, Pieces));
            Assert.Equal("Short 0.300", SaleLines.ShortText(0.5m, 0.2m, Kilograms));
        }

        [Fact]
        public void A_delivery_line_says_how_far_it_came_and_what_to_look_at()
        {
            Assert.Equal("Ordered · Short 2", SaleLines.DeliveryState(ordered: 6, done: 0, ready: 4, now: 4, Pieces));
            Assert.Equal("In part", SaleLines.DeliveryState(ordered: 24, done: 12, ready: 34, now: 12, Pieces));
            Assert.Equal("Delivered", SaleLines.DeliveryState(ordered: 30, done: 30, ready: 0, now: null, Pieces));
            Assert.Equal("In part · 3 more than ordered", SaleLines.DeliveryState(ordered: 10, done: 8, ready: 50, now: 5, Pieces));
        }

        [Fact]
        public void Delivering_more_than_ordered_is_a_warning_not_a_refusal()
        {
            Assert.Equal(3m, SaleLines.Over(ordered: 10, done: 8, now: 5));
            Assert.Null(SaleLines.Over(ordered: 10, done: 8, now: 2));
            Assert.Null(SaleLines.Over(ordered: 10, done: 8, now: null));
            Assert.True(SaleLines.NeedsALook(ordered: 10, done: 8, ready: 50, now: 5));
            Assert.True(SaleLines.NeedsALook(ordered: 6, done: 0, ready: 4, now: 4));
            Assert.False(SaleLines.NeedsALook(ordered: 24, done: 12, ready: 34, now: 12));
            Assert.False(SaleLines.NeedsALook(ordered: 30, done: 30, ready: 0, now: null));
        }

        [Fact]
        public void Serial_numbers_are_read_as_a_scanner_or_a_person_types_them()
        {
            Assert.Equal(["SD0004127", "SD0004128", "SD0004131", "SD0004133"], SaleLines.Serials("SD0004127, SD0004128;SD0004131\nSD0004133 "));
            Assert.Empty(SaleLines.Serials(null));
            Assert.Empty(SaleLines.Serials("  ,; "));
        }

        // ---- Sales report -------------------------------------------------------------------------

        [Fact]
        public void Show_picks_sales_by_where_they_are_not_closed_by_default()
        {
            Assert.True(SalesFind.Shows(null, TradeState.Quote));
            Assert.True(SalesFind.Shows("Not closed", TradeState.DeliveredInPart));
            Assert.False(SalesFind.Shows("Not closed", TradeState.Closed));
            Assert.False(SalesFind.Shows("something else", TradeState.Rejected));
            Assert.True(SalesFind.Shows("Quote", TradeState.QuoteUntil(Today)));
            Assert.True(SalesFind.Shows("quote", TradeState.SentBack));
            Assert.False(SalesFind.Shows("Quote", TradeState.Ordered));
            Assert.True(SalesFind.Shows("Waiting for approval", TradeState.WaitingForApproval));
            Assert.True(SalesFind.Shows("Delivered in part", TradeState.DeliveredInPart));
            Assert.True(SalesFind.Shows("Rejected", TradeState.Rejected));
            Assert.True(SalesFind.Shows("All", TradeState.Cancelled));
            Assert.True(SalesFind.Shows("Quote closed", TradeState.QuoteClosed));
            Assert.False(SalesFind.Shows("Not closed", TradeState.QuoteClosed));
            Assert.False(SalesFind.Shows("Quote", TradeState.QuoteClosed));
            Assert.False(SalesFind.Shows("Closed", TradeState.QuoteClosed));
            Assert.True(SalesFind.IsEnded(TradeState.QuoteClosed));
            // An administrator's cancel is found by its own word.
            Assert.True(SalesFind.Shows("Cancelled", TradeState.Cancelled));
            Assert.False(SalesFind.Shows("Cancelled", TradeState.Rejected));
            Assert.False(SalesFind.Shows("Not closed", TradeState.Cancelled));
            Assert.Equal(["Not closed", "Quote", "Waiting for approval", "Ordered", "Delivered in part", "Closed", "Rejected", "Quote closed", "Cancelled", "All"], SalesFind.ShowChoices);
        }

        [Fact]
        public void Period_is_one_choice_and_only_custom_asks_its_days()
        {
            Assert.Equal(((DateTime?)Today.AddDays(-30), (DateTime?)null), ReportPeriod.Days("Last 30 days", Today, null, null));
            Assert.Equal(((DateTime?)Today.AddMonths(-3), (DateTime?)null), ReportPeriod.Days("Last 3 months", Today, null, null));
            Assert.Equal(((DateTime?)new DateTime(2026, 1, 1), (DateTime?)null), ReportPeriod.Days("This year", Today, null, null));
            Assert.Equal(((DateTime?)new DateTime(2026, 11, 1), (DateTime?)new DateTime(2026, 11, 11)),
                ReportPeriod.Days("Custom", Today, new DateTime(2026, 11, 1), new DateTime(2026, 11, 10)));
            Assert.Equal(((DateTime?)null, (DateTime?)null), ReportPeriod.Days("All time", Today, new DateTime(2026, 11, 1), null));
            Assert.Equal(((DateTime?)null, (DateTime?)null), ReportPeriod.Days(null, Today, null, null));
            Assert.True(ReportPeriod.IsCustom(" custom "));
            Assert.False(ReportPeriod.IsCustom("Last 3 months"));
        }

        // ---- Companies ----------------------------------------------------------------------------

        [Fact]
        public void Companies_shows_those_in_use_by_kind_or_the_removed_ones()
        {
            Assert.True(CompaniesFind.Shows(null, isDeleted: false, isCustomer: false, isSupplier: false)); // our own company
            Assert.True(CompaniesFind.Shows("Customers", false, true, false));
            Assert.False(CompaniesFind.Shows("Customers", false, false, true));
            Assert.True(CompaniesFind.Shows("Suppliers", false, true, true));
            Assert.False(CompaniesFind.Shows("Customers and suppliers", true, true, false));
            Assert.True(CompaniesFind.Shows("Removed from use", true, true, false));
            Assert.False(CompaniesFind.Shows("Removed from use", false, true, false));
        }

        [Fact]
        public void Search_finds_a_code_name_phone_or_email()
        {
            Assert.True(CompaniesFind.Matches("", "KOI", "Kestrel Office Interiors", null, null));
            Assert.True(CompaniesFind.Matches("kest", "KOI", "Kestrel Office Interiors", null, null));
            Assert.True(CompaniesFind.Matches("0388", "KOI", "Kestrel Office Interiors", "+44 113 496 0388", null));
            Assert.True(CompaniesFind.Matches("kestrel@", "KOI", "Kestrel Office Interiors", null, "kestrel@example.com"));
            Assert.False(CompaniesFind.Matches("larkspur", "KOI", "Kestrel Office Interiors", "+44 113 496 0388", "kestrel@example.com"));
        }

        [Fact]
        public void Our_own_company_is_shown_as_what_it_is()
        {
            Assert.Equal("Our company", CompaniesFind.KindOf(isOwnCompany: true, isCustomer: false, isSupplier: false));
            Assert.Equal("Our company, supplier", CompaniesFind.KindOf(true, false, true));
            Assert.Equal("Customer, supplier", CompaniesFind.KindOf(false, true, true));
            Assert.Equal("Supplier", CompaniesFind.KindOf(false, false, true));
        }

        // ---- Company: people ------------------------------------------------------------------------

        private static CompanyCardFormData.ContactsRow Person(string? name, bool main = false, bool left = false, string? title = null) =>
            new() { Name = name, Title = title, IsMain = main, HasLeft = left };

        [Fact]
        public void A_name_splits_at_its_last_space()
        {
            Assert.Equal(("Laura", "Chen"), CompanyCardRules.SplitName("Laura Chen"));
            Assert.Equal(("Mary Ann", "Smith"), CompanyCardRules.SplitName(" Mary  Ann Smith "));
            Assert.Equal(((string?)null, "Cher"), CompanyCardRules.SplitName("Cher"));
        }

        [Fact]
        public void One_main_contact_among_those_still_there_and_one_who_left_is_not_it()
        {
            var (people, problem) = CompanyCardRules.ReadContacts([Person("Laura Chen", main: true), Person(null), Person("James Okafor"), Person("Sofia Lind", left: true)]);
            Assert.Null(problem);
            Assert.Equal(["Laura Chen", "James Okafor", "Sofia Lind"], people.Select(p => p.Name));
            Assert.Equal([1, 3, 4], people.Select(p => p.Row));
            Assert.Equal("Contacts: only one person can be the main contact.",
                CompanyCardRules.ReadContacts([Person("Laura Chen", main: true), Person("James Okafor", main: true)]).Problem);
            Assert.Contains("cannot be the main contact", CompanyCardRules.ReadContacts([Person("Sofia Lind", main: true, left: true)]).Problem);
            Assert.Contains("already on row 1", CompanyCardRules.ReadContacts([Person("Laura Chen"), Person("laura chen")]).Problem);
            Assert.Contains("give the person's name", CompanyCardRules.ReadContacts([Person(null, title: "Buyer")]).Problem);
        }

        [Fact]
        public void A_person_a_document_points_to_is_marked_as_left_never_taken_off()
        {
            var used = new ContactLink(Guid.NewGuid(), Guid.NewGuid(), "Sofia Lind", false, null, IsUsed: true);
            var unused = new ContactLink(Guid.NewGuid(), Guid.NewGuid(), "Old Name", false, null, IsUsed: false);
            var kept = new ContactLink(Guid.NewGuid(), Guid.NewGuid(), "Laura Chen", true, null, IsUsed: true);
            var (wanted, _) = CompanyCardRules.ReadContacts([Person("laura chen", main: true), Person("James Okafor")]);
            var plan = CompanyCardRules.PlanContacts([used, unused, kept], wanted);
            Assert.Equal(kept, Assert.Single(plan.Keep).Link);
            Assert.Equal("James Okafor", Assert.Single(plan.Add).Name);
            Assert.Equal(used, Assert.Single(plan.Leave));
            Assert.Equal(unused, Assert.Single(plan.Remove));
        }

        // ---- Company: addresses ---------------------------------------------------------------------

        private static readonly Guid Britain = Guid.NewGuid();

        private static Guid? CountryOf(string text) => text.Equals("GB", StringComparison.OrdinalIgnoreCase) ? Britain : null;

        private static CompanyCardFormData.AddressesRow Address(string? kind, string? street, string? country = "GB", string? city = "Bristol") =>
            new() { Kind = kind, Street = street, City = city, Country = country };

        [Fact]
        public void An_address_has_a_kind_a_street_and_a_country()
        {
            var (addresses, problem) = CompanyCardRules.ReadAddresses([Address("billing", "18 Harbour Road"), Address(null, null, null, null)], CountryOf);
            Assert.Null(problem);
            Assert.Equal(CompanyAddressKind.Billing, Assert.Single(addresses).Kind);
            Assert.Contains("Billing, Shipping or Other", CompanyCardRules.ReadAddresses([Address("Head office", "18 Harbour Road")], CountryOf).Problem);
            Assert.Contains("give the street", CompanyCardRules.ReadAddresses([Address("Shipping", " ")], CountryOf).Problem);
            Assert.Contains("choose the country", CompanyCardRules.ReadAddresses([Address("Shipping", "2 Wharf Lane", country: null)], CountryOf).Problem);
            Assert.Contains("no country \"Atlantis\"", CompanyCardRules.ReadAddresses([Address("Shipping", "2 Wharf Lane", country: "Atlantis")], CountryOf).Problem);
            Assert.Contains("already on row 1", CompanyCardRules.ReadAddresses([Address("Other", "2 Wharf Lane"), Address("other", "2 wharf lane")], CountryOf).Problem);
        }

        [Fact]
        public void A_changed_address_is_a_new_address_row_and_the_first_of_a_kind_is_its_default()
        {
            AddressLink Saved(CompanyAddressKind kind, string street, bool isDefault) =>
                new(Guid.NewGuid(), Guid.NewGuid(), kind, isDefault, street, "Bristol", null, null, Britain);
            var billing = Saved(CompanyAddressKind.Billing, "18 Harbour Road", true);
            var shipping = Saved(CompanyAddressKind.Shipping, "2 Wharf Lane", true);
            var (wanted, _) = CompanyCardRules.ReadAddresses([Address("Billing", "18 harbour road"), Address("Shipping", "4 Wharf Lane")], CountryOf);
            var plan = CompanyCardRules.PlanAddresses([billing, shipping], wanted);
            Assert.Equal((billing, true), Assert.Single(plan.Keep));
            Assert.Equal(shipping.LinkId, Assert.Single(plan.Remove)); // its row stays: the documents that have it keep it
            var (added, isDefault) = Assert.Single(plan.Add);
            Assert.Equal("4 Wharf Lane", added.Street);
            Assert.True(isDefault);

            // A new first shipping address becomes the default; the old one stays, no longer the default.
            var (reordered, _) = CompanyCardRules.ReadAddresses([Address("Shipping", "9 Dock Road"), Address("Shipping", "2 Wharf Lane")], CountryOf);
            var second = CompanyCardRules.PlanAddresses([shipping], reordered);
            Assert.Equal((shipping, false), Assert.Single(second.Keep));
            Assert.True(Assert.Single(second.Add).IsDefault);
        }

        // ---- Company: closed sections -------------------------------------------------------------

        [Fact]
        public void The_closed_sections_read_their_values_back()
        {
            Assert.Equal("3 · Laura Chen is the main contact",
                CompanyCardProcess.ContactsSummary([Person("Laura Chen", main: true), Person("James Okafor"), Person("Sofia Lind", left: true)]));
            Assert.Equal("None", CompanyCardProcess.ContactsSummary([]));
            Assert.Equal("Billing 18 Harbour Road, Bristol BS1 4QA · Shipping 2 Wharf Lane, Bristol BS1 6RT",
                CompanyCardProcess.AddressesSummary([
                    new() { Kind = "Shipping", Street = "2 Wharf Lane", City = "Bristol", PostalCode = "BS1 6RT", Country = "GB" },
                    new() { Kind = "Billing", Street = "18 Harbour Road", City = "Bristol", PostalCode = "BS1 4QA", Country = "GB" }
                ]));
            Assert.Equal("45 days · Trade partners price list",
                CompanyCardProcess.TermsSummary(new CompanyCardFormData { PaymentDays = 45, PriceList = new Reference(Guid.NewGuid(), "Trade partners") }));
            Assert.Equal("Tax no. GB 482 1173 09 · Bristol tax office · part of Harborview Holdings",
                CompanyCardProcess.RegistrationSummary(new CompanyCardFormData
                {
                    TaxNumber = "GB 482 1173 09", TaxOffice = "Bristol", ParentCompany = new Reference(Guid.NewGuid(), "Harborview Holdings")
                }));
            Assert.Equal("None", CompanyCardProcess.TermsSummary(new CompanyCardFormData()));
        }
    }
}
