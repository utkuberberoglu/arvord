using App.Application.Features.InstanceFlow.Dto;

namespace App.Application.Features.InstanceFlow
{
    public interface IInstanceFlowService
    {
        Task<ServiceResult<InstanceFlowDto>> GetAsync(Guid? instanceId);

        /// <summary>The same view found by the request number people type (the same read rule).</summary>
        Task<ServiceResult<InstanceFlowDto>> GetByNumberAsync(long requestNumber);
    }
}
