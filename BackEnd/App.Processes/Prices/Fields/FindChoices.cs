using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.Prices
{
    public sealed partial class PricesProcess
    {
        // The Currency choice that shows every currency.
        private const string AllCurrencies = "All";

        /// <summary>Opens on the valid prices of every currency.</summary>
        [Defaults]
        public void StartValid(PageRequest<PricesFormData> request)
        {
            request.Form.OnlyValid ??= true;
            request.Form.Currency ??= AllCurrencies;
        }

        /// <summary>"Currency": All, or one of the currencies in use (a price is compared only with prices in its own currency).</summary>
        [Lookup("be01fb49-9896-4754-a28c-74eef4bdcd53")] // the field's Id (TemplateWorkflowFields.Id): "Currency"
        public IEnumerable<LookupItem<PricesFormData>> CurrencyChoices(LookupRequest<PricesFormData> request) =>
            new[] { new LookupItem<PricesFormData>(AllCurrencies, AllCurrencies) }
                .Concat(request.Context.Data.Query<Currency>().Where(c => !c.IsDeleted).OrderBy(c => c.Code).ToList()
                    .Select(c => new LookupItem<PricesFormData>(c.Code, c.Code, c.Name)));
    }
}
