using App.Application.Features.Departments;
using App.Application.Features.Departments.Create;
using App.Application.Features.Departments.Update;
using App.Application.Features.Access;
using CleanApp.API.Controllers;
using CleanApp.API.Filters;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    // The scaffold endpoints: reading needs a signed-in person, writing the administrator. A change or a delete goes by the
    // Organization screen's rules (OrganizationService, AdminGuard), creating does not; kept so that every operation stays
    // reachable by API.
    public class DepartmentsController(IDepartmentService departmentService) : CustomBaseController
    {
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            return CreateActionResult(await departmentService.GetAllListAsync());
        }

        [HttpGet("{pageNumber}/{pageSize}")]
        public async Task<IActionResult> GetPagedAll(int pageNumber, int pageSize)
        {
            return CreateActionResult(await departmentService.GetPageAllListAsync(pageNumber,pageSize));
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(Guid? id)
        {
            return CreateActionResult(await departmentService.GetByIdAsync(id));
        }

        [HttpPost]
        [RequirePage(AppPages.Organization)] // writes are the administrator's (the Organization page's right)
        public async Task<IActionResult> Create(CreateDepartmentRequest request)
        {
            return CreateActionResult(await departmentService.CreateAsync(request));
        }

        [HttpPut("{id}")]
        [RequirePage(AppPages.Organization)] // writes are the administrator's (the Organization page's right)
        public async Task<IActionResult> Update(Guid? id, UpdateDepartmentRequest request)
        {
            return CreateActionResult(await departmentService.UpdateAsync(id,request));
        }

        [HttpDelete("{id}")]
        [RequirePage(AppPages.Organization)] // writes are the administrator's (the Organization page's right)
        public async Task<IActionResult> Delete(Guid? id)
        {
            return CreateActionResult(await departmentService.DeleteAsync(id));
        }

        [HttpGet("User")]
        public async Task<IActionResult> GetUser()
        {
            return CreateActionResult(await departmentService.GetUserAsync());
        }

        [HttpGet("{id}/User")]
        public async Task<IActionResult> GetUser(Guid? id)
        {
            return CreateActionResult(await departmentService.GetUserAsync(id));
        }

        [HttpGet("InverseParentDepartmentNavigation")]
        public async Task<IActionResult> GetInverseParentDepartmentNavigation()
        {
            return CreateActionResult(await departmentService.GetInverseParentDepartmentNavigationAsync());
        }

        [HttpGet("{id}/InverseParentDepartmentNavigation")]
        public async Task<IActionResult> GetInverseParentDepartmentNavigation(Guid? id)
        {
            return CreateActionResult(await departmentService.GetInverseParentDepartmentNavigationAsync(id));
        }

        [HttpGet("ParentDepartmentIdNavigation")]
        public async Task<IActionResult> GetParentDepartmentIdNavigation()
        {
            return CreateActionResult(await departmentService.GetParentDepartmentIdNavigationAsync());
        }

        [HttpGet("{id}/ParentDepartmentIdNavigation")]
        public async Task<IActionResult> GetParentDepartmentIdNavigation(Guid? id)
        {
            return CreateActionResult(await departmentService.GetParentDepartmentIdNavigationAsync(id));
        }

        [HttpGet("Positions")]
        public async Task<IActionResult> GetPositions()
        {
            return CreateActionResult(await departmentService.GetPositionsAsync());
        }

        [HttpGet("{id}/Positions")]
        public async Task<IActionResult> GetPositions(Guid? id)
        {
            return CreateActionResult(await departmentService.GetPositionsAsync(id));
        }

    }
}
