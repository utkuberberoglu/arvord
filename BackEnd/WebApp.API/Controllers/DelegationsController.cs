using App.Application;
using App.Application.Features.Delegations;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// Delegations: the person's own page (all=false: what they gave and received) and the administrators'
    /// tab (all=true: everyone's). Every change answers the same screen again. Who may do what is the service's.
    /// </summary>
    [ProducesResponseType(typeof(ServiceResult<DelegationsDto>), StatusCodes.Status200OK)]
    public class DelegationsController(IDelegationsService delegations) : CustomBaseController
    {
        [HttpGet]
        public async Task<IActionResult> Get([FromQuery] bool all) =>
            CreateActionResult(await delegations.GetAsync(all));

        [HttpPost]
        public async Task<IActionResult> Create(CreateDelegationRequest request, [FromQuery] bool all) =>
            CreateActionResult(await delegations.CreateAsync(request, all));

        [HttpPost("{id:guid}/End")]
        public async Task<IActionResult> End(Guid id, [FromQuery] bool all) =>
            CreateActionResult(await delegations.EndAsync(id, all));

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Remove(Guid id, [FromQuery] bool all) =>
            CreateActionResult(await delegations.RemoveAsync(id, all));
    }
}
