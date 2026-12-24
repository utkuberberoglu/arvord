using App.Processes.Inventory;
using App.Sdk;

namespace App.Processes.CompanyCard
{
    public sealed partial class CompanyCardProcess
    {
        /// <summary>
        /// Our own company is shown as what it is (Company.IsOwnCompany, exactly one): "Our company" ticked and read-only, and no
        /// Remove from use - it stays in use (the page says so). Any other company shows no "Our company"; a new one (no company
        /// has the code yet) has nothing to remove, so no box either. Read from the company with the code on the page.
        /// </summary>
        [FieldStates]
        public void OwnCompanyShown(PageRequest<CompanyCardFormData> request)
        {
            var company = FindByCode(request.Context.Data, request.Form.CompanyCode);
            var own = company?.IsOwnCompany == true;
            request.Computed(f => f.OwnCompany);
            request.Form.OwnCompany = own ? true : null;
            if (!own)
                request.Hide(f => f.OwnCompany);
            if (own || company is null) // our own company stays in use; a new one has nothing to remove yet
                request.Hide(f => f.RemoveFromUse);
        }

        /// <summary>The company with this code: the one in use, else one removed from use (to put back); null when there is none.</summary>
        internal static Company? FindByCode(IProcessData data, string? code)
        {
            var text = code?.Trim() ?? "";
            return text.Length == 0
                ? null
                : data.Query<Company>().Where(c => c.Code == text).OrderBy(c => c.IsDeleted).FirstOrDefault();
        }
    }
}
