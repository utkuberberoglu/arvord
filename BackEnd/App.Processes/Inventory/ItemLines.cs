using System.Globalization;
using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// The item rows of a form's table (an item code and a quantity per row), read the same way by every process of
    /// the package: empty rows are skipped; an unknown code, a missing quantity, a quantity with more decimals than the
    /// item's unit allows or an item on two rows is a <see cref="StockException"/> naming the table and the row.
    /// Also how a quantity is written for people and for the forms - the one place for it: a quantity is in its item's
    /// unit (<see cref="UnitOfMeasure"/>) and has as many decimals as the unit allows (<see cref="UnitOfMeasure.Takes"/>);
    /// a form's quantity field is a Decimal field (decimal?), read with <see cref="Read{TRow}"/> or <see cref="Quantity"/>,
    /// and shown with <see cref="InUnit"/> (a number) or <see cref="Text"/> (words). Money is <see cref="Money"/>.
    /// </summary>
    public static class ItemLines
    {
        /// <summary>The largest quantity a quantity's column holds (DECIMAL(19,6): 13 digits before the point).</summary>
        public const decimal MaxQuantity = 9_999_999_999_999m;

        public static List<(Item Item, decimal Quantity, int Row)> Read<TRow>(StockBook stock, IEnumerable<TRow>? rows,
            Func<TRow, string?> code, Func<TRow, decimal?> quantity, string table, bool zeroAllowed = false)
        {
            var lines = new List<(Item Item, decimal Quantity, int Row)>();
            var number = 0;
            foreach (var row in rows ?? [])
            {
                number++;
                var text = code(row)?.Trim();
                var amount = quantity(row);
                if (string.IsNullOrEmpty(text) && amount is null)
                    continue;
                var item = stock.ItemByCode(text)
                    ?? throw new StockException($"{table}, row {number}: there is no item with the code \"{text}\".");
                var checkedAmount = Checked(stock, item, amount, $"{table}, row {number}", zeroAllowed);
                if (lines.FirstOrDefault(l => l.Item.Id == item.Id) is { Item: not null } same)
                    throw new StockException($"{table}, row {number}: {item.Code} is already on row {same.Row}; put it on one row.");
                lines.Add((item, checkedAmount, number));
            }
            return lines;
        }

        /// <summary>
        /// A quantity of an item given in one field (not a table's row), checked as a table's are: given, more than zero
        /// (or zero when allowed), not too large, with no more decimals than the item's unit allows. The message names the
        /// field ("Quantity: DK-140 is counted in pcs; give a whole number.").
        /// </summary>
        public static decimal Quantity(StockBook stock, Item item, decimal? quantity, string field, bool zeroAllowed = false) =>
            Checked(stock, item, quantity, field, zeroAllowed);

        /// <summary>A quantity or a price as people read it: no trailing zeros ("12", "2.5").</summary>
        public static string Number(decimal value) => value.ToString("0.######", CultureInfo.InvariantCulture);

        /// <summary>A quantity as a page's list shows it: the same number without its trailing zeros (12, not 12.000000).</summary>
        public static decimal Shown(decimal value) => value / 1.0000000000000000000000000000m;

        /// <summary>
        /// The items in use with these codes, by code (case does not matter; a code typed twice is read once, an unknown one is
        /// not in it): what a table's rows are worked out from as they are typed (name, unit, price). Reads only.
        /// </summary>
        public static Dictionary<string, Item> ByCode(IProcessData data, IEnumerable<string?> codes)
        {
            var wanted = codes.Select(c => c?.Trim() ?? "").Where(c => c.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var found = new Dictionary<string, Item>(StringComparer.OrdinalIgnoreCase);
            if (wanted.Count == 0)
                return found;
            foreach (var item in data.Query<Item>().Where(i => !i.IsDeleted && wanted.Contains(i.Code)).ToList())
                found.TryAdd(item.Code, item);
            return found;
        }

        /// <summary>
        /// A quantity as a number with exactly its unit's decimals (31.25 kg: 31.250; 12 pcs: 12) - for a form's Decimal field
        /// or any value that should keep them. A list draws numbers in the product's own format (up to four decimals, no
        /// trailing zeros); where a list must show the unit's decimals, give it <see cref="Text"/>.
        /// </summary>
        public static decimal InUnit(decimal value, UnitOfMeasure unit)
        {
            var rounded = decimal.Round(value, unit.Decimals, MidpointRounding.AwayFromZero);
            return decimal.Parse(rounded.ToString("F" + unit.Decimals, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// A quantity in words as pages show it: as many decimals as its unit has, always, thousands with a comma ("5,200",
        /// "31.250"); with the unit after it when asked ("31.250 kg").
        /// </summary>
        public static string Text(decimal value, UnitOfMeasure unit, bool withUnit = false)
        {
            var text = decimal.Round(value, unit.Decimals, MidpointRounding.AwayFromZero).ToString("N" + unit.Decimals, CultureInfo.InvariantCulture);
            return withUnit ? text + " " + unit.Code : text;
        }

        /// <summary>A difference in words, with its sign always ("+1", "-0.350", "0"): a count's line, a history's movement.</summary>
        public static string Signed(decimal value, UnitOfMeasure unit) => value > 0 ? "+" + Text(value, unit) : Text(value, unit);

        // One quantity's checks, its message after where (a table's row, or a field).
        private static decimal Checked(StockBook stock, Item item, decimal? amount, string where, bool zeroAllowed)
        {
            if (amount is null || amount < 0 || (amount == 0 && !zeroAllowed))
                throw new StockException($"{where}: give a quantity{(zeroAllowed ? "" : " more than zero")}.");
            if (amount > MaxQuantity)
                throw new StockException($"{where}: the quantity is too large.");
            var unit = stock.UnitOf(item);
            if (!unit.Takes(amount.Value))
                throw new StockException($"{where}: {item.Code} is counted in {unit.Code}; give {unit.Allowed()}.");
            return amount.Value;
        }
    }
}
