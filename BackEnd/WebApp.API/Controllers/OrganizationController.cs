using App.Application;
using App.Application.Features.Organization;
using App.Application.Features.Organization.Dto;
using App.Application.Features.Access;
using CleanApp.API.Controllers;
using CleanApp.API.Filters;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// Organization screen. Every change returns the whole (small) organization so the screen
    /// re-renders from server state without a second request. Delete deactivates the row.
    /// </summary>
    [ProducesResponseType(typeof(ServiceResult<OrganizationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ServiceResult<OrganizationDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ServiceResult<OrganizationDto>), StatusCodes.Status404NotFound)]
    [RequirePage(AppPages.Organization)]
    public class OrganizationController(IOrganizationService organizationService) : CustomBaseController
    {
        [HttpGet]
        public async Task<IActionResult> Get() =>
            CreateActionResult(await organizationService.GetAsync());

        // ---- Departments

        [HttpPost("Departments")]
        public async Task<IActionResult> CreateDepartment(SaveDepartmentRequest request) =>
            CreateActionResult(await organizationService.CreateDepartmentAsync(request));

        [HttpPut("Departments/{id}")]
        public async Task<IActionResult> UpdateDepartment(Guid id, SaveDepartmentRequest request) =>
            CreateActionResult(await organizationService.UpdateDepartmentAsync(id, request));

        [HttpDelete("Departments/{id}")]
        public async Task<IActionResult> DeleteDepartment(Guid id) =>
            CreateActionResult(await organizationService.DeleteDepartmentAsync(id));

        [HttpPut("Departments/{id}/RemoveFromChart")]
        public async Task<IActionResult> RemoveDepartmentFromChart(Guid id) =>
            CreateActionResult(await organizationService.RemoveDepartmentFromChartAsync(id));

        [HttpPut("Departments/{id}/Restore")]
        public async Task<IActionResult> RestoreDepartment(Guid id) =>
            CreateActionResult(await organizationService.RestoreDepartmentAsync(id));

        // ---- Positions

        [HttpPost("Positions")]
        public async Task<IActionResult> CreatePosition(SavePositionRequest request) =>
            CreateActionResult(await organizationService.CreatePositionAsync(request));

        [HttpPut("Positions/{id}")]
        public async Task<IActionResult> UpdatePosition(Guid id, SavePositionRequest request) =>
            CreateActionResult(await organizationService.UpdatePositionAsync(id, request));

        [HttpDelete("Positions/{id}")]
        public async Task<IActionResult> DeletePosition(Guid id) =>
            CreateActionResult(await organizationService.DeletePositionAsync(id));

        [HttpPut("Positions/{id}/RemoveFromChart")]
        public async Task<IActionResult> RemovePositionFromChart(Guid id) =>
            CreateActionResult(await organizationService.RemovePositionFromChartAsync(id));

        [HttpPut("Positions/{id}/Restore")]
        public async Task<IActionResult> RestorePosition(Guid id) =>
            CreateActionResult(await organizationService.RestorePositionAsync(id));

        [HttpPut("Positions/{id}/Manager")]
        public async Task<IActionResult> SetPositionManager(Guid id, SetPositionManagerRequest request) =>
            CreateActionResult(await organizationService.SetPositionManagerAsync(id, request));

        [HttpPut("Positions/{id}/Department")]
        public async Task<IActionResult> SetPositionDepartment(Guid id, SetPositionDepartmentRequest request) =>
            CreateActionResult(await organizationService.SetPositionDepartmentAsync(id, request));

        // ---- People

        [HttpPost("Users")]
        public async Task<IActionResult> CreateUser(SaveUserRequest request) =>
            CreateActionResult(await organizationService.CreateUserAsync(request));

        [HttpPut("Users/{id}")]
        public async Task<IActionResult> UpdateUser(Guid id, SaveUserRequest request) =>
            CreateActionResult(await organizationService.UpdateUserAsync(id, request));

        [HttpDelete("Users/{id}")]
        public async Task<IActionResult> DeleteUser(Guid id) =>
            CreateActionResult(await organizationService.DeleteUserAsync(id));

        [HttpPut("Users/{id}/Restore")]
        public async Task<IActionResult> RestoreUser(Guid id) =>
            CreateActionResult(await organizationService.RestoreUserAsync(id));

        [HttpPut("Users/{id}/Position")]
        public async Task<IActionResult> MoveUser(Guid id, MoveUserRequest request) =>
            CreateActionResult(await organizationService.MoveUserAsync(id, request));
    }
}
