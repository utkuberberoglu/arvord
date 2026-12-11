using App.Processes.Inventory;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Production
{
    public sealed partial class ProductionProcess
    {
        /// <summary>
        /// "work" (read only; the Production page's script, for anyone who may read the order): whether the order is still
        /// open, the step's sentence for the person who acts (what Done would put on the shelf now - the module's rule), how
        /// far it has come by its runs (null before any run) and whether a run is open now.
        /// </summary>
        [Command("work", ReadOnly = true)]
        public object Work(CommandRequest<ProductionFormData> request)
        {
            var context = request.Context;
            if (OrderWork.Read(context) is not { } work)
                return new { IsOpen = false, Sentence = (string?)null, Progress = (string?)null, RunOpen = false };
            var instance = context.InstanceId;
            var open = context.Query<WorkflowInstance>().Any(r => r.Id == instance && r.Status == ProcessStatus.Running);
            return new
            {
                IsOpen = open,
                Sentence = (string?)ProductionRules.WorkSentence(ItemLines.Text(work.MadeAtDone, work.Unit, withUnit: true)),
                Progress = work.Runs.Count == 0 ? null : ProductionRules.Progress(work.Good, work.Scrap, work.Made.Quantity, work.Unit),
                RunOpen = work.OpenRun is not null
            };
        }

        /// <summary>
        /// "startRun" (the Production page's Start run): a run of the order's item starts now, made by the person acting
        /// (ProductionLogBook.Start, with the recipe's target as it is today; one run at a time - the module refuses a second
        /// while one is open). It records the run; the step does not move.
        /// </summary>
        [Command("startRun")]
        public object StartRun(CommandRequest<ProductionFormData> request)
        {
            var context = request.Context;
            if (OrderWork.Read(context) is not { } work)
                return CommandResult.Fail("This process has no production order yet.");
            try
            {
                new ProductionLogBook(context).Start(work.Made.Id);
                return CommandResult.Ok();
            }
            catch (StockException problem)
            {
                return CommandResult.Fail(problem.Message);
            }
        }

        /// <summary>
        /// "finishRun" (the Production page's Finish run; args good, scrap): the open run finishes now with how many came out
        /// good and how many were scrap, in the item's unit (ProductionLogBook.FinishOpen checks them); scrap left empty is
        /// none. It records the run; the step does not move.
        /// </summary>
        [Command("finishRun")]
        public object FinishRun(CommandRequest<ProductionFormData> request)
        {
            var context = request.Context;
            if (request.Arg<decimal?>("good") is not decimal good)
                return CommandResult.Fail("Give how many came out good (0 when none did).");
            var scrap = request.Arg<decimal?>("scrap") ?? 0m;
            if (OrderWork.Read(context) is not { } work)
                return CommandResult.Fail("This process has no production order yet.");
            try
            {
                new ProductionLogBook(context).FinishOpen(work.Made.Id, good, scrap);
                return CommandResult.Ok();
            }
            catch (StockException problem)
            {
                return CommandResult.Fail(problem.Message);
            }
        }
    }
}
