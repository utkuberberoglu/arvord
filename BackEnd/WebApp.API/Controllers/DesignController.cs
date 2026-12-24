using App.Application;
using App.Application.Features.Access;
using App.Application.Features.Designer;
using CleanApp.API.Controllers;
using CleanApp.API.Filters;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// The process designer (Design menu). Every change answers with the whole design so the screen
    /// redraws from server state. Condition files are written only on a development machine.
    /// </summary>
    [ProducesResponseType(typeof(ServiceResult<DesignDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ServiceResult<DesignDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ServiceResult<DesignDto>), StatusCodes.Status404NotFound)]
    public class DesignController(IDesignerService designerService) : CustomBaseController
    {
        // ---- Processes

        [HttpGet("Processes")]
        [RequireDesign(DesignTarget.Any)]
        [ProducesResponseType(typeof(ServiceResult<List<DesignSummaryDto>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetProcesses() =>
            CreateActionResult(await designerService.GetProcessesAsync());

        [HttpPost("Processes")]
        [RequireDesign(DesignTarget.General)]
        public async Task<IActionResult> CreateProcess(SaveProcessRequest request) =>
            CreateActionResult(await designerService.CreateProcessAsync(request));

        [HttpGet("Processes/{id}")]
        [RequireDesign(DesignTarget.Process)]
        public async Task<IActionResult> Get(Guid id) =>
            CreateActionResult(await designerService.GetAsync(id));

        [HttpPut("Processes/{id}")]
        [RequireDesign(DesignTarget.Process)]
        public async Task<IActionResult> RenameProcess(Guid id, SaveProcessRequest request) =>
            CreateActionResult(await designerService.RenameProcessAsync(id, request));

        [HttpPost("Processes/{id}/Versions")]
        [RequireDesign(DesignTarget.Process)]
        public async Task<IActionResult> SaveVersion(Guid id) =>
            CreateActionResult(await designerService.SaveVersionAsync(id));

        // ---- Steps

        [HttpPut("Steps/{id}")]
        [RequireDesign(DesignTarget.Step)]
        public async Task<IActionResult> SaveStep(Guid id, SaveStepRequest request) =>
            CreateActionResult(await designerService.SaveStepAsync(id, request));

        [HttpDelete("Steps/{id}")]
        [RequireDesign(DesignTarget.Step)]
        public async Task<IActionResult> DeleteStep(Guid id) =>
            CreateActionResult(await designerService.DeleteStepAsync(id));

        [HttpPost("Steps/{id}/Actions")]
        [RequireDesign(DesignTarget.Step)]
        public async Task<IActionResult> AddAction(Guid id, SaveActionRequest request) =>
            CreateActionResult(await designerService.AddActionAsync(id, request));

        // ---- Scheduled starts (the start step)

        [HttpPost("Steps/{id}/Schedules")]
        [RequireDesign(DesignTarget.Step)]
        public async Task<IActionResult> AddSchedule(Guid id, AddScheduleRequest request) =>
            CreateActionResult(await designerService.AddScheduleAsync(id, request));

        [HttpDelete("Schedules/{id}")]
        [RequireDesign(DesignTarget.Schedule)]
        public async Task<IActionResult> DeleteSchedule(Guid id) =>
            CreateActionResult(await designerService.DeleteScheduleAsync(id));

        [HttpPost("Schedules/{id}/Retry")]
        [RequireDesign(DesignTarget.Schedule)]
        public async Task<IActionResult> RetrySchedule(Guid id) =>
            CreateActionResult(await designerService.RetryScheduleAsync(id));

        // ---- Sub-processes (a task step starts them and waits for them)

        [HttpPost("Steps/{id}/SubProcesses")]
        [RequireDesign(DesignTarget.Step)]
        public async Task<IActionResult> AddSubProcess(Guid id, AddSubProcessRequest request) =>
            CreateActionResult(await designerService.AddSubProcessAsync(id, request));

        [HttpDelete("SubProcesses/{id}")]
        [RequireDesign(DesignTarget.SubProcess)]
        public async Task<IActionResult> DeleteSubProcess(Guid id) =>
            CreateActionResult(await designerService.DeleteSubProcessAsync(id));

        /// <summary>The started process's start action (a start with several): one of its start step's actions; null - its one action.</summary>
        [HttpPut("SubProcesses/{id}/StartAction")]
        [RequireDesign(DesignTarget.SubProcess)]
        public async Task<IActionResult> SetSubProcessStart(Guid id, SetSubProcessStartRequest request) =>
            CreateActionResult(await designerService.SetSubProcessStartAsync(id, request));

        /// <summary>The action the step takes by itself once its sub-processes have all finished; null - a person acts.</summary>
        [HttpPut("Steps/{id}/SubProcessesDone")]
        [RequireDesign(DesignTarget.Step)]
        public async Task<IActionResult> SetSubProcessesDone(Guid id, SetSubProcessesDoneRequest request) =>
            CreateActionResult(await designerService.SetSubProcessesDoneAsync(id, request));

        /// <summary>Development only: writes the sub-process's start forms code once (how many start, with what).</summary>
        [HttpPost("SubProcesses/{id}/Code")]
        [RequireDesign(DesignTarget.SubProcess)]
        [ProducesResponseType(typeof(ServiceResult<ConditionFileDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> AddSubProcessCode(Guid id) =>
            CreateActionResult(await designerService.AddSubProcessCodeAsync(id));

        [HttpPost("SubProcesses/{id}/Code/Open")]
        [RequireDesign(DesignTarget.SubProcess)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public IActionResult OpenSubProcessCode(Guid id, OpenConditionRequest request) =>
            CreateActionResult(designerService.OpenSubProcessCode(id, request));

        // ---- Actions

        [HttpPut("Actions/{id}")]
        [RequireDesign(DesignTarget.Action)]
        public async Task<IActionResult> RenameAction(Guid id, SaveActionRequest request) =>
            CreateActionResult(await designerService.RenameActionAsync(id, request));

        [HttpDelete("Actions/{id}")]
        [RequireDesign(DesignTarget.Action)]
        public async Task<IActionResult> DeleteAction(Guid id) =>
            CreateActionResult(await designerService.DeleteActionAsync(id));

        [HttpPost("Actions/{id}/Paths")]
        [RequireDesign(DesignTarget.Action)]
        public async Task<IActionResult> AddPath(Guid id, AddPathRequest request) =>
            CreateActionResult(await designerService.AddPathAsync(id, request));

        // ---- Paths

        [HttpPut("Paths/{id}")]
        [RequireDesign(DesignTarget.Path)]
        public async Task<IActionResult> MovePath(Guid id, MovePathRequest request) =>
            CreateActionResult(await designerService.MovePathAsync(id, request));

        [HttpDelete("Paths/{id}")]
        [RequireDesign(DesignTarget.Path)]
        public async Task<IActionResult> DeletePath(Guid id) =>
            CreateActionResult(await designerService.DeletePathAsync(id));

        [HttpPost("Paths/{id}/Condition")]
        [RequireDesign(DesignTarget.Path)]
        [ProducesResponseType(typeof(ServiceResult<ConditionFileDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> AddCondition(Guid id) =>
            CreateActionResult(await designerService.AddConditionAsync(id));

        // A step's enter / exit code (SDK 1.10): kind is "enter" or "exit".
        [HttpPost("Steps/{id}/Code/{kind}")]
        [RequireDesign(DesignTarget.Step)]
        [ProducesResponseType(typeof(ServiceResult<ConditionFileDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> AddStepCode(Guid id, string kind) =>
            CreateActionResult(await designerService.AddStepCodeAsync(id, kind));

        [HttpPost("Steps/{id}/Code/{kind}/Open")]
        [RequireDesign(DesignTarget.Step)]
        public IActionResult OpenStepCode(Guid id, string kind, OpenConditionRequest request) =>
            CreateActionResult(designerService.OpenStepCode(id, kind, request));

        // An action's own [Action] code (2026-12-01): written once (Saves/On<Step><Action>.cs), or the file that binds it.
        [HttpPost("Actions/{id}/Code")]
        [RequireDesign(DesignTarget.Action)]
        [ProducesResponseType(typeof(ServiceResult<ConditionFileDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> AddActionCode(Guid id) =>
            CreateActionResult(await designerService.AddActionCodeAsync(id));

        [HttpPost("Actions/{id}/Code/Open")]
        [RequireDesign(DesignTarget.Action)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public IActionResult OpenActionCode(Guid id, OpenConditionRequest request) =>
            CreateActionResult(designerService.OpenActionCode(id, request));

        /// <summary>
        /// Development only: "Remove condition" - deletes the path's condition file while it is still the skeleton the designer
        /// wrote and holds nothing else (refused otherwise: a condition changed by hand is removed in the editor).
        /// </summary>
        [HttpDelete("Paths/{id}/Condition")]
        [RequireDesign(DesignTarget.Path)]
        [ProducesResponseType(typeof(ServiceResult<DesignDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> RemoveCondition(Guid id) =>
            CreateActionResult(await designerService.RemoveConditionAsync(id));

        /// <summary>Development only: opens the path's condition file in an editor on this machine.</summary>
        [HttpPost("Paths/{id}/Condition/Open")]
        [RequireDesign(DesignTarget.Path)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public IActionResult OpenCondition(Guid id, OpenConditionRequest request) =>
            CreateActionResult(designerService.OpenCondition(id, request));
    }
}
