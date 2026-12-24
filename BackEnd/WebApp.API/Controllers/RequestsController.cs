using App.Application;
using App.Application.Features.InstanceFlow;
using App.Application.Features.InstanceFlow.Dto;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>A request found by its number (WorkflowInstances.RequestNumber), under the same read rule as its flow page.</summary>
    public class RequestsController(IInstanceFlowService instanceFlowService) : CustomBaseController
    {
        [HttpGet("{number:long}")]
        [ProducesResponseType(typeof(ServiceResult<InstanceFlowDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ServiceResult<InstanceFlowDto>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Get(long number) => CreateActionResult(await instanceFlowService.GetByNumberAsync(number));
    }
}
