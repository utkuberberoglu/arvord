using App.Application;
using App.Application.Features.Access;
using App.Application.Features.Audit;
using CleanApp.API.Controllers;
using CleanApp.API.Filters;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>Administration → Audit log: who changed what in the administration, when (read only; nothing changes an entry).</summary>
    [ProducesResponseType(typeof(ServiceResult<AuditDto>), StatusCodes.Status200OK)]
    [RequirePage(AppPages.Audit)]
    public class AuditController(IAuditService audit) : CustomBaseController
    {
        [HttpGet]
        public async Task<IActionResult> Get([FromQuery] AuditQuery query) => CreateActionResult(await audit.GetAsync(query));
    }
}
