using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Taxes
{
    public sealed partial class TaxesProcess
    {
        /// <summary>
        /// "tax" on the page (read only): what the dialog opens with. Args: id - the tax to edit (none: a new one). Its name and
        /// rate; Note: for a tax purchase or sale lines use, the sentence above the buttons (saving a different name or rate makes
        /// a new tax and takes this one out of use - Inventory.Taxes.Save); Confirm: the confirmation's sentence for Remove from
        /// use, with how many items have it as their default. A new tax has nothing to remove.
        /// </summary>
        [Command("tax", ReadOnly = true)]
        public object OpenTax(CommandRequest<TaxesFormData> request)
        {
            var context = request.Context;
            if (request.Arg<Guid?>("id") is not Guid chosen || Inventory.Taxes.InUse(context).FirstOrDefault(t => t.Id == chosen) is not { } tax)
                return new { Found = false };
            var lines = Inventory.Taxes.LinesUsing(context).GetValueOrDefault(tax.Id);
            var items = Inventory.Taxes.ItemsUsing(context).GetValueOrDefault(tax.Id);
            // Taken out of use, an item's default stays on its card, which asks for another tax when saved (Inventory.Taxes.DefaultProblem).
            var defaults = items == 0 ? ""
                : items == 1 ? " 1 item has it as its default tax: its card will ask for another tax, or none, when it is saved next."
                : $" {items} items have it as their default tax: their cards will ask for another tax, or none, when they are saved next.";
            return new
            {
                Found = true,
                tax.Id,
                tax.Name,
                Rate = ItemLines.Shown(tax.Percentage),
                Note = lines == 0 ? null
                    : "Documents already use this tax: saving a different name or rate makes a new tax and takes this one out of use, so those documents keep reading as they were issued.",
                Confirm = $"Remove {tax.Name} from use?{defaults} Removed, it can't be chosen for new work any more; the documents that used it keep it."
            };
        }

        /// <summary>
        /// "save" on the page: the dialog's tax. Args: id (none: a new one), remove (true only after the page's confirmation).
        /// Inventory.Taxes decides everything - the name, the rate, a tax lines use becoming a new tax, whether it may be taken out
        /// of use -; its refusal (a StockException) is this command's, in its words, and nothing is kept. Answers the sentence the
        /// page shows.
        /// </summary>
        [Command("save")]
        public CommandResult Save(CommandRequest<TaxesFormData> request)
        {
            var context = request.Context;
            var form = request.Form;
            var id = request.Arg<Guid?>("id");
            try
            {
                if (request.Arg<bool>("remove"))
                {
                    if (id is not Guid chosen)
                        return CommandResult.Fail("A new tax has nothing to remove.");
                    var name = Inventory.Taxes.InUse(context).FirstOrDefault(t => t.Id == chosen)?.Name;
                    if (name is null)
                        return CommandResult.Fail("This tax is no longer in use; close the dialog and look at the list again.");
                    Inventory.Taxes.TakeOutOfUse(context, chosen);
                    return CommandResult.Ok($"{name} is removed from use.");
                }

                // The module takes a rate; an empty box is the form's to say (with the name when that is empty too).
                if (form.Rate is not decimal rate)
                    return CommandResult.Fail(string.IsNullOrWhiteSpace(form.TaxName) ? "Give the tax a name and a rate in %." : "Give the tax's rate in %.");
                var saved = Inventory.Taxes.Save(context, id, form.TaxName?.Trim() ?? "", rate);
                if (id is null)
                    return CommandResult.Ok($"{saved.Name} is added.");
                return CommandResult.Ok(saved.Id == id
                    ? $"{saved.Name} is saved."
                    : $"{saved.Name} is saved as a new tax; the old one is out of use and the documents that used it keep it.");
            }
            catch (StockException problem)
            {
                return CommandResult.Fail(problem.Message);
            }
        }
    }
}
