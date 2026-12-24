using System.Globalization;

namespace App.Processes.Inventory
{
    /// <summary>
    /// One line of a purchase or a sale: quantity, unit price, discount % (empty: none) and its tax (empty: none) - the rate is
    /// the tax's own (<see cref="TaxRate.Percentage"/>), its name what a page shows (<see cref="TaxRate.Name"/>).
    /// </summary>
    public sealed record DocumentLine(decimal Quantity, decimal UnitPrice, decimal? DiscountPercent = null, TaxRate? Tax = null);

    /// <summary>
    /// A line's amounts, each rounded to the currency's decimals: Gross = quantity x unit price, Discount = the part of it the
    /// discount takes (0 or more), Net = Gross - Discount (the line's "Amount"), Tax = its tax's rate of Net.
    /// </summary>
    public sealed record LineAmounts(decimal Gross, decimal Discount, decimal Net, decimal Tax);

    /// <summary>
    /// A document's totals under its lines (never stored, worked out as the lines are typed): Lines (the gross amounts added
    /// up), Discount (signed: 0 or less, so Lines + Discount = Net), Net, Tax, Total = Net + Tax.
    /// </summary>
    public sealed record DocumentTotals(decimal Lines, decimal Discount, decimal Net, decimal Tax, decimal Total);

    /// <summary>
    /// Money, the one place (user decision 2026-10-26: no exchange rates, each document in its own currency): an amount has its
    /// currency's decimals (<see cref="Currency.Decimals"/>), rounded half away from zero; a document's line amounts and totals
    /// are worked out here, each line rounded first so the numbers on a page add up (the totals are the rounded lines added
    /// up); a unit price keeps up to 4 decimals, beyond the currency's (a screw at 0.0125). Words: thousands with a comma and
    /// a point ("3,287.00"), the currency's code before an amount that stands alone ("USD 3,287.00").
    /// </summary>
    public static class Money
    {
        /// <summary>An amount rounded to so many decimals (half away from zero).</summary>
        public static decimal Round(decimal amount, int decimals) => decimal.Round(amount, decimals, MidpointRounding.AwayFromZero);

        /// <summary>An amount rounded to its currency's decimals.</summary>
        public static decimal Round(decimal amount, Currency currency) => Round(amount, currency.Decimals);

        /// <summary>An amount in words with its currency's decimals ("3,287.00"; JPY "3,287").</summary>
        public static string Text(decimal amount, Currency currency) =>
            Round(amount, currency).ToString("N" + currency.Decimals, CultureInfo.InvariantCulture);

        /// <summary>An amount in words with its currency's code before it ("USD 3,287.00"): a total, a report's amount.</summary>
        public static string WithCode(decimal amount, Currency currency) => currency.Code + " " + Text(amount, currency);

        /// <summary>The decimals a unit price keeps (its columns are DECIMAL(18,4)).</summary>
        public const int PriceDecimals = 4;

        /// <summary>
        /// A unit price in words, as the design's "Numbers" says (mockups.html: "2 decimals; up to 4 only when the price has
        /// them" - "86.50 · 0.0450"): the currency's decimals when the price has no more ("86.50", not "86.5000"), else the 4 a
        /// price keeps ("0.0125", "0.0450").
        /// </summary>
        public static string PriceText(decimal price, Currency currency) =>
            price.ToString("N" + (ItemLines.Shown(price).Scale <= currency.Decimals ? currency.Decimals : Math.Max(currency.Decimals, PriceDecimals)),
                CultureInfo.InvariantCulture);

        /// <summary>A line's amounts, rounded to so many decimals (the currency's); its tax is its net x the tax's rate, rounded per line.</summary>
        public static LineAmounts Line(DocumentLine line, int decimals)
        {
            var gross = Round(line.Quantity * line.UnitPrice, decimals);
            var discount = Round(gross * (line.DiscountPercent ?? 0) / 100m, decimals);
            var net = gross - discount;
            return new LineAmounts(gross, discount, net, Round(net * (line.Tax?.Percentage ?? 0) / 100m, decimals));
        }

        /// <summary>A line's amounts in its document's currency.</summary>
        public static LineAmounts Line(DocumentLine line, Currency currency) => Line(line, currency.Decimals);

        /// <summary>A document's totals: its lines' rounded amounts added up.</summary>
        public static DocumentTotals Totals(IEnumerable<DocumentLine> lines, int decimals)
        {
            var amounts = lines.Select(l => Line(l, decimals)).ToList();
            var net = amounts.Sum(a => a.Net);
            var tax = amounts.Sum(a => a.Tax);
            return new DocumentTotals(amounts.Sum(a => a.Gross), -amounts.Sum(a => a.Discount), net, tax, net + tax);
        }

        /// <summary>A document's totals in its currency.</summary>
        public static DocumentTotals Totals(IEnumerable<DocumentLine> lines, Currency currency) => Totals(lines, currency.Decimals);
    }
}
