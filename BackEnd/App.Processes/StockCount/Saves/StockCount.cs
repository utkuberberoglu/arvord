using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.StockCount
{
    public sealed partial class StockCountProcess
    {
        /// <summary>
        /// "Count" --Send-->: a warehouse in use and a sheet of items in use, each once, what was found 0 or more with no more
        /// decimals than the item's unit allows (a line left empty is not counted), at least one line counted. Each line is
        /// sent with its book - its Ready in the warehouse now - and its difference; the approver's earlier reason (after a
        /// send back) is cleared for the next approval.
        /// </summary>
        [Action(SendAction)] // the action's Id (TemplateWorkflowStepActions.Id): "Count" -> "Send"
        public ActionResult CheckCountOnSend(ActionRequest<StockCountFormData> request)
        {
            var form = request.Form;
            try
            {
                var stock = Book(request.Context, form);
                var lines = Read(stock, form.Lines);
                if (lines.Count == 0)
                    return ActionResult.Reject("Add the items you count to the sheet.");
                if (!lines.Any(l => l.Counted is not null))
                    return ActionResult.Reject("Write what you found on at least one line.");
                WorkOut(request.Context, stock.WarehouseId, form.Lines!);
                form.ApproverReason = null;
                return ActionResult.Continue();
            }
            catch (StockException problem)
            {
                return ActionResult.Reject(problem.Message);
            }
        }

        /// <summary>
        /// "Approve" --Approve-->: the stock of the warehouse is corrected by each counted line's difference from the book it was
        /// sent with (StockBook.CountFrom: what came in or went out since the sheet was sent stays counted once). A line left
        /// empty changes nothing. A difference that would take more than the shelf holds now is refused: send it back.
        /// </summary>
        [Action(ApproveAction)] // the action's Id (TemplateWorkflowStepActions.Id): "Approve" -> "Approve"
        public ActionResult SaveCountOnApprove(ActionRequest<StockCountFormData> request)
        {
            var form = request.Form;
            try
            {
                var stock = Book(request.Context, form);
                foreach (var line in Read(stock, form.Lines).Where(l => l.Counted is not null))
                {
                    if (line.Book is not decimal book)
                        return ActionResult.Reject($"Lines, row {line.Row}: this line has no book quantity; send it back for a recount.");
                    stock.CountFrom(line.Item.Id, book, line.Counted!.Value);
                }
                return ActionResult.Continue();
            }
            catch (StockException problem)
            {
                return ActionResult.Reject(problem.Message);
            }
        }

        /// <summary>"Approve" --Send back for recount-->: only with the approver's reason (Decided Q12); it becomes the counter's sentence.</summary>
        [Action(SendBackAction)] // the action's Id (TemplateWorkflowStepActions.Id): "Approve" -> "Send back for recount"
        public ActionResult RequireReasonOnSendBack(ActionRequest<StockCountFormData> request) =>
            string.IsNullOrWhiteSpace(request.Form.ApproverReason)
                ? ActionResult.Reject("Write under Reason what should be counted again.")
                : ActionResult.Continue();

        /// <summary>
        /// "Approve" --Reject--> (only where the first design's action is still there, StockCountProcess.RejectAction): the count
        /// ends and nothing on the shelf changes - the stock stays as it is, the sheet stays on the count (its state: Rejected).
        /// </summary>
        [Action(RejectAction)] // the action's Id (TemplateWorkflowStepActions.Id): "Approve" -> "Reject"
        public ActionResult ChangeNothingOnReject(ActionRequest<StockCountFormData> request) => ActionResult.Continue();

        // The book of the warehouse counted (one in use).
        private static StockBook Book(IFlowContext context, StockCountFormData form)
        {
            if (form.Warehouse is not { } chosen)
                throw new StockException("Choose the warehouse you count.");
            var warehouse = context.Data.Query<Warehouse>().FirstOrDefault(w => w.Id == chosen.Id)
                ?? throw new StockException("There is no such warehouse; choose another one.");
            if (warehouse.IsDeleted)
                throw new StockException($"{warehouse.Name} is removed from use; choose another warehouse.");
            return new StockBook(context, warehouse.Id);
        }

        // The sheet's lines with their items (in use, each once) and what was found (null: not counted), checked against the
        // item's unit; empty rows are left out.
        private static List<(Item Item, decimal? Book, decimal? Counted, int Row)> Read(StockBook stock, List<StockCountFormData.LinesRow>? rows)
        {
            var lines = new List<(Item Item, decimal? Book, decimal? Counted, int Row)>();
            var number = 0;
            foreach (var row in rows ?? [])
            {
                number++;
                var code = row.ItemCode?.Trim() ?? "";
                if (code.Length == 0 && row.Counted is null && string.IsNullOrWhiteSpace(row.Reason))
                    continue;
                var where = $"Lines, row {number}";
                if (code.Length == 0)
                    throw new StockException($"{where}: choose the item.");
                var item = stock.ItemByCode(code)
                    ?? throw new StockException($"{where}: there is no item in use with the code \"{code}\"; take it off the sheet or send it back for a recount.");
                if (lines.FirstOrDefault(l => l.Item.Id == item.Id) is { Item: not null } same)
                    throw new StockException($"{where}: {item.Code} is already on row {same.Row}; put it on one row.");
                decimal? counted = row.Counted is null ? null : ItemLines.Quantity(stock, item, row.Counted, where, zeroAllowed: true);
                lines.Add((item, row.Book, counted, number));
            }
            return lines;
        }
    }
}
