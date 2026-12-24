using App.Application;
using App.Application.Features.Projects;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// A project's sprint (work tracking), by its Id: naming it, starting it, completing it (its unfinished tickets
    /// move on), removing one that has not started. Only someone who administers the project (BacklogService asks
    /// ProjectAccess). A sprint is made in its project: POST api/Projects/{code}/Sprints. Each write answers with the
    /// project's backlog as it is afterwards.
    /// </summary>
    public class SprintsController(IBacklogService backlog) : CustomBaseController
    {
        [HttpPut("{id:guid}")]
        [ProducesResponseType(typeof(ServiceResult<BacklogDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Save(Guid id, SaveSprintRequest request) => CreateActionResult(await backlog.SaveSprintAsync(id, request));

        [HttpDelete("{id:guid}")]
        [ProducesResponseType(typeof(ServiceResult<BacklogDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Delete(Guid id) => CreateActionResult(await backlog.DeleteSprintAsync(id));

        [HttpPost("{id:guid}/Start")]
        [ProducesResponseType(typeof(ServiceResult<BacklogDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Start(Guid id, SaveSprintRequest request) => CreateActionResult(await backlog.StartSprintAsync(id, request));

        [HttpGet("{id:guid}/CompleteForm")]
        [ProducesResponseType(typeof(ServiceResult<SprintCompleteFormDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> CompleteForm(Guid id) => CreateActionResult(await backlog.GetCompleteFormAsync(id));

        [HttpPost("{id:guid}/Complete")]
        [ProducesResponseType(typeof(ServiceResult<BacklogDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Complete(Guid id, CompleteSprintRequest request) => CreateActionResult(await backlog.CompleteSprintAsync(id, request));
    }
}
