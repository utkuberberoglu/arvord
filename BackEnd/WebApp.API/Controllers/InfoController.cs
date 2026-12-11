using App.Application;
using App.Application.Features.Info;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>What an app asks before signing in: the server's version, the oldest app it works with, push on or off.</summary>
    public class InfoController(IInfoService info) : CustomBaseController
    {
        [HttpGet]
        [AllowAnonymous]
        [ProducesResponseType(typeof(ServiceResult<InfoDto>), StatusCodes.Status200OK)]
        public IActionResult Get() => CreateActionResult(info.Get());
    }
}
