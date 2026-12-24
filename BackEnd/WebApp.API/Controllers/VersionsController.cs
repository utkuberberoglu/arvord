using App.Application;
using App.Application.Features.Versions;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>A process's state and saved versions: the list, its state and version (administrators), and a version's page style.</summary>
    public class VersionsController(IVersionAdminService versionAdmin, IDesignVersions versions) : CustomBaseController
    {
        [HttpGet("Process/{templateId:guid}")]
        [ProducesResponseType(typeof(ServiceResult<ProcessVersionsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Get(Guid templateId) => CreateActionResult(await versionAdmin.GetAsync(templateId));

        [HttpPut("Process/{templateId:guid}/State")]
        [ProducesResponseType(typeof(ServiceResult<ProcessVersionsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SetState(Guid templateId, SetProcessStateRequest request) =>
            CreateActionResult(await versionAdmin.SetStateAsync(templateId, request));

        // The page style a version keeps (ProcessDesign.StyleUrl); design, not request data. A version never
        // changes, so the browser may keep it. Open without a sign-in like the live pages' styles: a <link> sends no
        // access token, and a style is not a secret.
        [HttpGet("{versionId:guid}/Pages/{page}/page.css")]
        [Microsoft.AspNetCore.Authorization.AllowAnonymous]
        [ResponseCache(Duration = 31536000)]
        public async Task<IActionResult> GetStyle(Guid versionId, string page)
        {
            var version = await versions.FindAsync(versionId);
            Guid? step = page == "shared" ? null : Guid.TryParse(page, out var id) ? id : Guid.Empty;
            var css = version is null ? null : VersionContent.Parse(version.Content).Pages.FirstOrDefault(p => p.Step == step)?.Css;
            return css is null ? NotFound() : Content(css, "text/css");
        }
    }
}
