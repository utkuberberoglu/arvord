using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>
    /// One movement of an item as its history lists it: when, what happened (words), Quantity as shown (+ in, - out; a move
    /// between warehouses: how many moved), Change - what it did to the item's Ready in every warehouse together (+, -; 0 for
    /// a move between warehouses; null: not known) -, the process it was (its number and Id), the warehouse and who.
    /// </summary>
    public sealed record ItemMove(DateTime At, string What, decimal? Quantity, decimal? Change, long? ProcessNo = null,
        Guid? InstanceId = null, string? Warehouse = null, string? By = null);

    /// <summary>A movement with the item's Ready in every warehouse right after it (null: not known - see <see cref="ItemMoves"/>).</summary>
    public sealed record ItemMoveRow(ItemMove Move, decimal? ReadyAfter);

    /// <summary>
    /// An item's history (Item history; user decision 2026-11-24, Q18), worked out from the records that exist - no movement
    /// table (user decision 2026-10-11): receipts (<see cref="PurchaseReceipt"/>), deliveries (<see cref="SaleDelivery"/>),
    /// productions (its parts taken when one was sent, given back when it was cancelled; the item made at Done), transfers
    /// (<see cref="StockTransferLine"/>), repairs (<see cref="RepairPart"/>) - and the counts, which the caller reads from its
    /// own Count forms and gives (<see cref="Of"/>'s counts). Newest first, each with "Ready after", worked out backwards from
    /// what is Ready now. Reads only.
    ///
    /// Not exact, because today's records do not say it (each is listed as well as the records allow):
    /// - receipts and deliveries before 2026-10-26 are only in their steps' forms: not listed;
    /// - a count is only in its process's form; a count approved by the old rule (the shelf set to what was counted, without
    ///   the sheet's book) has no known change: give it with Change null, and every "Ready after" older than it is unknown;
    /// - a production's parts leave at its start (the process's StartedAt) and the item made counts at its last action; Done
    ///   and its Cancel step are told apart by the caller's Done action Ids (the module does not know the design); an
    ///   administrator's cancel gives the parts back at its CompletedAt - with no "by" (the cancel records no person); a
    ///   production cancelled by an administrator before 2026-11-24 never gave them back, yet is listed as if it had (see
    ///   the release note);
    /// - documents carry no warehouse: receipts, deliveries and productions are put in today's default warehouse;
    /// - a transfer and a repair have no step of their own: their time is their process's start;
    /// - any change made outside a process (sample data, SQL by hand) is in no record, so the Ready after older rows is off by it.
    /// </summary>
    public static class ItemMoves
    {
        /// <summary>
        /// An item's movements, newest first, with Ready after each. madeActionIds: the design actions that mean a
        /// production was made (the package's Produce: its Done action); counts: the counts the caller read from its Count
        /// forms (Change = counted - book; null when not known).
        /// </summary>
        public static List<ItemMoveRow> Of(IFlowContext context, Guid itemId, IReadOnlyCollection<Guid> madeActionIds,
            IEnumerable<ItemMove>? counts = null)
        {
            var data = context.Data;
            var moves = new List<ItemMove>();
            var main = WarehouseStock.DefaultId(data);
            var mainName = main is Guid m ? data.Query<Warehouse>().Where(w => w.Id == m).Select(w => w.Name).FirstOrDefault() : null;
            var people = new Dictionary<Guid, string>();

            // Received and delivered: a row per step, at its action.
            var received = (from r in data.Query<PurchaseReceipt>()
                            join l in data.Query<PurchaseLine>() on r.PurchaseLineId equals l.Id
                            where l.ItemId == itemId
                            join s in context.Query<WorkflowStep>() on r.WorkflowStepId equals s.Id
                            join a in context.Query<WorkflowStepAction>() on s.WorkflowStepActionId equals a.Id
                            join i in context.Query<WorkflowInstance>() on s.WorkflowInstanceId equals i.Id
                            select new { r.Quantity, a.CreatedAt, a.UserId, i.Id, i.RequestNumber }).ToList();
            moves.AddRange(received.Select(r => new ItemMove(r.CreatedAt, "Received", r.Quantity, r.Quantity, r.RequestNumber, r.Id, mainName, Who(r.UserId))));
            var delivered = (from d in data.Query<SaleDelivery>()
                             join l in data.Query<SaleLine>() on d.SaleLineId equals l.Id
                             where l.ItemId == itemId
                             join s in context.Query<WorkflowStep>() on d.WorkflowStepId equals s.Id
                             join a in context.Query<WorkflowStepAction>() on s.WorkflowStepActionId equals a.Id
                             join i in context.Query<WorkflowInstance>() on s.WorkflowInstanceId equals i.Id
                             select new { d.Quantity, a.CreatedAt, a.UserId, i.Id, i.RequestNumber }).ToList();
            moves.AddRange(delivered.Select(d => new ItemMove(d.CreatedAt, "Delivered", -d.Quantity, -d.Quantity, d.RequestNumber, d.Id, mainName, Who(d.UserId))));

            // Productions: the parts taken when sent (and given back when cancelled), the item made at Done.
            var taken = (from l in data.Query<ProductionItemPart>()
                         where l.ItemId == itemId
                         join p in data.Query<ProductionItem>() on l.ProductionItemId equals p.Id
                         join i in context.Query<WorkflowInstance>() on p.ProductionId equals i.Id
                         select new { l.Quantity, i.Id, i.RequestNumber, i.Status, i.StartedAt, i.CompletedAt, i.InitiatorUserId }).ToList();
            var making = (from p in data.Query<ProductionItem>()
                          where p.ItemId == itemId
                          join i in context.Query<WorkflowInstance>() on p.ProductionId equals i.Id
                          where i.Status != ProcessStatus.Running
                          select new { ProductionItemId = p.Id, p.Quantity, i.Id, i.RequestNumber, i.Status }).ToList();
            var ended = WhereItIs.Read(context, taken.Where(t => t.Status != ProcessStatus.Running).Select(t => t.Id).Concat(making.Select(x => x.Id)));
            bool Made(Guid id) => ended.Of(id) is { IsCompleted: true, LastActionId: Guid action } && madeActionIds.Contains(action);
            foreach (var t in taken)
            {
                moves.Add(new ItemMove(t.StartedAt, "Taken for production", -t.Quantity, -t.Quantity, t.RequestNumber, t.Id, mainName, Who(t.InitiatorUserId)));
                if (t.Status == ProcessStatus.Running || Made(t.Id))
                    continue;
                var back = ended[t.Id];
                var at = back.IsCancelled ? t.CompletedAt ?? t.StartedAt : back.LastActedAt ?? t.CompletedAt ?? t.StartedAt;
                moves.Add(new ItemMove(at, "Back from a cancelled production", t.Quantity, t.Quantity, t.RequestNumber, t.Id, mainName,
                    back.IsCancelled ? null : WhoActed(context, t.Id)));
            }
            var runs = new ProductionLogBook(context);
            foreach (var x in making.Where(x => Made(x.Id)))
            {
                var made = ProductionLogBook.MadeAtDone(x.Quantity, runs.RunsOf(x.ProductionItemId));
                if (made > 0)
                    moves.Add(new ItemMove(ended[x.Id].LastActedAt ?? DateTime.MinValue, "Made", made, made, x.RequestNumber, x.Id, mainName, WhoActed(context, x.Id)));
            }

            // Transfers between warehouses: the item's Ready in every warehouse does not change.
            var moved = (from l in data.Query<StockTransferLine>()
                         where l.ItemId == itemId
                         join t in data.Query<StockTransfer>() on l.StockTransferId equals t.Id
                         join f in data.Query<Warehouse>() on t.FromWarehouseId equals f.Id
                         join w in data.Query<Warehouse>() on t.ToWarehouseId equals w.Id
                         join i in context.Query<WorkflowInstance>() on t.Id equals i.Id
                         select new { l.Quantity, From = f.Name, To = w.Name, i.Id, i.RequestNumber, i.StartedAt, i.InitiatorUserId }).ToList();
            moves.AddRange(moved.Select(t => new ItemMove(t.StartedAt, "Moved", t.Quantity, 0, t.RequestNumber, t.Id, $"{t.From} → {t.To}", Who(t.InitiatorUserId))));

            // Repairs: parts taken from the shelf.
            var repaired = (from p in data.Query<RepairPart>()
                            where p.ItemId == itemId
                            join i in context.Query<WorkflowInstance>() on p.RepairId equals i.Id
                            select new { p.Quantity, i.Id, i.RequestNumber, i.StartedAt, i.InitiatorUserId }).ToList();
            moves.AddRange(repaired.Select(r => new ItemMove(r.StartedAt, "Used in a repair", -r.Quantity, -r.Quantity, r.RequestNumber, r.Id, null, Who(r.InitiatorUserId))));

            moves.AddRange(counts ?? []);
            var ready = data.Query<Stock>().Where(s => s.ItemId == itemId).Select(s => s.Ready).ToList().Sum();
            return WithReadyAfter(ready, moves);

            string? Who(Guid userId)
            {
                if (userId == Guid.Empty)
                    return null;
                if (!people.TryGetValue(userId, out var name))
                    people[userId] = name = context.Query<User>().Where(u => u.Id == userId)
                        .Select(u => u.FirstName + " " + u.LastName).FirstOrDefault() ?? "";
                return name.Length == 0 ? null : name;
            }

            string? WhoActed(IFlowContext flow, Guid instanceId) =>
                (from s in flow.Query<WorkflowStep>()
                 where s.WorkflowInstanceId == instanceId
                 join a in flow.Query<WorkflowStepAction>() on s.WorkflowStepActionId equals a.Id
                 orderby a.CreatedAt descending
                 select a.UserId).ToList() is { Count: > 0 } users ? Who(users[0]) : null;
        }

        /// <summary>
        /// The movements newest first (the same moment: as given), each with the Ready right after it: the newest's is what
        /// is Ready now, each older one's is the newer one's less the newer one's change. A movement whose change is not known
        /// makes every older one unknown.
        /// </summary>
        public static List<ItemMoveRow> WithReadyAfter(decimal readyNow, IEnumerable<ItemMove> moves)
        {
            var rows = new List<ItemMoveRow>();
            decimal? after = readyNow;
            foreach (var move in moves.OrderByDescending(m => m.At))
            {
                rows.Add(new ItemMoveRow(move, after));
                after = after is decimal known && move.Change is decimal change ? known - change : null;
            }
            return rows;
        }
    }
}
