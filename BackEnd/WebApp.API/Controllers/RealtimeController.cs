using App.Application;
using App.Application.Features.Realtime;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// The live connection's ticket: who is calling comes from the request like everywhere (ICurrentUser); the answer is
    /// where to open the WebSocket with it (it says only what changed; the screens fetch the rest through the API).
    /// </summary>
    public class RealtimeController(IRealtimeService realtime) : CustomBaseController
    {
        [HttpPost("Ticket")]
        [ProducesResponseType(typeof(ServiceResult<RealtimeTicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Ticket() => CreateActionResult(await realtime.TicketAsync());
    }
}
