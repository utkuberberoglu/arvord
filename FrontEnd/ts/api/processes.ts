import { download, get, post } from "./http.js";
import type { LookupItemDto, PagePreviewDto, ProcessCodeStateDto, ProcessStartedDto, ProcessPageDto, StartFormDto, StartProcessRequest } from "./types.js";

// A process as a page (the menu's Processes group): its page, its start form, starting it. The backend decides
// who may start or see what, and runs the process (README decision 1).

/** The process's page: whether the caller may start it, and the processes of it they and their team took part in. */
export function getProcessPage(templateId: string, query: { view: string; take: number; person: string }): Promise<ProcessPageDto> {
  const q = new URLSearchParams({ View: query.view, Take: String(query.take || ""), Person: query.person });
  return get<ProcessPageDto>(`Processes/${templateId}/Page?${q.toString()}`);
}

// Whether the process's latest code runs (files being compiled, compile errors); development machine.
export function getCodeState(templateId: string): Promise<ProcessCodeStateDto> {
  return get<ProcessCodeStateDto>(`Processes/${templateId}/Code`);
}

/** A list of a report's page downloaded (its command's rows, the page's values) in a file format. */
export function exportReport(templateId: string, body: { command: string; columns: string[]; labels: string[]; format: string; values: Record<string, unknown> }): Promise<void> {
  return download("POST", `Processes/${templateId}/Export`, body);
}

/** fill: the start form filled from a list's button (JSON: field GUID -> value), as the address carried it. */
export function getStartForm(templateId: string, fill?: string | null): Promise<StartFormDto> {
  return get<StartFormDto>(`Processes/${templateId}/StartForm${fill ? `?fill=${encodeURIComponent(fill)}` : ""}`);
}

/** Values are keyed by field GUID. */
export function startProcess(templateId: string, body: StartProcessRequest): Promise<ProcessStartedDto> {
  return post<ProcessStartedDto>(`Processes/${templateId}/Instances`, body);
}

/** The start page with the values typed so far; nothing is saved. */
export function previewStart(templateId: string, values: Record<string, unknown>): Promise<PagePreviewDto> {
  return post<PagePreviewDto>(`Processes/${templateId}/Preview`, { values });
}

/** A start-page field's choices from the process code ([Lookup]). */
export function lookupStart(templateId: string, fieldId: string, query: string, values: Record<string, unknown>): Promise<LookupItemDto[]> {
  return post<LookupItemDto[]>(`Processes/${templateId}/Lookups/${fieldId}`, { query, values });
}

/** A named command ([Command]) of the process code, called by the start page's page.js. */
export function callStart(templateId: string, name: string, args: Record<string, unknown>, values: Record<string, unknown>): Promise<unknown> {
  return post<unknown>(`Processes/${templateId}/Commands/${encodeURIComponent(name)}`, { args, values });
}
