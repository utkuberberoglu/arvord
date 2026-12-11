using App.Application;
using App.Application.Features.CodeHosts;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// The code host's hooks (2026-12-10, README "To do" 6 G): GitHub, GitLab or Azure DevOps sends each push and pull / merge request
    /// here. Anonymous - the host signs with the secret Company settings shows, and CodeHostService checks it on the body as it came.
    /// </summary>
    public class CodeHostController(ICodeHostService codeHost) : CustomBaseController
    {
        // A host's push can be large; 25 MB is GitHub's own limit for a hook.
        private const long MostBytes = 25 * 1024 * 1024;

        [HttpPost("Hook")]
        [AllowAnonymous]
        [RequestSizeLimit(MostBytes)]
        [ProducesResponseType(typeof(ServiceResult<CodeHookDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Hook()
        {
            using var body = new MemoryStream();
            await Request.Body.CopyToAsync(body, HttpContext.RequestAborted);
            var headers = Request.Headers.ToDictionary(h => h.Key, h => h.Value.ToString(), StringComparer.OrdinalIgnoreCase);
            return CreateActionResult(await codeHost.ReceiveAsync(new CodeHostHook(headers, body.ToArray())));
        }
    }
}
