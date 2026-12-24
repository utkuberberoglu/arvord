using App.Application;
using App.Application.Features.Users;
using App.Application.Features.Users.Create;
using App.Application.Features.Users.Dto;
using App.Application.Features.Users.Update;
using App.Application.Features.Access;
using CleanApp.API.Controllers;
using CleanApp.API.Filters;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    // The scaffold endpoints: reading needs a signed-in person, writing the administrator. A change or a delete goes by the
    // Organization screen's rules (OrganizationService, AdminGuard), creating does not; kept so that every operation stays
    // reachable by API.
    public class UsersController(IUserService userService) : CustomBaseController
    {
        [HttpGet]
        [ProducesResponseType(typeof(ServiceResult<List<UserDto>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAll()
        {
            return CreateActionResult(await userService.GetAllListAsync());
        }

        [HttpGet("{pageNumber}/{pageSize}")]
        public async Task<IActionResult> GetPagedAll(int pageNumber, int pageSize)
        {
            return CreateActionResult(await userService.GetPageAllListAsync(pageNumber,pageSize));
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(Guid? id)
        {
            return CreateActionResult(await userService.GetByIdAsync(id));
        }

        [HttpPost]
        [RequirePage(AppPages.Organization)] // writes are the administrator's (the Organization page's right)
        public async Task<IActionResult> Create(CreateUserRequest request)
        {
            return CreateActionResult(await userService.CreateAsync(request));
        }

        [HttpPut("{id}")]
        [RequirePage(AppPages.Organization)] // writes are the administrator's (the Organization page's right)
        public async Task<IActionResult> Update(Guid? id, UpdateUserRequest request)
        {
            return CreateActionResult(await userService.UpdateAsync(id,request));
        }

        [HttpDelete("{id}")]
        [RequirePage(AppPages.Organization)] // writes are the administrator's (the Organization page's right)
        public async Task<IActionResult> Delete(Guid? id)
        {
            return CreateActionResult(await userService.DeleteAsync(id));
        }

        [HttpGet("Departments")]
        public async Task<IActionResult> GetDepartments()
        {
            return CreateActionResult(await userService.GetDepartmentsAsync());
        }

        [HttpGet("{id}/Departments")]
        public async Task<IActionResult> GetDepartments(Guid? id)
        {
            return CreateActionResult(await userService.GetDepartmentsAsync(id));
        }

        [HttpGet("Position")]
        public async Task<IActionResult> GetPosition()
        {
            return CreateActionResult(await userService.GetPositionAsync());
        }

        [HttpGet("{id}/Position")]
        public async Task<IActionResult> GetPosition(Guid? id)
        {
            return CreateActionResult(await userService.GetPositionAsync(id));
        }

    }
}
