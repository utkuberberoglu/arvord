using App.Application;
using App.Application.Features.Access;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// Administration → Permissions: the rules of the pages, of each process and of each project (who is named, and
    /// who is left out), a process's or project's own rule or the general one, and checking one person. Who may open
    /// it is the service's (user decision 2026-10-30): an administrator everything, someone who administers a project
    /// only that project's rules; who may change the administrator rule, and that one always stays, is the service's too.
    /// </summary>
    public class PermissionsController(IPermissionsService permissions) : CustomBaseController
    {
        [HttpGet]
        [ProducesResponseType(typeof(ServiceResult<PermissionsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Get() => CreateActionResult(await permissions.GetAsync());

        [HttpGet("Rule")]
        [ProducesResponseType(typeof(ServiceResult<RuleDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetRule([FromQuery] string code, [FromQuery] Guid? process, [FromQuery] Guid? project) =>
            CreateActionResult(await permissions.GetRuleAsync(new RuleKey(code, process, project)));

        [HttpPut("Rule/Exceptions")]
        [ProducesResponseType(typeof(ServiceResult<RuleDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SetException(SetRuleExceptionRequest request) =>
            CreateActionResult(await permissions.SetExceptionAsync(request));

        [HttpDelete("Rule/Exceptions")]
        [ProducesResponseType(typeof(ServiceResult<RuleDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> RemoveException([FromQuery] string code, [FromQuery] Guid? process, [FromQuery] Guid? project,
            [FromQuery] string level, [FromQuery] Guid id) =>
            CreateActionResult(await permissions.RemoveExceptionAsync(new RuleKey(code, process, project), level, id));

        [HttpPost("Rule/Own")]
        [ProducesResponseType(typeof(ServiceResult<RuleDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GiveOwnRule(RuleKey key) =>
            CreateActionResult(await permissions.GiveOwnRuleAsync(key));

        [HttpDelete("Rule/Own")]
        [ProducesResponseType(typeof(ServiceResult<RuleDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> UseGeneralRule([FromQuery] string code, [FromQuery] Guid? process, [FromQuery] Guid? project) =>
            CreateActionResult(await permissions.UseGeneralRuleAsync(new RuleKey(code, process, project)));

        [HttpGet("Check")]
        [ProducesResponseType(typeof(ServiceResult<PermissionCheckDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Check([FromQuery] Guid userId, [FromQuery] string code, [FromQuery] Guid? process, [FromQuery] Guid? project) =>
            CreateActionResult(await permissions.CheckAsync(userId, new RuleKey(code, process, project)));
    }
}
