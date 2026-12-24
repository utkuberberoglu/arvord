using App.Application;
using App.Application.Features.ProcessGroups;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// The menu groups of processes (Processes → Products, Buying, …): the list (with one process's group), and an
    /// administrator's changes - add, rename, order, remove an empty group, put a process in a group. The rules are the service's.
    /// </summary>
    public class ProcessGroupsController(IProcessGroupsService groups) : CustomBaseController
    {
        [HttpGet]
        [ProducesResponseType(typeof(ServiceResult<ProcessGroupsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Get([FromQuery] Guid? process) => CreateActionResult(await groups.GetAsync(process));

        [HttpPost]
        [ProducesResponseType(typeof(ServiceResult<ProcessGroupsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Create(SaveProcessGroupRequest request) => CreateActionResult(await groups.CreateAsync(request));

        [HttpPut("{id:guid}")]
        [ProducesResponseType(typeof(ServiceResult<ProcessGroupsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Rename(Guid id, SaveProcessGroupRequest request) => CreateActionResult(await groups.RenameAsync(id, request));

        [HttpPut("Order")]
        [ProducesResponseType(typeof(ServiceResult<ProcessGroupsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Order(OrderProcessGroupsRequest request) => CreateActionResult(await groups.OrderAsync(request));

        [HttpDelete("{id:guid}")]
        [ProducesResponseType(typeof(ServiceResult<ProcessGroupsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Delete(Guid id) => CreateActionResult(await groups.DeleteAsync(id));

        [HttpPut("Process/{templateId:guid}")]
        [ProducesResponseType(typeof(ServiceResult<ProcessGroupsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SetProcessGroup(Guid templateId, SetProcessGroupRequest request) =>
            CreateActionResult(await groups.SetProcessGroupAsync(templateId, request));
    }
}
