using App.Application;
using App.Application.Features.Access;
using App.Application.Features.Auth;
using CleanApp.API.Controllers;
using CleanApp.API.Filters;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// The administrator's side of sign-in: a person's state, the link that sets their password (an invitation or a
    /// reset), unlocking; and the sign-in events in the audit log.
    /// </summary>
    public class SignInsController(ISignInAdmin signIns) : CustomBaseController
    {
        [HttpGet("People/{id}")]
        [RequirePage(AppPages.Organization)]
        [ProducesResponseType(typeof(ServiceResult<PersonSignInDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Person(Guid id) =>
            CreateActionResult(await signIns.PersonAsync(id));

        /// <summary>A sign-in link for the person, to give them (it works for Auth:LinkHours, until the password is set).</summary>
        [HttpPost("People/{id}/Link")]
        [RequirePage(AppPages.Organization)]
        [ProducesResponseType(typeof(ServiceResult<PasswordLinkDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Link(Guid id)
        {
            Response.Headers.CacheControl = "no-store";
            return CreateActionResult(await signIns.PasswordLinkAsync(id));
        }

        [HttpPost("People/{id}/Unlock")]
        [RequirePage(AppPages.Organization)]
        [ProducesResponseType(typeof(ServiceResult<PersonSignInDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Unlock(Guid id) =>
            CreateActionResult(await signIns.UnlockAsync(id,
                new SignInClient(HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString())));

        /// <summary>The latest sign-in events (person: only theirs), for the audit log.</summary>
        [HttpGet]
        [RequirePage(AppPages.Audit)]
        [ProducesResponseType(typeof(ServiceResult<List<SignInEventDto>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> History([FromQuery] int take = 100, [FromQuery] Guid? person = null) =>
            CreateActionResult(await signIns.HistoryAsync(take, person));
    }
}
