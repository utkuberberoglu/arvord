using App.Application;
using App.Application.Features.Pages;
using App.Application.Features.Tasks;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>A task page and acting on it. Who may act is decided by the assignment rule (checked by the engine).</summary>
    public class TasksController(ITaskService taskService) : CustomBaseController
    {
        [HttpGet("{stepId}")]
        [ProducesResponseType(typeof(ServiceResult<TaskDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ServiceResult<TaskDto>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Get(Guid stepId) =>
            CreateActionResult(await taskService.GetAsync(stepId));

        /// <summary>
        /// A process's page, opened from any list (user decision 2026-11-15): the caller's task in it, else the task it waits
        /// on, else its last step done. By its Id (?id=) or its number (?no=).
        /// </summary>
        [HttpGet("Process")]
        [ProducesResponseType(typeof(ServiceResult<TaskDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ServiceResult<TaskDto>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Process([FromQuery] Guid? id, [FromQuery] long? no) =>
            CreateActionResult(await taskService.GetForProcessAsync(id, no));

        /// <summary>What a phone shows for this task's push notification.</summary>
        [HttpGet("{stepId}/Notice")]
        [ProducesResponseType(typeof(ServiceResult<TaskNoticeDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Notice(Guid stepId) =>
            CreateActionResult(await taskService.NoticeAsync(stepId));

        [HttpPost("{stepId}/Actions")]
        [ProducesResponseType(typeof(ServiceResult<TaskActedDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ServiceResult<TaskActedDto>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Act(Guid stepId, ActOnTaskRequest request) =>
            CreateActionResult(await taskService.ActAsync(stepId, request));

        /// <summary>The task page with the values typed so far (the process code's narrowing and computed values); nothing is saved.</summary>
        [HttpPost("{stepId}/Preview")]
        [ProducesResponseType(typeof(ServiceResult<PagePreviewDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Preview(Guid stepId, PagePreviewRequest request) =>
            CreateActionResult(await taskService.PreviewAsync(stepId, request));

        /// <summary>A named command of the task page (the process code's [Command]); only who may act on the task.</summary>
        [HttpPost("{stepId}/Commands/{name}")]
        [ProducesResponseType(typeof(ServiceResult<object>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Command(Guid stepId, string name, PageCallRequest request) =>
            CreateActionResult(await taskService.CallAsync(stepId, name, request));

        /// <summary>The choices of a field on the task page (the process code's [Lookup]).</summary>
        [HttpPost("{stepId}/Lookups/{fieldId}")]
        [ProducesResponseType(typeof(ServiceResult<List<LookupItemDto>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Lookup(Guid stepId, Guid fieldId, PageLookupRequest request) =>
            CreateActionResult(await taskService.LookupAsync(stepId, fieldId, request));
    }
}
