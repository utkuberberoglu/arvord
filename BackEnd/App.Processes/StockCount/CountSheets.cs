using System.Reflection;
using System.Text.Json;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.StockCount
{
    /// <summary>One line of a count as it was sent: the item's code, the book it was sent with (null: not known) and what was found (null: not counted).</summary>
    public sealed record CountSheetLine(string ItemCode, decimal? Book, decimal? Counted)
    {
        /// <summary>Counted less the book; null when not counted or the book is not known.</summary>
        public decimal? Difference => Counted is decimal counted && Book is decimal book ? Inventory.StockBook.CountDifference(book, counted) : null;
    }

    /// <summary>
    /// A count as other pages read it (Warehouses, Item history): its process (number, status, when it started, who started it -
    /// the counter), its warehouse (null: the default one; a count made before 2026-11-25 had no warehouse field and counted
    /// the default warehouse) and its lines. A count made before 2026-11-25 had one item and no book (Ready typed, the shelf
    /// set to it on approval): its one line has Book null.
    /// </summary>
    public sealed record CountSheet(Guid InstanceId, long Number, string Status, DateTime StartedAt, Guid InitiatorUserId,
        Guid? WarehouseId, string? WarehouseName, IReadOnlyList<CountSheetLine> Lines)
    {
        public int Counted => Lines.Count(l => l.Counted is not null);
        public int Differ => Lines.Count(l => l.Difference is decimal difference && difference != 0);

        /// <summary>"8 lines, 3 differ" (once approved, "differed").</summary>
        public string LinesText(bool approved) =>
            $"{Lines.Count} line{(Lines.Count == 1 ? "" : "s")}, {Differ} {(approved ? "differed" : Differ == 1 ? "differs" : "differ")}";
    }

    /// <summary>
    /// The counts, read from their processes' forms (a count keeps its sheet on its form; no table holds counts - user
    /// decision 2026-10-11, no movement table). One read of the processes for a whole list; each form read by the Count
    /// form's own field Ids (taken from StockCountFormData, so they follow the design). Newest first. Reads only.
    /// </summary>
    public static class CountSheets
    {
        /// <summary>The Count process (TemplateWorkflows.Id).</summary>
        public static readonly Guid TemplateId = typeof(StockCountProcess).GetCustomAttribute<ProcessAttribute>()!.TemplateId;

        private static readonly string WarehouseField = FieldOf(typeof(StockCountFormData), nameof(StockCountFormData.Warehouse));
        private static readonly string LinesField = FieldOf(typeof(StockCountFormData), nameof(StockCountFormData.Lines));
        private static readonly string CodeColumn = FieldOf(typeof(StockCountFormData.LinesRow), nameof(StockCountFormData.LinesRow.ItemCode));
        private static readonly string BookColumn = FieldOf(typeof(StockCountFormData.LinesRow), nameof(StockCountFormData.LinesRow.Book));
        private static readonly string CountedColumn = FieldOf(typeof(StockCountFormData.LinesRow), nameof(StockCountFormData.LinesRow.Counted));

        // The Count form before 2026-11-25 (one item per count): its "Item" and "Ready" fields.
        private const string OldItemField = "5ba0942b-13a0-5866-8e01-1292820bb340";
        private const string OldReadyField = "594f7778-551c-5856-a38c-8f3268843d12";

        /// <summary>
        /// The counts, newest first. containing: only the counts whose form holds this text (an item's code, a warehouse's Id) -
        /// a first narrowing in the database; the caller still checks the sheet itself.
        /// </summary>
        public static List<CountSheet> Read(IFlowContext context, string? containing = null)
        {
            var template = TemplateId;
            var query = context.Query<WorkflowInstance>().Where(i => i.TemplateWorkflowId == template);
            if (!string.IsNullOrEmpty(containing))
                query = query.Where(i => i.FormData != null && i.FormData.Contains(containing));
            return query
                .Select(i => new { i.Id, i.RequestNumber, i.Status, i.StartedAt, i.InitiatorUserId, i.FormData })
                .ToList()
                .Select(i =>
                {
                    var (warehouseId, warehouseName, lines) = Parse(i.FormData);
                    return new CountSheet(i.Id, i.RequestNumber, i.Status, i.StartedAt, i.InitiatorUserId, warehouseId, warehouseName, lines);
                })
                .OrderByDescending(s => s.StartedAt)
                .ToList();
        }

        /// <summary>
        /// The newest count of each of these warehouses (warehouse -> its count), read newest first until each has one. A count
        /// without a warehouse (made before 2026-11-25) counted the default warehouse (defaultId).
        /// </summary>
        public static Dictionary<Guid, CountSheet> Latest(IFlowContext context, IReadOnlyCollection<Guid> warehouseIds, Guid? defaultId)
        {
            var wanted = warehouseIds.ToHashSet();
            var found = new Dictionary<Guid, CountSheet>();
            if (wanted.Count == 0)
                return found;
            var template = TemplateId;
            var newest = context.Query<WorkflowInstance>()
                .Where(i => i.TemplateWorkflowId == template)
                .OrderByDescending(i => i.StartedAt)
                .Select(i => new { i.Id, i.RequestNumber, i.Status, i.StartedAt, i.InitiatorUserId, i.FormData });
            foreach (var i in newest)
            {
                var (warehouseId, warehouseName, lines) = Parse(i.FormData);
                if ((warehouseId ?? defaultId) is Guid place && wanted.Contains(place) && !found.ContainsKey(place))
                    found[place] = new CountSheet(i.Id, i.RequestNumber, i.Status, i.StartedAt, i.InitiatorUserId, warehouseId, warehouseName, lines);
                if (found.Count == wanted.Count)
                    break;
            }
            return found;
        }

        /// <summary>
        /// Where a count is, in the package's words (DESIGN.md "The states"): Waiting for approval, Sent back for recount (back on
        /// its Count step), Approved, Cancelled; one that ended otherwise was rejected (the Count design before 2026-11-25 had a
        /// Reject).
        /// </summary>
        public static Inventory.TradeState StateOf(Inventory.ProcessPlace place) =>
            place.IsCancelled ? Inventory.TradeState.Cancelled
            : place.IsRunning ? (place.IsWaitingAt(StockCountProcess.CountStepId) ? Inventory.TradeState.SentBackForRecount : Inventory.TradeState.WaitingForApproval)
            : place.LastActionId == StockCountProcess.ApproveActionId ? Inventory.TradeState.Approved
            : Inventory.TradeState.Rejected;

        /// <summary>Whether a text is stored in a form as it is (a code of letters, digits and - . _ / or spaces), so it can narrow the read.</summary>
        public static bool StoredAsIs(string text) =>
            text.Length > 0 && text.All(c => c < 128 && (char.IsLetterOrDigit(c) || c is '-' or '.' or '_' or '/' or ' '));

        // A count's form: its warehouse and its lines (an old count's one item).
        private static (Guid? WarehouseId, string? WarehouseName, List<CountSheetLine> Lines) Parse(string? formData)
        {
            var lines = new List<CountSheetLine>();
            if (string.IsNullOrWhiteSpace(formData))
                return (null, null, lines);
            try
            {
                using var json = JsonDocument.Parse(formData);
                var root = json.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                    return (null, null, lines);
                Guid? warehouseId = null;
                string? warehouseName = null;
                if (root.TryGetProperty(WarehouseField, out var warehouse) && warehouse.ValueKind == JsonValueKind.Object)
                {
                    if (Text(warehouse, "id") is string id && Guid.TryParse(id, out var parsed))
                        warehouseId = parsed;
                    warehouseName = Text(warehouse, "text");
                }
                if (root.TryGetProperty(LinesField, out var rows) && rows.ValueKind == JsonValueKind.Array)
                {
                    foreach (var row in rows.EnumerateArray())
                        if (row.ValueKind == JsonValueKind.Object && Text(row, CodeColumn) is string code && code.Trim().Length > 0)
                            lines.Add(new CountSheetLine(code.Trim(), Number(row, BookColumn), Number(row, CountedColumn)));
                }
                else if (Text(root, OldItemField) is string old && old.Trim().Length > 0)
                    lines.Add(new CountSheetLine(old.Trim(), null, Number(root, OldReadyField)));
                return (warehouseId, warehouseName, lines);
            }
            catch (JsonException)
            {
                return (null, null, lines);
            }
        }

        private static string? Text(JsonElement owner, string name) =>
            owner.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        private static decimal? Number(JsonElement owner, string name) =>
            owner.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number) ? number : null;

        // A form property's field Id as the form stores it ("D", lower case).
        private static string FieldOf(Type form, string property) =>
            form.GetProperty(property)!.GetCustomAttribute<FieldAttribute>()!.FieldId.ToString("D");
    }
}
