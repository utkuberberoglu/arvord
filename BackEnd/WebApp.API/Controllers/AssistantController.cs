using App.Application;
using App.Application.Features.Access;
using App.Application.Features.Assistant;
using CleanApp.API.Controllers;
using CleanApp.API.Filters;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// Administration → Assistant (administrators): the assistant's computers - a code to connect one, its model, its
    /// switch, a test of its speed, removing it. The computer's own endpoints (its WebSocket, pairing, leaving) are not here:
    /// they use its key (AssistantLinkEndpoints).
    /// </summary>
    [ProducesResponseType(typeof(ServiceResult<AssistantStatusDto>), StatusCodes.Status200OK)]
    [RequirePage(AppPages.Assistant)]
    public class AssistantController(IAssistantMachineService machines) : CustomBaseController
    {
        [HttpGet]
        public async Task<IActionResult> Get() => CreateActionResult(await machines.GetAsync());

        /// <summary>A new code to paste into the Arvord AI app on the computer (it works once, for Assistant:PairingMinutes).</summary>
        [HttpPost("Code")]
        [ProducesResponseType(typeof(ServiceResult<AssistantCodeDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Code() => CreateActionResult(await machines.CodeAsync());

        [HttpPut("Machines/{id:guid}/On")]
        public async Task<IActionResult> Switch(Guid id, AssistantSwitchRequest request) =>
            CreateActionResult(await machines.SwitchAsync(id, request.IsOn));

        /// <summary>The model the computer is to have ready (an Ollama name); it downloads it if it has not got it.</summary>
        [HttpPut("Machines/{id:guid}/Model")]
        public async Task<IActionResult> Model(Guid id, AssistantModelRequest request) =>
            CreateActionResult(await machines.ChooseModelAsync(id, request.Model));

        /// <summary>Deletes a model from the computer's disk (not the one in use).</summary>
        [HttpDelete("Machines/{id:guid}/Models")]
        public async Task<IActionResult> RemoveModel(Guid id, [FromQuery] string? name) =>
            CreateActionResult(await machines.RemoveModelAsync(id, name));

        /// <summary>A short question, to see how fast the computer answers.</summary>
        [HttpPost("Machines/{id:guid}/Test")]
        public async Task<IActionResult> Test(Guid id) => CreateActionResult(await machines.TestAsync(id));

        [HttpDelete("Machines/{id:guid}")]
        public async Task<IActionResult> Remove(Guid id) => CreateActionResult(await machines.RemoveAsync(id));
    }
}
