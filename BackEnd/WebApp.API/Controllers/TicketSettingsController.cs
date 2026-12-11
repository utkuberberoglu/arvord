using App.Application;
using App.Application.Features.Access;
using App.Application.Features.Projects;
using CleanApp.API.Controllers;
using CleanApp.API.Filters;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// Administration → Work tracking: the definitions every project shares (ticket types, priorities, statuses, link
    /// types, custom fields), each list saved whole, and the workflow templates a new project copies. Every answer is
    /// the whole page afterwards. The rules are the service's (TicketSettingsService, TicketWorkflowBook).
    /// </summary>
    [ProducesResponseType(typeof(ServiceResult<TicketSettingsDto>), StatusCodes.Status200OK)]
    [RequirePage(AppPages.TicketSettings)]
    public class TicketSettingsController(ITicketSettingsService settings) : CustomBaseController
    {
        [HttpGet]
        public async Task<IActionResult> Get() => CreateActionResult(await settings.GetAsync());

        [HttpPut("Types")]
        public async Task<IActionResult> SaveTypes(SaveDefinitionsRequest request) => CreateActionResult(await settings.SaveTypesAsync(request));

        [HttpPut("Priorities")]
        public async Task<IActionResult> SavePriorities(SaveDefinitionsRequest request) => CreateActionResult(await settings.SavePrioritiesAsync(request));

        [HttpPut("Resolutions")]
        public async Task<IActionResult> SaveResolutions(SaveDefinitionsRequest request) => CreateActionResult(await settings.SaveResolutionsAsync(request));

        [HttpPut("Statuses")]
        public async Task<IActionResult> SaveStatuses(SaveDefinitionsRequest request) => CreateActionResult(await settings.SaveStatusesAsync(request));

        /// <summary>One new status, made from a workflow editor (here or in a project's Settings): the editor puts it in its workflow.</summary>
        [HttpPost("Statuses")]
        [ProducesResponseType(typeof(ServiceResult<SettingsStatusDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> AddStatus(NewStatusRequest request) => CreateActionResult(await settings.AddStatusAsync(request));

        [HttpPut("LinkTypes")]
        public async Task<IActionResult> SaveLinkTypes(SaveDefinitionsRequest request) => CreateActionResult(await settings.SaveLinkTypesAsync(request));

        [HttpPut("Fields")]
        public async Task<IActionResult> SaveFields(SaveDefinitionsRequest request) => CreateActionResult(await settings.SaveFieldsAsync(request));

        [HttpPost("Workflows")]
        public async Task<IActionResult> AddTemplate(NewTemplateRequest request) => CreateActionResult(await settings.AddTemplateAsync(request));

        [HttpPut("Workflows/{id:guid}")]
        public async Task<IActionResult> SaveTemplate(Guid id, SaveWorkflowRequest request) => CreateActionResult(await settings.SaveTemplateAsync(id, request));

        [HttpDelete("Workflows/{id:guid}")]
        public async Task<IActionResult> DeleteTemplate(Guid id) => CreateActionResult(await settings.DeleteTemplateAsync(id));

        [HttpPut("ProjectTemplates")]
        [ProducesResponseType(typeof(ServiceResult<TicketSettingsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SaveProjectTemplates(SaveProjectTemplatesRequest request) => CreateActionResult(await settings.SaveProjectTemplatesAsync(request));

        [HttpGet("Permissions")]
        [ProducesResponseType(typeof(ServiceResult<DetailedPermissionsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Permissions([FromServices] IProjectPermissionsService permissions) => CreateActionResult(await permissions.GetDefaultsAsync());

        [HttpPut("Permissions/{permission}")]
        [ProducesResponseType(typeof(ServiceResult<DetailedPermissionsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SetPermission(string permission, SetDetailedPermissionRequest request, [FromServices] IProjectPermissionsService permissions) =>
            CreateActionResult(await permissions.SetDefaultAsync(permission, request));

        [HttpPut("Setups")]
        [ProducesResponseType(typeof(ServiceResult<TicketSettingsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SaveSetups(SaveSetupsRequest request) => CreateActionResult(await settings.SaveSetupsAsync(request));

        [HttpPut("Categories")]
        [ProducesResponseType(typeof(ServiceResult<TicketSettingsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SaveCategories(SaveDefinitionsRequest request) => CreateActionResult(await settings.SaveCategoriesAsync(request));
    }
}
