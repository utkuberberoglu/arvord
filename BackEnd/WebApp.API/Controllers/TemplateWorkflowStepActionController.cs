using App.Application.Features.TemplateWorkflowStepActions;
using App.Application.Features.TemplateWorkflowStepActions.Create;
using App.Application.Features.TemplateWorkflowStepActions.Update;
using App.Application.Features.Access;
using CleanApp.API.Controllers;
using CleanApp.API.Filters;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    // The scaffold endpoints of the steps' actions: kept so that every operation stays reachable by API, but only for who
    // may design the action's process (workflow.design; the service checks the step a request names). A list needs at least
    // one process to design and holds only its actions; a delete follows the designer's rules.
    public class TemplateWorkflowStepActionsController(ITemplateWorkflowStepActionService templateWorkflowStepActionService) : CustomBaseController
    {
        [HttpGet]
        [RequireDesign(DesignTarget.Any)]
        public async Task<IActionResult> GetAll()
        {
            return CreateActionResult(await templateWorkflowStepActionService.GetAllListAsync());
        }

        [HttpGet("{pageNumber}/{pageSize}")]
        [RequireDesign(DesignTarget.Any)]
        public async Task<IActionResult> GetPagedAll(int pageNumber, int pageSize)
        {
            return CreateActionResult(await templateWorkflowStepActionService.GetPageAllListAsync(pageNumber,pageSize));
        }

        [HttpGet("{id}")]
        [RequireDesign(DesignTarget.Action)]
        public async Task<IActionResult> GetById(Guid? id)
        {
            return CreateActionResult(await templateWorkflowStepActionService.GetByIdAsync(id));
        }

        [HttpPost]
        public async Task<IActionResult> Create(CreateTemplateWorkflowStepActionRequest request)
        {
            return CreateActionResult(await templateWorkflowStepActionService.CreateAsync(request));
        }

        [HttpPut("{id}")]
        [RequireDesign(DesignTarget.Action)]
        public async Task<IActionResult> Update(Guid? id, UpdateTemplateWorkflowStepActionRequest request)
        {
            return CreateActionResult(await templateWorkflowStepActionService.UpdateAsync(id,request));
        }

        [HttpDelete("{id}")]
        [RequireDesign(DesignTarget.Action)]
        public async Task<IActionResult> Delete(Guid? id)
        {
            return CreateActionResult(await templateWorkflowStepActionService.DeleteAsync(id));
        }

        [HttpGet("TemplateWorkflowStep")]
        [RequireDesign(DesignTarget.Any)]
        public async Task<IActionResult> GetTemplateWorkflowStep()
        {
            return CreateActionResult(await templateWorkflowStepActionService.GetTemplateWorkflowStepAsync());
        }

        [HttpGet("{id}/TemplateWorkflowStep")]
        [RequireDesign(DesignTarget.Action)]
        public async Task<IActionResult> GetTemplateWorkflowStep(Guid? id)
        {
            return CreateActionResult(await templateWorkflowStepActionService.GetTemplateWorkflowStepAsync(id));
        }

        [HttpGet("TemplateWorkflowTransitions")]
        [RequireDesign(DesignTarget.Any)]
        public async Task<IActionResult> GetTemplateWorkflowTransitions()
        {
            return CreateActionResult(await templateWorkflowStepActionService.GetTemplateWorkflowTransitionsAsync());
        }

        [HttpGet("{id}/TemplateWorkflowTransitions")]
        [RequireDesign(DesignTarget.Action)]
        public async Task<IActionResult> GetTemplateWorkflowTransitions(Guid? id)
        {
            return CreateActionResult(await templateWorkflowStepActionService.GetTemplateWorkflowTransitionsAsync(id));
        }

    }
}
