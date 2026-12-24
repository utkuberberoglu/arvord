namespace App.Application.Contracts.Persistence
{
    /// <summary>
    /// Saving found a row changed by someone else since it was read (a concurrency token, e.g. a task taken at the
    /// same moment). IUnitOfWork throws it; nothing of the save was written.
    /// </summary>
    public sealed class ConcurrentChangeException(Exception inner) : Exception("The data was changed by someone else.", inner);
}
