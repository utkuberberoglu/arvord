using App.Application;
using App.Application.Features.Profiles;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>The company's people as every screen shows them: their pictures (user decision 2026-10-29).</summary>
    public class PeopleController(IProfileService profile) : CustomBaseController
    {
        /// <summary>Everyone who has a picture, with its lasting link: the one list the avatars are drawn from.</summary>
        [HttpGet("Photos")]
        [ProducesResponseType(typeof(ServiceResult<PeoplePhotosDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetPhotos() => CreateActionResult(await profile.PhotosAsync());
    }
}
