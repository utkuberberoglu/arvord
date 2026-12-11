using App.Application.Contracts.Persistence;
using App.Domain.Entities;

namespace App.Application.Features.Caching
{
    /// <summary>What a save changed, as the read caches see it (performance review, 2026-10-29).</summary>
    public enum DataArea
    {
        /// <summary>People, positions, departments.</summary>
        Organization,

        /// <summary>The running work: processes, their steps and the actions on them.</summary>
        Work
    }

    /// <summary>
    /// Counts the saves that changed an area, so a cache knows its copy is old. The persistence layer reports them
    /// (DataChangeInterceptor): when the save is done, and again when its transaction commits or rolls back. In one process;
    /// with several servers a copy also expires after its age.
    /// </summary>
    public interface IDataChanges
    {
        long VersionOf(DataArea area);
        void Changed(DataArea area);
    }

    public sealed class DataChanges : IDataChanges
    {
        private readonly long[] versions = new long[Enum.GetValues<DataArea>().Length];

        public long VersionOf(DataArea area) => Interlocked.Read(ref versions[(int)area]);

        public void Changed(DataArea area) => Interlocked.Increment(ref versions[(int)area]);
    }

    /// <summary>
    /// One shared copy of something every request reads and few change (the organization, the open tasks): read again when
    /// its area changed or it is older than its age; until then every request reads the same copy. Its rows are untracked and
    /// only read - a copy is never changed by its readers.
    /// A request inside a transaction reads its own rows and never waits for or fills the copy: it may see its own changes
    /// before they are committed (which would then reach every request, even if they are rolled back), and while it holds
    /// the locks of those changes the request filling the copy may be waiting for them (on SQL Server a reader waits for
    /// a writer) - each would wait for the other until the command's timeout.
    /// </summary>
    public abstract class SharedCopy<T>(IDataChanges changes, DataArea area, TimeSpan maxAge) where T : class
    {
        private sealed record Copy(T Value, long Version, DateTime At);

        private readonly SemaphoreSlim gate = new(1, 1);
        private volatile Copy? copy;

        public async Task<T> GetAsync(Func<Task<T>> load, bool inTransaction)
        {
            if (inTransaction)
                return await load();
            if (Fresh() is { } value)
                return value;
            await gate.WaitAsync();
            try
            {
                if (Fresh() is { } loadedMeanwhile)
                    return loadedMeanwhile;
                // The version is taken before reading: a change while it is read leaves the copy old.
                var version = changes.VersionOf(area);
                var read = await load();
                copy = new Copy(read, version, DateTime.UtcNow);
                return read;
            }
            finally
            {
                gate.Release();
            }
        }

        private T? Fresh() =>
            copy is { } c && c.Version == changes.VersionOf(area) && DateTime.UtcNow - c.At < maxAge ? c.Value : null;
    }

    /// <summary>The organization's rows, as the assignment and permission rules read them.</summary>
    public sealed record OrganizationRows(List<User> Users, List<Position> Positions, List<Department> Departments);

    public sealed class OrganizationCopy(IDataChanges changes) : SharedCopy<OrganizationRows>(changes, DataArea.Organization, TimeSpan.FromMinutes(1));

    /// <summary>
    /// The organization for this request: the shared copy (read again after any change to people, positions or departments).
    /// The rows are shared between requests - read them, never change or attach them; a screen that edits the organization
    /// reads its own rows.
    /// </summary>
    public interface IOrganizationRows
    {
        Task<OrganizationRows> GetAsync();
    }

    public sealed class OrganizationRowsReader(
        OrganizationCopy copy,
        IUserRepository users,
        IPositionRepository positions,
        IDepartmentRepository departments,
        IUnitOfWork unitOfWork) : IOrganizationRows
    {
        // Untracked reads (the repositories' Where).
        public Task<OrganizationRows> GetAsync() =>
            copy.GetAsync(() => Task.FromResult(new OrganizationRows(
                users.Where(_ => true).ToList(), positions.Where(_ => true).ToList(), departments.Where(_ => true).ToList())),
                unitOfWork.InTransaction);
    }

    /// <summary>The open tasks of every running process (WorkflowStepTypes.OpenTask), as Home and the badges read them.</summary>
    public sealed class OpenTasksCopy(IDataChanges changes) : SharedCopy<List<WorkflowStep>>(changes, DataArea.Work, TimeSpan.FromSeconds(30));
}
