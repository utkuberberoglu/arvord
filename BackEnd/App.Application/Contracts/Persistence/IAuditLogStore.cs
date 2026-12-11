using App.Domain.Entities;

namespace App.Application.Contracts.Persistence
{
    /// <summary>One save of the audit log: who, when, and the rows it changed.</summary>
    public sealed record AuditChangeSet(Guid ActorId, DateTime At, List<AuditLog> Rows);

    /// <summary>Reading the audit log (it is written by the save itself; nothing here changes an entry).</summary>
    public interface IAuditLogStore
    {
        /// <summary>The latest saves, newest first; of one person, of some tables; and how many there are.</summary>
        Task<(List<AuditChangeSet> Sets, int Total)> LatestAsync(int take, Guid? actorId, IReadOnlyCollection<string>? tables);

        /// <summary>What rows are called today (a process's name, a person's name, a list's owner…); missing: gone or nameless.</summary>
        Task<IReadOnlyDictionary<(string Table, Guid Id), string>> NamesAsync(IEnumerable<(string Table, Guid Id)> rows);

        /// <summary>The table a column refers to (its foreign key), or null.</summary>
        string? Referenced(string table, string column);

        /// <summary>Deletes the entries older than cutoff (the retention period ended); how many.</summary>
        Task<int> DeleteOlderThanAsync(DateTime cutoffUtc);
    }
}
