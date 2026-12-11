import { get, post, put } from "./http.js";
import type { CodeHostDto, CompanySettingsDto, LanguageDto } from "./types.js";

// Administration → Company settings (2026-12-06): the language every screen shows; the code host (2026-12-10).

export function getCompanySettings(): Promise<CompanySettingsDto> {
  return get<CompanySettingsDto>("CompanySettings");
}

/** An administrator chooses the language (one of CompanySettingsDto.languages); the answer is the settings again. */
export function saveLanguage(language: string): Promise<CompanySettingsDto> {
  return put<CompanySettingsDto>("CompanySettings/Language", { language });
}

/** The code host the company uses (GitHub, GitLab, AzureDevOps; "" none); a secret is made the first time. */
export function saveCodeHost(kind: string): Promise<CodeHostDto> {
  return put<CodeHostDto>("CompanySettings/CodeHost", { kind: kind || null });
}

/** A new secret for the code host's hooks: the host must be given it again. */
export function newCodeHostSecret(): Promise<CodeHostDto> {
  return post<CodeHostDto>("CompanySettings/CodeHost/Secret", {});
}

/** The screens' language for anyone, before signing in too (the sign-in and password pages, pages inside the phone app). */
export function getLanguage(): Promise<LanguageDto> {
  return get<LanguageDto>("CompanySettings/Language");
}
