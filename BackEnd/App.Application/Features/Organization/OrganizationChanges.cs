using App.Application.Features.Organization.Dto;
using App.Application.Features.Processes;
using System.Net;

namespace App.Application.Features.Organization
{
    /// <summary>
    /// A change of the scaffold endpoints (Users, Positions, Departments) made the Organization screen's way: its own
    /// operations (OrganizationService - its checks, the administrator guard) one after another in one transaction, kept
    /// only when every one holds. A step that is null is skipped.
    /// </summary>
    public static class OrganizationChanges
    {
        public static async Task<ServiceResult> RunAsync(IProcessDataStore database, params Func<Task<ServiceResult<OrganizationDto>>>?[] steps)
        {
            await using var transaction = await database.BeginAsync();
            foreach (var step in steps)
                if (step is not null && await step() is { IsFail: true } failed)
                    return ServiceResult.Of(failed); // not committed: undone
            await transaction.CommitAsync();
            return ServiceResult.Success(HttpStatusCode.NoContent);
        }
    }
}
