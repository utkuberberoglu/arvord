namespace App.Application.Features.PageDesigner
{
    /// <summary>
    /// The buttons that start another process, as the page designer writes them (2026-12-05; owner's decision "a change to a row is
    /// a process"): a list's row button - [RowAction] on the list's command, the target's start form filled from the row - and a
    /// page's start button - [StartButton] on the process class, filled from this page's fields. One line each, read by the catalog
    /// as any hand-written one (ProcessCatalog.Button); the designer takes a line out only while it is still this text.
    /// </summary>
    public static partial class DataCode
    {
        /// <summary>A list's row button: [RowAction(typeof(KindCardProcess), "Edit", Fill = "Kind=AbsenceKind")].</summary>
        public static string RowAction(string target, string label, string fill) => Button("RowAction", target, label, fill);

        /// <summary>A page's start button: [StartButton(typeof(KindCardProcess), "New kind card")] - no Fill when it fills nothing.</summary>
        public static string StartButton(string target, string label, string fill) => Button("StartButton", target, label, fill);

        /// <summary>A button's Fill: "Field=From" pairs - the started form's field, then the row's property or this form's field - joined by ";".</summary>
        public static string Fill(IEnumerable<(string Field, string From)> fills) => string.Join(";", fills.Select(f => $"{f.Field}={f.From}"));

        /// <summary>
        /// The property a list's rows get so a row button can choose the row's record in a Dropdown: named after the table (a
        /// table's class has no column of its own name), its text the columns the Dropdown shows a record by, so the Dropdown finds
        /// it - "AbsenceKind = new Reference(r.Id, r.Name)" (row: the query's row).
        /// </summary>
        public static string RowRecord(string table, IReadOnlyList<string> shown, string row) =>
            $"{table} = new Reference({row}.Id, {(shown.Count == 0 ? $"{row}.Id.ToString()" : string.Join(" + \" \" + ", shown.Select(c => $"{row}.{c}")))})";

        private static string Button(string kind, string target, string label, string fill) =>
            $"[{kind}(typeof({target}), \"{label.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"{(fill.Length == 0 ? "" : $", Fill = \"{fill}\"")})]";
    }
}
