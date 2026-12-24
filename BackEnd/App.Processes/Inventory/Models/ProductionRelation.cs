using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// A production under another, a production to itself many-to-many: Child is a sub-production of Parent (one row per
    /// pair). A production can have many children and many parents (one batch feeds several productions); none is under
    /// itself (Migrations/0001). How many the parent takes from the child is not kept: it is the parent's items x the tree.
    /// </summary>
    [DataModel("0a65e856-5abe-48f9-974b-a457fcd8a4fa"), Unique(nameof(ParentProductionId), nameof(ChildProductionId))]
    public sealed class ProductionRelation
    {
        public Guid Id { get; set; }
        [References(typeof(Production))] public Guid ParentProductionId { get; set; }
        [References(typeof(Production))] public Guid ChildProductionId { get; set; }
    }
}
