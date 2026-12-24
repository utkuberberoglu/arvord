using App.Application.Contracts.Persistence;
using App.Application.Features.Processes;
using App.Application.Texts;

namespace App.Application.Features.Access
{
    /// <summary>
    /// There is always at least one administrator (user decision 2026-10-04). The one place for it: a change that
    /// could take the last one away (a permission rule, a person or position or department deleted or moved, an
    /// administrator named or not) is saved through here - in a transaction, checked after it, kept only when an
    /// active person is still an administrator, otherwise undone.
    /// </summary>
    public interface IAdminGuard
    {
        /// <summary>Saves the pending changes; null when done, the problem when they would leave no administrator (nothing is saved).</summary>
        Task<string?> SaveAsync();
    }

    public class AdminGuard(
        IUnitOfWork unitOfWork,
        IProcessDataStore database,
        IPermissionResolver permissionResolver,
        IUserRepository userRepository) : IAdminGuard
    {
        public static string NoAdministratorLeft => Text.Of("access.noAdministratorLeft");

        public async Task<string?> SaveAsync()
        {
            await using var transaction = await database.BeginAsync();
            await unitOfWork.SaveChangesAsync();
            var grants = await permissionResolver.LoadAsync();
            if (!(await userRepository.GetAllAsync()).Any(u => !u.Isdeleted && grants.Has(u, PermissionCodes.Admin)))
                return NoAdministratorLeft; // not committed: undone when the transaction is disposed
            await transaction.CommitAsync();
            return null;
        }
    }
}
