using App.Application.Features.TemplateWorkflowSteps;
using App.Application.Features.TemplateWorkflowSteps.Create;
using App.Application.Features.TemplateWorkflowSteps.Update;
using App.Application.Features.Access;
using CleanApp.API.Controllers;
using CleanApp.API.Filters;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    // The scaffold endpoints of a process's steps: kept so that every operation stays reachable by API, but only for who
    // may design the step's process (workflow.design; the service checks the process a request names). A list needs at
    // least one process to design and holds only its steps; a delete follows the designer's rules.
    public class TemplateWorkflowStepsController(ITemplateWorkflowStepService templateWorkflowStepService) : CustomBaseController
    {
        [HttpGet]
        [RequireDesign(DesignTarget.Any)]
        public async Task<IActionResult> GetAll()
        {
            return CreateActionResult(await templateWorkflowStepService.GetAllListAsync());
        }

        [HttpGet("{pageNumber}/{pageSize}")]
        [RequireDesign(DesignTarget.Any)]
        public async Task<IActionResult> GetPagedAll(int pageNumber, int pageSize)
        {
            return CreateActionResult(await templateWorkflowStepService.GetPageAllListAsync(pageNumber,pageSize));
        }

        [HttpGet("{id}")]
        [RequireDesign(DesignTarget.Step)]
        public async Task<IActionResult> GetById(Guid? id)
        {
            return CreateActionResult(await templateWorkflowStepService.GetByIdAsync(id));
        }

        [HttpPost]
        public async Task<IActionResult> Create(CreateTemplateWorkflowStepRequest request)
        {
            return CreateActionResult(await templateWorkflowStepService.CreateAsync(request));
        }

        [HttpPut("{id}")]
        [RequireDesign(DesignTarget.Step)]
        public async Task<IActionResult> Update(Guid? id, UpdateTemplateWorkflowStepRequest request)
        {
            return CreateActionResult(await templateWorkflowStepService.UpdateAsync(id,request));
        }

        [HttpDelete("{id}")]
        [RequireDesign(DesignTarget.Step)]
        public async Task<IActionResult> Delete(Guid? id)
        {
            return CreateActionResult(await templateWorkflowStepService.DeleteAsync(id));
        }

        [HttpGet("TemplateWorkflowStepActions")]
        [RequireDesign(DesignTarget.Any)]
        public async Task<IActionResult> GetTemplateWorkflowStepActions()
        {
            return CreateActionResult(await templateWorkflowStepService.GetTemplateWorkflowStepActionsAsync());
        }

        [HttpGet("{id}/TemplateWorkflowStepActions")]
        [RequireDesign(DesignTarget.Step)]
        public async Task<IActionResult> GetTemplateWorkflowStepActions(Guid? id)
        {
            return CreateActionResult(await templateWorkflowStepService.GetTemplateWorkflowStepActionsAsync(id));
        }

        [HttpGet("TemplateWorkflow")]
        [RequireDesign(DesignTarget.Any)]
        public async Task<IActionResult> GetTemplateWorkflow()
        {
            return CreateActionResult(await templateWorkflowStepService.GetTemplateWorkflowAsync());
        }

        [HttpGet("{id}/TemplateWorkflow")]
        [RequireDesign(DesignTarget.Step)]
        public async Task<IActionResult> GetTemplateWorkflow(Guid? id)
        {
            return CreateActionResult(await templateWorkflowStepService.GetTemplateWorkflowAsync(id));
        }

        [HttpGet("TemplateWorkflowTransitionFromSteps")]
        [RequireDesign(DesignTarget.Any)]
        public async Task<IActionResult> GetTemplateWorkflowTransitionFromSteps()
        {
            return CreateActionResult(await templateWorkflowStepService.GetTemplateWorkflowTransitionFromStepsAsync());
        }

        [HttpGet("{id}/TemplateWorkflowTransitionFromSteps")]
        [RequireDesign(DesignTarget.Step)]
        public async Task<IActionResult> GetTemplateWorkflowTransitionFromSteps(Guid? id)
        {
            return CreateActionResult(await templateWorkflowStepService.GetTemplateWorkflowTransitionFromStepsAsync(id));
        }

        [HttpGet("TemplateWorkflowTransitionToSteps")]
        [RequireDesign(DesignTarget.Any)]
        public async Task<IActionResult> GetTemplateWorkflowTransitionToSteps()
        {
            return CreateActionResult(await templateWorkflowStepService.GetTemplateWorkflowTransitionToStepsAsync());
        }

        [HttpGet("{id}/TemplateWorkflowTransitionToSteps")]
        [RequireDesign(DesignTarget.Step)]
        public async Task<IActionResult> GetTemplateWorkflowTransitionToSteps(Guid? id)
        {
            return CreateActionResult(await templateWorkflowStepService.GetTemplateWorkflowTransitionToStepsAsync(id));
        }

    }
}
