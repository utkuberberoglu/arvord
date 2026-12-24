using App.Processes.Inventory;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Companies
{
    public sealed partial class CompaniesProcess
    {
        /// <summary>
        /// The companies the Find row asks for (<see cref="CompaniesFind"/>), by name: code, name, what it is (our company, a
        /// customer, a supplier - a removed one carries "Removed from use"), who looks after it, its phone and e-mail, and how many
        /// of its orders are open (sales and purchases not closed or rejected: their process still running). Edit opens it in
        /// Company; Sales (a customer) and Purchases (a supplier) open the two reports filtered by it - its orders have one home.
        /// </summary>
        [Command("rows", ReadOnly = true)]
        [RowAction(typeof(CompanyCard.CompanyCardProcess), "Edit", Fill = "CompanyCode=Code")]
        [RowAction(typeof(SalesReport.SalesReportProcess), "Sales", Fill = "Customer=Party", When = "IsCustomer")]
        [RowAction(typeof(PurchaseReport.PurchaseReportProcess), "Purchases", Fill = "Supplier=Party", When = "IsSupplier")]
        public object Rows(CommandRequest<CompaniesFormData> request)
        {
            var context = request.Context;
            var data = context.Data;
            var form = request.Form;
            var owner = form.OwnerId;
            var companies = data.Query<Company>().ToList()
                .Where(c => CompaniesFind.Shows(form.Show, c.IsDeleted, c.IsCustomer, c.IsSupplier)
                    && CompaniesFind.Matches(form.Search, c.Code, c.Name, c.Phone, c.Email)
                    && (owner is null || c.OwnerUserId == owner))
                .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (companies.Count == 0)
                return Array.Empty<object>();

            var ids = companies.Select(c => c.Id).ToList();
            var running = context.Query<WorkflowInstance>().Where(r => r.Status == ProcessStatus.Running);
            var openSales = (from o in data.Query<Inventory.Sale>()
                             where ids.Contains(o.CompanyId)
                             join r in running on o.Id equals r.Id
                             select o.CompanyId).ToList();
            var openPurchases = (from o in data.Query<Inventory.Purchase>()
                                 where ids.Contains(o.CompanyId)
                                 join r in running on o.Id equals r.Id
                                 select o.CompanyId).ToList();
            var open = openSales.Concat(openPurchases).GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
            return companies
                .Select(c =>
                {
                    var kind = CompaniesFind.KindOf(c.IsOwnCompany, c.IsCustomer, c.IsSupplier);
                    return new
                    {
                        c.Id,
                        c.Code,
                        c.Name,
                        Kind = c.IsDeleted ? (object)TradeState.RemovedFromUse.Cell(kind) : kind,
                        Owner = c.OwnerUserId is Guid user ? context.Organization.FindPerson(user)?.Name ?? "" : "",
                        Phone = c.Phone ?? "",
                        Email = c.Email ?? "",
                        OpenOrders = open.GetValueOrDefault(c.Id),
                        c.IsCustomer,
                        c.IsSupplier,
                        Party = new Reference(c.Id, c.Name),
                        HasChildren = false
                    };
                })
                .ToList();
        }
    }
}
