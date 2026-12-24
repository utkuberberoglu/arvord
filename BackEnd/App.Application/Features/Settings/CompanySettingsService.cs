using App.Application.Contracts.Persistence;
using App.Domain.Entities;
using System.Net;

namespace App.Application.Features.Settings
{
    /// <summary>Administration → Company settings: the language every screen shows, the languages there are (each named in itself), the code host.</summary>
    public record CompanySettingsDto
    {
        public string Language { get; set; } = App.Domain.Entities.Languages.English;
        public List<LanguageOptionDto> Languages { get; set; } = [];
        /// <summary>The code host the company uses (2026-12-10).</summary>
        public App.Application.Features.CodeHosts.CodeHostDto CodeHost { get; set; } = new();
    }

    public record LanguageOptionDto
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>The language the screens are shown in (before signing in too).</summary>
    public record LanguageDto
    {
        public string Language { get; set; } = Languages.English;
    }

    public record SaveLanguageRequest(string? Language);

    public interface ICompanySettingsService
    {
        Task<ServiceResult<CompanySettingsDto>> GetAsync();
        Task<ServiceResult<CompanySettingsDto>> SaveLanguageAsync(SaveLanguageRequest request);

        /// <summary>The language every screen shows (English while the row is not made yet).</summary>
        Task<string> LanguageAsync();
    }

    /// <summary>
    /// The company's language as last read (a singleton): every request's sentences are said in it (the API sets Text.Language from
    /// it), so it is read from the database at most every half minute - at once again on this server when an administrator changes it,
    /// within the half minute on another.
    /// </summary>
    public sealed class CompanyLanguageCache
    {
        private static readonly TimeSpan Age = TimeSpan.FromSeconds(30);
        private (string Language, DateTime ReadAt)? kept;

        public string? Fresh => kept is { } known && DateTime.UtcNow - known.ReadAt < Age ? known.Language : null;

        public void Keep(string language) => kept = (language, DateTime.UtcNow);
    }

    /// <summary>
    /// The company's settings (2026-12-06; its one row, CompanySetting.CompanyId, made at start): an administrator chooses the language
    /// (the controller checks the page), everybody's screens follow it - MeDto.Language, and before signing in api/CompanySettings/Language
    /// - and so do the server's sentences (Text.Language, set per request). The change is in the audit log (Company settings).
    /// </summary>
    public sealed class CompanySettingsService(IGenericRepository<CompanySetting> settings, IUnitOfWork unitOfWork, CompanyLanguageCache cache,
        App.Application.Features.CodeHosts.ICodeHostService codeHost) : ICompanySettingsService
    {
        public async Task<ServiceResult<CompanySettingsDto>> GetAsync() =>
            ServiceResult<CompanySettingsDto>.Success(await DtoAsync(await LanguageAsync()));

        public async Task<ServiceResult<CompanySettingsDto>> SaveLanguageAsync(SaveLanguageRequest request)
        {
            var language = request.Language?.Trim();
            if (!Languages.Has(language))
                return ServiceResult<CompanySettingsDto>.Fail(App.Application.Texts.Text.Of("common.chooseLanguage"));
            var row = await settings.GetByIdAsync(CompanySetting.CompanyId);
            if (row is null)
                return ServiceResult<CompanySettingsDto>.Fail(App.Application.Texts.Text.Of("common.settingsNotMade"), HttpStatusCode.Conflict);
            if (row.Language != language)
            {
                row.Language = language!;
                settings.Update(row);
                await unitOfWork.SaveChangesAsync();
            }
            cache.Keep(row.Language);
            return ServiceResult<CompanySettingsDto>.Success(await DtoAsync(row.Language));
        }

        public async Task<string> LanguageAsync()
        {
            if (cache.Fresh is string known)
                return known;
            var language = (await settings.GetByIdAsync(CompanySetting.CompanyId))?.Language ?? Languages.English;
            cache.Keep(language);
            return language;
        }

        private async Task<CompanySettingsDto> DtoAsync(string language) => new()
        {
            Language = language,
            Languages = Languages.All.Select(l => new LanguageOptionDto { Code = l.Code, Name = l.Name }).ToList(),
            CodeHost = await codeHost.SettingsAsync()
        };
    }
}
