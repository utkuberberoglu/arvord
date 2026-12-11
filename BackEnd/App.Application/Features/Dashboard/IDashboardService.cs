using App.Application.Features.Dashboard.Dto;

namespace App.Application.Features.Dashboard
{
    public interface IDashboardService
    {
        Task<ServiceResult<DashboardDto>> GetForUserAsync(Guid? userId);

        /// <summary>The steps waiting for the caller, as Home lists them (PendingSteps) - without the rest of Home.</summary>
        Task<ServiceResult<List<PendingStepDto>>> WaitingAsync();
    }
}
