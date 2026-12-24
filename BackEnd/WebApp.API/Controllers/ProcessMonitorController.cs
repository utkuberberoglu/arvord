using App.Application;
using App.Application.Features.Access;
using App.Application.Features.ProcessMonitor;
using CleanApp.API.Controllers;
using CleanApp.API.Filters;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>Administration → Process monitor: the newest processes by view (status or trouble), how many to show, cancelling one.</summary>
    [ProducesResponseType(typeof(ServiceResult<ProcessMonitorDto>), StatusCodes.Status200OK)]
    [RequirePage(AppPages.ProcessMonitor)]
    public class ProcessMonitorController(IProcessMonitorService monitor) : CustomBaseController
    {
        [HttpGet]
        public async Task<IActionResult> Get([FromQuery] ProcessMonitorQuery query) =>
            CreateActionResult(await monitor.GetAsync(query));

        [HttpPost("{id:guid}/Cancel")]
        public async Task<IActionResult> Cancel(Guid id, [FromQuery] ProcessMonitorQuery query) =>
            CreateActionResult(await monitor.CancelAsync(id, query));
    }
}
