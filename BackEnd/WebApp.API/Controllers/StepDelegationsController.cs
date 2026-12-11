using App.Application;
using App.Application.Features.Assignments;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// Who can act on a waiting step, and giving it to someone at the moment (task page, Process monitor). Who may
    /// change it (someone who can act on it, or an administrator) is the service's.
    /// </summary>
    [ProducesResponseType(typeof(ServiceResult<StepDelegationsDto>), StatusCodes.Status200OK)]
    public class StepDelegationsController(IStepDelegationsService stepDelegations) : CustomBaseController
    {
        [HttpGet("{stepId:guid}")]
        public async Task<IActionResult> Get(Guid stepId) =>
            CreateActionResult(await stepDelegations.GetAsync(stepId));

        // The whole list the step is delegated to (people, positions, departments; empty: nobody).
        [HttpPut("{stepId:guid}")]
        public async Task<IActionResult> Set(Guid stepId, SetStepDelegationsRequest request) =>
            CreateActionResult(await stepDelegations.SetAsync(stepId, request));
    }
}
