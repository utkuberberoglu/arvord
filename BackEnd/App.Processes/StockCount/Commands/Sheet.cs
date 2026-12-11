using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.StockCount
{
    public sealed partial class StockCountProcess
    {
        /// <summary>
        /// "sheet" on the page (read only, so the initiator, managers and watchers see it too): what the page shows beside the
        /// fields. Step: "count" or "approve". Sentence: the step's own for the person who acts (the page shows it only to them):
        /// after a send back, the approver's reason quoted with who and when. Lines, Counted, Differ: the sheet's facts; Change:
        /// the approver's one line; Differs and Uncounted: the sheet's lines (from 0) that differ and that were left empty.
        /// </summary>
        [Command("sheet", ReadOnly = true)]
        public object Sheet(CommandRequest<StockCountFormData> request)
        {
            var context = request.Context;
            var form = request.Form;
            var lines = Lines(context.Data, form.Lines);
            var (count, counted, differ) = CountRules.Totals(lines);
            var step = context.StepId == ApproveStepId ? "approve" : context.StepId == CountStepId ? "count" : "";
            var back = context.ArrivedBy is { } arrived && arrived.ActionId == SendBackActionId ? arrived : null;
            return new
            {
                Step = step,
                Sentence = step switch
                {
                    // The day it was sent back on the company's clock (ArrivedBy.At is UTC).
                    "count" => CountRules.CountSentence(back?.By?.Name, back is null ? null : (DateTime?)CompanyClock.Of(context).Local(back.At),
                        back is null ? null : form.ApproverReason),
                    "approve" => CountRules.ApproveSentence,
                    _ => null
                },
                Lines = count,
                Counted = counted,
                Differ = differ,
                Change = CountRules.Change(lines),
                Differs = lines.Where(l => l.Differs).Select(l => l.Index).ToList(),
                Uncounted = lines.Where(l => !l.IsCounted).Select(l => l.Index).ToList()
            };
        }

        /// <summary>The sheet's rows as lines (empty rows count for nothing, as on the page), their units read once.</summary>
        public static List<SheetLine> Lines(IProcessData data, List<StockCountFormData.LinesRow>? rows)
        {
            var list = rows ?? [];
            var codes = list.Select(l => l.ItemCode?.Trim()).Where(c => !string.IsNullOrEmpty(c)).Distinct().ToList();
            List<Item> items = codes.Count == 0 ? [] : data.Query<Item>().Where(i => codes.Contains(i.Code)).ToList();
            var units = data.Query<UnitOfMeasure>().ToList().ToDictionary(u => u.Id);
            var lines = new List<SheetLine>();
            for (var index = 0; index < list.Count; index++)
            {
                var row = list[index];
                var code = row.ItemCode?.Trim() ?? "";
                if (code.Length == 0)
                    continue;
                var item = items.Where(i => string.Equals(i.Code, code, StringComparison.OrdinalIgnoreCase)).OrderBy(i => i.IsDeleted).FirstOrDefault();
                lines.Add(new SheetLine(code, row.ItemName ?? item?.Name ?? code, item is null ? null : units.GetValueOrDefault(item.UnitOfMeasureId),
                    row.Book, row.Counted, index));
            }
            return lines;
        }
    }
}
