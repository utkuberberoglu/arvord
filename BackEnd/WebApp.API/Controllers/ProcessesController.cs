using App.Application;
using App.Application.Features.Pages;
using App.Application.Features.ProcessMonitor;
using App.Application.Features.ProcessStart;
using App.Application.Features.Processes;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// A process as a page (the menu's Processes group): its page (the caller's list, or everyone's with workflow.view),
    /// its start form and starting it (workflow.start per process, checked by the services and the engine).
    /// </summary>
    public class ProcessesController(IProcessStartService processStartService, IProcessCodeStateService codeState, IProcessMonitorService processList) : CustomBaseController
    {
        /// <summary>The phone's Records tab: per process, how many of the caller's visible processes run and have completed.</summary>
        [HttpGet("Overview")]
        [ProducesResponseType(typeof(ServiceResult<ProcessesOverviewDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetOverview() => CreateActionResult(await processList.GetOverviewAsync());

        [HttpGet("{templateId}/Page")]
        [ProducesResponseType(typeof(ServiceResult<ProcessPageDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetPage(Guid templateId, [FromQuery] ProcessPageQuery query) =>
            CreateActionResult(await processList.GetPageAsync(templateId, query));

        /// <summary>Whether the process's latest code runs (development machine): the screens' banner asks while it compiles.</summary>
        [HttpGet("{templateId}/Code")]
        [ProducesResponseType(typeof(ServiceResult<ProcessCodeStateDto>), StatusCodes.Status200OK)]
        public IActionResult GetCode(Guid templateId) => CreateActionResult(codeState.Get(templateId));

        [HttpGet("{templateId}/StartForm")]
        [ProducesResponseType(typeof(ServiceResult<StartFormDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ServiceResult<StartFormDto>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetStartForm(Guid templateId, [FromQuery] string? fill)
        {
            // fill (from a list's button): JSON, field GUID -> value; a value that is not JSON is ignored.
            Dictionary<Guid, System.Text.Json.JsonElement>? values = null;
            if (!string.IsNullOrWhiteSpace(fill))
                try { values = System.Text.Json.JsonSerializer.Deserialize<Dictionary<Guid, System.Text.Json.JsonElement>>(fill); }
                catch (System.Text.Json.JsonException) { }
            return CreateActionResult(await processStartService.GetStartFormAsync(templateId, values));
        }

        [HttpPost("{templateId}/Instances")]
        [ProducesResponseType(typeof(ServiceResult<ProcessStartedDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ServiceResult<ProcessStartedDto>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Start(Guid templateId, StartProcessRequest request) =>
            CreateActionResult(await processStartService.StartAsync(templateId, request));

        /// <summary>The start page with the values typed so far (the process code's narrowing and computed values); nothing is saved.</summary>
        [HttpPost("{templateId}/Preview")]
        [ProducesResponseType(typeof(ServiceResult<PagePreviewDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Preview(Guid templateId, PagePreviewRequest request) =>
            CreateActionResult(await processStartService.PreviewAsync(templateId, request));

        /// <summary>A named command of the start page (the process code's [Command]); needs the right to start processes.</summary>
        [HttpPost("{templateId}/Commands/{name}")]
        [ProducesResponseType(typeof(ServiceResult<object>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Command(Guid templateId, string name, PageCallRequest request) =>
            CreateActionResult(await processStartService.CallAsync(templateId, name, request));

        /// <summary>A list of the start page (a report's) downloaded: its command's rows in the format asked for.</summary>
        [HttpPost("{templateId}/Export")]
        public async Task<IActionResult> Export(Guid templateId, App.Application.Features.Reports.ExportReportRequest request,
            [FromServices] App.Application.Features.Reports.IReportExportService reports)
        {
            return CreateFileResult(await reports.ExportPageListAsync(templateId, request));
        }

        /// <summary>The choices of a field on the start page (the process code's [Lookup]).</summary>
        [HttpPost("{templateId}/Lookups/{fieldId}")]
        [ProducesResponseType(typeof(ServiceResult<List<LookupItemDto>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Lookup(Guid templateId, Guid fieldId, PageLookupRequest request) =>
            CreateActionResult(await processStartService.LookupAsync(templateId, fieldId, request));
    }
}
