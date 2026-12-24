using App.Application;
using App.Application.Features.Auth;
using CleanApp.API.Controllers;
using CleanApp.API.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// Sign-in (user decision 2026-10-27). A browser keeps its refresh token in an HttpOnly cookie that only these
    /// endpoints receive (path /api/Auth, SameSite=Strict) and its access token in memory; a mobile or desktop app signs
    /// in with App = true and gets both in the answer (then sends RefreshToken itself). The rules are the services'.
    /// </summary>
    [RequestSizeLimit(CleanApp.API.Extensions.SignIn.OpenRequestBytes)]
    public class AuthController(IAuthService auth) : CustomBaseController
    {
        private const string RefreshCookie = "bpm.refresh";
        private const string CookiePath = "/api/Auth";

        [HttpPost("SignIn")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(ServiceResult<SignInDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SignIn(SignInRequest request) =>
            Deliver(await auth.SignInAsync(request, Client()));

        /// <summary>The two-step code (or a recovery code) after the password.</summary>
        [HttpPost("SignIn/Code")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(ServiceResult<SignInDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Code(TwoFactorSignInRequest request) =>
            Deliver(await auth.TwoFactorAsync(request, Client()));

        [HttpPost("Refresh")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(ServiceResult<SignInDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Refresh(RefreshRequest? request)
        {
            var result = await auth.RefreshAsync(request?.RefreshToken ?? Request.Cookies[RefreshCookie]);
            if (result.IsFail)
                Response.Cookies.Delete(RefreshCookie, CookieOptions(null));
            return Deliver(result);
        }

        [HttpPost("SignOut")]
        [AllowAnonymous]
        public async Task<IActionResult> SignOutHere(RefreshRequest? request)
        {
            var result = await auth.SignOutAsync(request?.RefreshToken ?? Request.Cookies[RefreshCookie], Client());
            Response.Cookies.Delete(RefreshCookie, CookieOptions(null));
            return CreateActionResult(result);
        }

        /// <summary>Ends every session of the caller on every device (this one too).</summary>
        [HttpPost("SignOutEverywhere")]
        public async Task<IActionResult> SignOutEverywhere()
        {
            var result = await auth.SignOutEverywhereAsync(Client());
            Response.Cookies.Delete(RefreshCookie, CookieOptions(null));
            return CreateActionResult(result);
        }

        [HttpPut("Password")]
        [ProducesResponseType(typeof(ServiceResult<SignInDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> ChangePassword(ChangePasswordRequest request) =>
            Deliver(await auth.ChangePasswordAsync(ClaimsCurrentUser.UseOf(User), request, Client()));

        /// <summary>Whose a password link is (the page asks before showing the form).</summary>
        [HttpGet("Link")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(ServiceResult<PasswordLinkInfoDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Link([FromQuery] string? token) =>
            CreateActionResult(await auth.LinkAsync(token));

        [HttpPost("Link")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(ServiceResult<PasswordLinkInfoDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SetPassword(SetPasswordRequest request) =>
            CreateActionResult(await auth.SetPasswordAsync(request, Client()));

        /// <summary>A new installation's first administrator (the setup page, setup.html), signed in as a browser.</summary>
        [HttpPost("FirstAdministrator")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(ServiceResult<SignInDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> FirstAdministrator(FirstAdministratorRequest request) =>
            Deliver(await auth.FirstAdministratorAsync(request, Client()));

        [HttpGet("TwoFactor")]
        [ProducesResponseType(typeof(ServiceResult<TwoFactorStateDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> TwoFactor() =>
            CreateActionResult(await auth.TwoFactorStateAsync());

        /// <summary>A new key to set up the authenticator app with; nothing is kept until Enable.</summary>
        [HttpPost("TwoFactor/Setup")]
        [ProducesResponseType(typeof(ServiceResult<TwoFactorSetupDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> TwoFactorSetup() =>
            NoStore(CreateActionResult(await auth.TwoFactorSetupAsync()));

        [HttpPost("TwoFactor/Enable")]
        [ProducesResponseType(typeof(ServiceResult<RecoveryCodesDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> EnableTwoFactor(EnableTwoFactorRequest request)
        {
            var result = await auth.EnableTwoFactorAsync(ClaimsCurrentUser.UseOf(User), request, Client());
            if (result.Data?.Session is { } session)
                Keep(session);
            return NoStore(CreateActionResult(result));
        }

        [HttpPost("TwoFactor/Disable")]
        [ProducesResponseType(typeof(ServiceResult<SignInDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> DisableTwoFactor(ConfirmPasswordRequest request) =>
            Deliver(await auth.DisableTwoFactorAsync(ClaimsCurrentUser.UseOf(User), request, Client()));

        [HttpPost("TwoFactor/RecoveryCodes")]
        [ProducesResponseType(typeof(ServiceResult<RecoveryCodesDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> RecoveryCodes(ConfirmPasswordRequest request) =>
            NoStore(CreateActionResult(await auth.NewRecoveryCodesAsync(request, Client())));

        // A browser's refresh token goes into the cookie, never into the page; an app's stays in the answer.
        private IActionResult Deliver(ServiceResult<SignInDto> result)
        {
            if (result.Data is { AccessToken: not null } session)
                Keep(session);
            return NoStore(CreateActionResult(result));
        }

        private void Keep(SignInDto session)
        {
            if (session.Use == TokenUse.App || session.RefreshToken is null)
                return;
            Response.Cookies.Append(RefreshCookie, session.RefreshToken,
                CookieOptions(session.Use == TokenUse.Remember ? session.RefreshExpires : null));
            session.RefreshToken = null;
        }

        // Without an expiry the cookie ends with the browser (a session not kept).
        private static CookieOptions CookieOptions(DateTimeOffset? expires) => new()
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = CookiePath,
            Expires = expires,
            IsEssential = true
        };

        private IActionResult NoStore(IActionResult result)
        {
            Response.Headers.CacheControl = "no-store";
            return result;
        }

        private SignInClient Client() =>
            new(HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString());
    }
}
