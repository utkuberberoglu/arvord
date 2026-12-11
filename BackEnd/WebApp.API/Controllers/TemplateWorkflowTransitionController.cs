using App.Application.Features.TemplateWorkflowTransitions;
using App.Application.Features.TemplateWorkflowTransitions.Create;
using App.Application.Features.TemplateWorkflowTransitions.Update;
using App.Application.Features.Access;
using CleanApp.API.Controllers;
using CleanApp.API.Filters;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    // The scaffold endpoints of the paths: kept so that every operation stays reachable by API, but only for who may design
    // the path's process (workflow.design; the service checks the steps and the action a request names). A list needs at
    // least one process to design and holds only its paths; a delete follows the designer's rules.
    public class TemplateWorkflowTransitionsController(ITemplateWorkflowTransitionService templateWorkflowTransitionService) : CustomBaseController
    {
        [HttpGet]
        [RequireDesign(DesignTarget.Any)]
        public async Task<IActionResult> GetAll()
        {
            return CreateActionResult(await templateWorkflowTransitionService.GetAllListAsync());
        }

        [HttpGet("{pageNumber}/{pageSize}")]
        [RequireDesign(DesignTarget.Any)]
        public async Task<IActionResult> GetPagedAll(int pageNumber, int pageSize)
        {
            return CreateActionResult(await templateWorkflowTransitionService.GetPageAllListAsync(pageNumber,pageSize));
        }

        [HttpGet("{id}")]
        [RequireDesign(DesignTarget.Path)]
        public async Task<IActionResult> GetById(Guid? id)
        {
            return CreateActionResult(await templateWorkflowTransitionService.GetByIdAsync(id));
        }

        [HttpPost]
        public async Task<IActionResult> Create(CreateTemplateWorkflowTransitionRequest request)
        {
            return CreateActionResult(await templateWorkflowTransitionService.CreateAsync(request));
        }

        [HttpPut("{id}")]
        [RequireDesign(DesignTarget.Path)]
        public async Task<IActionResult> Update(Guid? id, UpdateTemplateWorkflowTransitionRequest request)
        {
            return CreateActionResult(await templateWorkflowTransitionService.UpdateAsync(id,request));
        }

        [HttpDelete("{id}")]
        [RequireDesign(DesignTarget.Path)]
        public async Task<IActionResult> Delete(Guid? id)
        {
            return CreateActionResult(await templateWorkflowTransitionService.DeleteAsync(id));
        }

        [HttpGet("TemplateWorkflowStepAction")]
        [RequireDesign(DesignTarget.Any)]
        public async Task<IActionResult> GetTemplateWorkflowStepAction()
        {
            return CreateActionResult(await templateWorkflowTransitionService.GetTemplateWorkflowStepActionAsync());
        }

        [HttpGet("{id}/TemplateWorkflowStepAction")]
        [RequireDesign(DesignTarget.Path)]
        public async Task<IActionResult> GetTemplateWorkflowStepAction(Guid? id)
        {
            return CreateActionResult(await templateWorkflowTransitionService.GetTemplateWorkflowStepActionAsync(id));
        }

        [HttpGet("FromStep")]
        [RequireDesign(DesignTarget.Any)]
        public async Task<IActionResult> GetFromStep()
        {
            return CreateActionResult(await templateWorkflowTransitionService.GetFromStepAsync());
        }

        [HttpGet("{id}/FromStep")]
        [RequireDesign(DesignTarget.Path)]
        public async Task<IActionResult> GetFromStep(Guid? id)
        {
            return CreateActionResult(await templateWorkflowTransitionService.GetFromStepAsync(id));
        }

        [HttpGet("ToStep")]
        [RequireDesign(DesignTarget.Any)]
        public async Task<IActionResult> GetToStep()
        {
            return CreateActionResult(await templateWorkflowTransitionService.GetToStepAsync());
        }

        [HttpGet("{id}/ToStep")]
        [RequireDesign(DesignTarget.Path)]
        public async Task<IActionResult> GetToStep(Guid? id)
        {
            return CreateActionResult(await templateWorkflowTransitionService.GetToStepAsync(id));
        }

    }
}
