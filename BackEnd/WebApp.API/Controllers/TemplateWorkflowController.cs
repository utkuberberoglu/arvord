using App.Application.Features.Access;
using App.Application.Features.TemplateWorkflows;
using App.Application.Features.TemplateWorkflows.Create;
using App.Application.Features.TemplateWorkflows.Update;
using CleanApp.API.Controllers;
using CleanApp.API.Filters;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    // The scaffold endpoints of a process's row: kept so that every operation stays reachable by API, but only for who may
    // design (workflow.design: the process's own rule, the general one for a new process; an administrator always).
    // A list needs at least one process to design and holds only those.
    public class TemplateWorkflowsController(ITemplateWorkflowService templateWorkflowService) : CustomBaseController
    {
        [HttpGet]
        [RequireDesign(DesignTarget.Any)]
        public async Task<IActionResult> GetAll()
        {
            return CreateActionResult(await templateWorkflowService.GetAllListAsync());
        }

        [HttpGet("{pageNumber}/{pageSize}")]
        [RequireDesign(DesignTarget.Any)]
        public async Task<IActionResult> GetPagedAll(int pageNumber, int pageSize)
        {
            return CreateActionResult(await templateWorkflowService.GetPageAllListAsync(pageNumber,pageSize));
        }

        [HttpGet("{id}")]
        [RequireDesign(DesignTarget.Process)]
        public async Task<IActionResult> GetById(Guid? id)
        {
            return CreateActionResult(await templateWorkflowService.GetByIdAsync(id));
        }

        [HttpPost]
        [RequireDesign(DesignTarget.General)]
        public async Task<IActionResult> Create(CreateTemplateWorkflowRequest request)
        {
            return CreateActionResult(await templateWorkflowService.CreateAsync(request));
        }

        [HttpPut("{id}")]
        [RequireDesign(DesignTarget.Process)]
        public async Task<IActionResult> Update(Guid? id, UpdateTemplateWorkflowRequest request)
        {
            return CreateActionResult(await templateWorkflowService.UpdateAsync(id,request));
        }

        [HttpDelete("{id}")]
        [RequireDesign(DesignTarget.Process)]
        public async Task<IActionResult> Delete(Guid? id)
        {
            return CreateActionResult(await templateWorkflowService.DeleteAsync(id));
        }

        [HttpGet("TemplateWorkflowSteps")]
        [RequireDesign(DesignTarget.Any)]
        public async Task<IActionResult> GetTemplateWorkflowSteps()
        {
            return CreateActionResult(await templateWorkflowService.GetTemplateWorkflowStepsAsync());
        }

        [HttpGet("{id}/TemplateWorkflowSteps")]
        [RequireDesign(DesignTarget.Process)]
        public async Task<IActionResult> GetTemplateWorkflowSteps(Guid? id)
        {
            return CreateActionResult(await templateWorkflowService.GetTemplateWorkflowStepsAsync(id));
        }

    }
}
