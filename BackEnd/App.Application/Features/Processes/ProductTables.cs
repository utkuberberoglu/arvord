namespace App.Application.Features.Processes
{
    /// <summary>
    /// What process code reads of the product's own tables (SDK 1.3, IFlowContext.Query / FormOf).
    /// Read-only; the App.Sdk.Tables classes are the contract, so the implementation is where a changed
    /// table is mapped back to them. Implemented in App.Persistence (ProductTables).
    /// </summary>
    public interface IProductTables
    {
        /// <summary>A product table as a LINQ query of its App.Sdk.Tables class.</summary>
        IQueryable<T> Query<T>() where T : class;

        /// <summary>A request's form values as its process's form class; null when not found or another process's.</summary>
        TForm? FormOf<TForm>(Guid instanceId) where TForm : class;
    }
}
