using App.Application.Features.Positions;
using App.Application.Features.Positions.Create;
using App.Application.Features.Positions.Update;
using App.Application.Features.Access;
using CleanApp.API.Controllers;
using CleanApp.API.Filters;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    // The scaffold endpoints: reading needs a signed-in person, writing the administrator. A change or a delete goes by the
    // Organization screen's rules (OrganizationService, AdminGuard), creating does not; kept so that every operation stays
    // reachable by API.
    public class PositionsController(IPositionService positionService) : CustomBaseController
    {
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            return CreateActionResult(await positionService.GetAllListAsync());
        }

        [HttpGet("{pageNumber}/{pageSize}")]
        public async Task<IActionResult> GetPagedAll(int pageNumber, int pageSize)
        {
            return CreateActionResult(await positionService.GetPageAllListAsync(pageNumber,pageSize));
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(Guid? id)
        {
            return CreateActionResult(await positionService.GetByIdAsync(id));
        }

        [HttpPost]
        [RequirePage(AppPages.Organization)] // writes are the administrator's (the Organization page's right)
        public async Task<IActionResult> Create(CreatePositionRequest request)
        {
            return CreateActionResult(await positionService.CreateAsync(request));
        }

        [HttpPut("{id}")]
        [RequirePage(AppPages.Organization)] // writes are the administrator's (the Organization page's right)
        public async Task<IActionResult> Update(Guid? id, UpdatePositionRequest request)
        {
            return CreateActionResult(await positionService.UpdateAsync(id,request));
        }

        [HttpDelete("{id}")]
        [RequirePage(AppPages.Organization)] // writes are the administrator's (the Organization page's right)
        public async Task<IActionResult> Delete(Guid? id)
        {
            return CreateActionResult(await positionService.DeleteAsync(id));
        }

        [HttpGet("Department")]
        public async Task<IActionResult> GetDepartment()
        {
            return CreateActionResult(await positionService.GetDepartmentAsync());
        }

        [HttpGet("{id}/Department")]
        public async Task<IActionResult> GetDepartment(Guid? id)
        {
            return CreateActionResult(await positionService.GetDepartmentAsync(id));
        }

        [HttpGet("InverseManagerPositionNavigation")]
        public async Task<IActionResult> GetInverseManagerPositionNavigation()
        {
            return CreateActionResult(await positionService.GetInverseManagerPositionNavigationAsync());
        }

        [HttpGet("{id}/InverseManagerPositionNavigation")]
        public async Task<IActionResult> GetInverseManagerPositionNavigation(Guid? id)
        {
            return CreateActionResult(await positionService.GetInverseManagerPositionNavigationAsync(id));
        }

        [HttpGet("ManagerPositionIdNavigation")]
        public async Task<IActionResult> GetManagerPositionIdNavigation()
        {
            return CreateActionResult(await positionService.GetManagerPositionIdNavigationAsync());
        }

        [HttpGet("{id}/ManagerPositionIdNavigation")]
        public async Task<IActionResult> GetManagerPositionIdNavigation(Guid? id)
        {
            return CreateActionResult(await positionService.GetManagerPositionIdNavigationAsync(id));
        }

        [HttpGet("Users")]
        public async Task<IActionResult> GetUsers()
        {
            return CreateActionResult(await positionService.GetUsersAsync());
        }

        [HttpGet("{id}/Users")]
        public async Task<IActionResult> GetUsers(Guid? id)
        {
            return CreateActionResult(await positionService.GetUsersAsync(id));
        }

    }
}
