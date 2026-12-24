namespace App.Application.Contracts.Persistence
{
    /// <summary>
    /// A named lock held until the caller's transaction ends (the database's application lock): two requests that would
    /// change the same thing wait for each other instead of colliding. The one place for it - process data
    /// (IProcessData.Lock) and the work tracker (a project's ticket numbers, a ticket's changes) both use it.
    /// </summary>
    public interface IAppLocks
    {
        /// <summary>Waits for the key and holds it until the transaction ends. The caller must be inside a transaction.</summary>
        Task TakeAsync(string key);
    }
}
