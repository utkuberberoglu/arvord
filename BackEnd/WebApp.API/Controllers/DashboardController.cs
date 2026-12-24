using App.Application;
using App.Application.Features.Dashboard;
using App.Application.Features.Dashboard.Dto;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// One call per screen: the home screen asks for everything it shows in a single request. Only the signed-in
    /// person's own Home (GET api/Dashboard; the {userId} form stays for the web and must be the caller).
    /// </summary>
    public class DashboardController(IDashboardService dashboardService) : CustomBaseController
    {
        // Response types are declared so the OpenAPI document carries the DTOs;
        // the frontend generates its TypeScript types from that document.
        [HttpGet]
        [ProducesResponseType(typeof(ServiceResult<DashboardDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetMine()
        {
            return CreateActionResult(await dashboardService.GetForUserAsync(null));
        }

        [HttpGet("{userId}")]
        [ProducesResponseType(typeof(ServiceResult<DashboardDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ServiceResult<DashboardDto>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetForUser(Guid? userId)
        {
            return CreateActionResult(await dashboardService.GetForUserAsync(userId));
        }
    }
}
