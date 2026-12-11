using App.Application;
using App.Application.Features.Access;
using App.Application.Features.Settings;
using CleanApp.API.Controllers;
using CleanApp.API.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// Administration → Company settings (administrators; 2026-12-06): the language every screen shows, and (2026-12-10) the code host.
    /// Language: the same language for the pages shown before signing in (sign-in, password), so anyone may ask it.
    /// </summary>
    public class CompanySettingsController(ICompanySettingsService settings, App.Application.Features.CodeHosts.ICodeHostService codeHost) : CustomBaseController
    {
        [HttpPut("CodeHost")]
        [RequirePage(AppPages.CompanySettings)]
        [ProducesResponseType(typeof(ServiceResult<App.Application.Features.CodeHosts.CodeHostDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SaveCodeHost(App.Application.Features.CodeHosts.SaveCodeHostRequest request) => CreateActionResult(await codeHost.SaveAsync(request));

        [HttpPost("CodeHost/Secret")]
        [RequirePage(AppPages.CompanySettings)]
        [ProducesResponseType(typeof(ServiceResult<App.Application.Features.CodeHosts.CodeHostDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> NewCodeHostSecret() => CreateActionResult(await codeHost.NewSecretAsync());

        [HttpGet]
        [RequirePage(AppPages.CompanySettings)]
        [ProducesResponseType(typeof(ServiceResult<CompanySettingsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Get() => CreateActionResult(await settings.GetAsync());

        [HttpPut("Language")]
        [RequirePage(AppPages.CompanySettings)]
        [ProducesResponseType(typeof(ServiceResult<CompanySettingsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SaveLanguage(SaveLanguageRequest request) => CreateActionResult(await settings.SaveLanguageAsync(request));

        [HttpGet("Language")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(ServiceResult<LanguageDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Language() =>
            CreateActionResult(ServiceResult<LanguageDto>.Success(new LanguageDto { Language = await settings.LanguageAsync() }));
    }
}
