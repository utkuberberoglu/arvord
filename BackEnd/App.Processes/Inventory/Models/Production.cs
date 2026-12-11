using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A production. Id = its process's request (WorkflowInstances.Id, foreign key in Migrations/0001): its number, date and
    /// whether it is open are the request's. What it makes are its items (<see cref="ProductionItem"/>);
    /// what it was sent for each of them is that item's list (<see cref="ProductionItemPart"/>).
    /// </summary>
    [DataModel("7bf76045-172b-4dcf-889a-6a82321fdc21")]
    public sealed class Production
    {
        public Guid Id { get; set; }
    }
}
