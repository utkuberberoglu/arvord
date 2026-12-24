using App.Application;
using App.Application.Features.Access;
using App.Application.Features.Push;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// Who the caller is and what they may do; the menu of every page is built from it. Their phones, too: the push token
    /// the app writes after every sign-in and start, a test push, and the number on the app's icon.
    /// </summary>
    public class MeController(IMeService meService, IDevicesService devices, IAppBadgeService badge, IPushTextService pushTexts,
        App.Application.Features.Profiles.IProfileService profile) : CustomBaseController
    {
        /// <summary>The caller's picture (Profile): a file they uploaded (POST api/Files); the answer is everyone's pictures.</summary>
        [HttpPut("Photo")]
        [ProducesResponseType(typeof(ServiceResult<App.Application.Features.Profiles.PeoplePhotosDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SetPhoto(App.Application.Features.Profiles.SetPhotoRequest request) =>
            CreateActionResult(await profile.SetPhotoAsync(request));

        [HttpDelete("Photo")]
        [ProducesResponseType(typeof(ServiceResult<App.Application.Features.Profiles.PeoplePhotosDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> RemovePhoto() => CreateActionResult(await profile.RemovePhotoAsync());

        [HttpGet]
        [ProducesResponseType(typeof(ServiceResult<MeDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ServiceResult<MeDto>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Get() => CreateActionResult(await meService.GetAsync());

        /// <summary>The caller's own status: Available, Busy or Away (others see it in the chat; Offline when not connected).</summary>
        [HttpPut("Availability")]
        [ProducesResponseType(typeof(ServiceResult<MeDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SetAvailability(SetAvailabilityRequest request) =>
            CreateActionResult(await meService.SetAvailabilityAsync(request));

        [HttpPut("Devices")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> RegisterDevice(RegisterDeviceRequest request) => CreateActionResult(await devices.RegisterAsync(request));

        /// <summary>The app signs out on this phone: its token gets no more pushes.</summary>
        [HttpDelete("Devices/{token}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> RemoveDevice(string token) => CreateActionResult(await devices.RemoveAsync(token));

        /// <summary>A test push to the caller's phones ("Send me a test notification").</summary>
        [HttpPost("Devices/Test")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> TestDevice() => CreateActionResult(await devices.TestAsync());

        /// <summary>The number on the app's icon: chat + notifications + tasks waiting for the caller.</summary>
        [HttpGet("Badge")]
        [ProducesResponseType(typeof(ServiceResult<AppBadgeDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Badge() => CreateActionResult(await badge.GetAsync());

        /// <summary>What a phone shows for a push: kind and id as the push carries them (message, task, ticket, test).</summary>
        [HttpGet("PushText")]
        [ProducesResponseType(typeof(ServiceResult<PushTextDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> PushText([FromQuery] string? kind, [FromQuery] Guid id) =>
            CreateActionResult(await pushTexts.GetAsync(kind, id));
    }
}
