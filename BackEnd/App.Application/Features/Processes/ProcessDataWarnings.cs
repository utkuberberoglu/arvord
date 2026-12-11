namespace App.Application.Features.Processes
{
    /// <summary>
    /// What the last making of the process tables (IProcessDataStore.EnsureTablesAsync: at start, and after each compile on
    /// a development machine) could not do as the code asks - a column whose type or NULL differs from the code, a column the
    /// class no longer has, a required column added as NULL, a key that could not be made, a migration that failed. Kept so
    /// the page designer shows it on the table (user request 2026-11-27: not only in the log); each run replaces it whole,
    /// so what a migration fixed is gone with the next run.
    /// </summary>
    public interface IProcessDataWarnings
    {
        /// <summary>A table's, by its model GUID.</summary>
        IReadOnlyList<string> ForModel(Guid modelId);

        /// <summary>A process's or a shared module's own (its migrations), by its template or module GUID.</summary>
        IReadOnlyList<string> ForOwner(Guid ownerId);

        void Replace(IReadOnlyDictionary<Guid, IReadOnlyList<string>> models, IReadOnlyDictionary<Guid, IReadOnlyList<string>> owners);
    }

    public sealed class ProcessDataWarnings : IProcessDataWarnings
    {
        private sealed record Snapshot(IReadOnlyDictionary<Guid, IReadOnlyList<string>> Models, IReadOnlyDictionary<Guid, IReadOnlyList<string>> Owners);

        private volatile Snapshot current = new(new Dictionary<Guid, IReadOnlyList<string>>(), new Dictionary<Guid, IReadOnlyList<string>>());

        public IReadOnlyList<string> ForModel(Guid modelId) => current.Models.TryGetValue(modelId, out var lines) ? lines : [];

        public IReadOnlyList<string> ForOwner(Guid ownerId) => current.Owners.TryGetValue(ownerId, out var lines) ? lines : [];

        public void Replace(IReadOnlyDictionary<Guid, IReadOnlyList<string>> models, IReadOnlyDictionary<Guid, IReadOnlyList<string>> owners) =>
            current = new Snapshot(models, owners);
    }
}
