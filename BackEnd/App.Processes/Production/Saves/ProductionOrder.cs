using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Production
{
    public sealed partial class ProductionProcess
    {
        /// <summary>
        /// "Order" --Send-->: the order is written - its production (its Id is this process's) with the item, the recipe chosen
        /// (its default when none is) and the quantity - and what it takes leaves the shelf (StockBook.StartProduction: every
        /// part down to the last level, scrap and loss in, an alternate chosen going instead of all of its part). A part short
        /// and not replaced refuses it with the stock book's message: an order is not sent while parts are short.
        /// </summary>
        [Action("bd387856-3ff4-5bc1-b012-90f853c21348")] // the action's Id (TemplateWorkflowStepActions.Id): "Order" -> "Send"
        public ActionResult StartOrderOnSend(ActionRequest<ProductionFormData> request)
        {
            var check = OrderCheck.Of(request.Context, request.Form);
            if (check.Item is not { } item || check.Recipe is not { } recipe || check.Quantity is not decimal quantity)
                return ActionResult.Reject(check.Problem ?? "Choose the item to make and give how many.");
            if (check.ChoiceProblem is { } choice)
                return ActionResult.Reject(choice);
            try
            {
                var data = request.Context.Data;
                var production = data.Set<Inventory.Production>().Add(new Inventory.Production { Id = request.Context.InstanceId });
                var made = data.Set<ProductionItem>().Add(new ProductionItem
                {
                    ProductionId = production.Id,
                    ItemId = item.Id,
                    ItemRecipeId = recipe.Id,
                    Quantity = quantity
                });
                new StockBook(request.Context).StartProduction([made], check.Instead);
                request.Form.Recipe = new Reference(recipe.Id, recipe.Name); // what it was sent with, on its page
                return ActionResult.Continue();
            }
            catch (StockException problem)
            {
                return ActionResult.Reject(problem.Message);
            }
        }

        /// <summary>
        /// "Production" --Done-->: the order is made in one go - the product goes onto the shelf, as many as the stock book says
        /// (StockBook.FinishProduction: the good pieces the runs logged, or the whole quantity ordered when none was logged) -
        /// and the run still open is closed. The runs as they ended stay on the step's page.
        /// </summary>
        [Action("97258c12-97be-5b92-b49b-7040c05fc4a6")] // "Production" -> "Done"
        public ActionResult DoneOnProduction(ActionRequest<ProductionFormData> request) => Close(request, made: true);

        /// <summary>"Production" --Cancel-->: nothing is made; what it took goes back to the shelf and the run still open is closed.</summary>
        [Action("c7327e4d-9096-559a-be62-455dcc0ed35d")] // "Production" -> "Cancel"
        public ActionResult CancelOnProduction(ActionRequest<ProductionFormData> request) => Close(request, made: false);

        /// <summary>
        /// An administrator cancels the order (Process monitor): what it set aside goes back to the shelf and its run still
        /// open is closed (StockBook.CancelProduction; an order never sent has nothing to give back). A refusal of the stock
        /// book stops the cancel with its message.
        /// </summary>
        [Cancelled]
        public ActionResult OnCancel(CancelRequest<ProductionFormData> request)
        {
            try
            {
                new StockBook(request.Context).CancelProduction(request.Context.InstanceId);
                return ActionResult.Continue();
            }
            catch (StockException problem)
            {
                return ActionResult.Reject(problem.Message);
            }
        }

        private static ActionResult Close(ActionRequest<ProductionFormData> request, bool made)
        {
            try
            {
                var stock = new StockBook(request.Context);
                if (made)
                    stock.FinishProduction(request.Context.InstanceId);
                else
                    stock.CancelProduction(request.Context.InstanceId);
                if (OrderWork.Read(request.Context) is { } work)
                    request.Form.Runs = work.RunRows(CompanyClock.Of(request.Context));
                return ActionResult.Continue();
            }
            catch (StockException problem)
            {
                return ActionResult.Reject(problem.Message);
            }
        }
    }
}
