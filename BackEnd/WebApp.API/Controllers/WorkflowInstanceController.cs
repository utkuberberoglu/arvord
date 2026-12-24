using App.Application;
using App.Application.Features.InstanceFlow;
using App.Application.Features.InstanceFlow.Dto;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    // Runtime records are written only by the workflow engine; the scaffold CRUD was removed (no unauthorized
    // reads or edits of requests). What a person may see goes through the screen services.
    public class WorkflowInstancesController(IInstanceFlowService instanceFlowService) : CustomBaseController
    {
        // Screen endpoint: the flow view of one instance in a single call.
        [HttpGet("{id}/Flow")]
        [ProducesResponseType(typeof(ServiceResult<InstanceFlowDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ServiceResult<InstanceFlowDto>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetFlow(Guid? id)
        {
            return CreateActionResult(await instanceFlowService.GetAsync(id));
        }
    }
}
