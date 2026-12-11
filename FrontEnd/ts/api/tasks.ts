import { get, post } from "./http.js";
import type { ActOnTaskRequest, LookupItemDto, PagePreviewDto, TaskActedDto, TaskDto } from "./types.js";

// A task page and acting on it. The backend checks who may act and moves the process on.

export function getTask(stepId: string): Promise<TaskDto> {
  return get<TaskDto>(`Tasks/${stepId}`);
}

/**
 * A process's page, what opening a process shows (user decision 2026-11-15): the backend picks the step - the caller's task
 * in it, else the task it waits on, else its last step done. By its Id or its number.
 */
export function getProcessPage(process: { id?: string | null; no?: string | null }): Promise<TaskDto> {
  const query = process.id ? `id=${encodeURIComponent(process.id)}` : `no=${encodeURIComponent(process.no ?? "")}`;
  return get<TaskDto>(`Tasks/Process?${query}`);
}

/** Values are keyed by field GUID; only the fields this step may edit are taken. */
export function actOnTask(stepId: string, body: ActOnTaskRequest): Promise<TaskActedDto> {
  return post<TaskActedDto>(`Tasks/${stepId}/Actions`, body);
}

/** The page with the values typed so far (hidden/computed fields as the process code decides); nothing is saved. */
export function previewTask(stepId: string, values: Record<string, unknown>): Promise<PagePreviewDto> {
  return post<PagePreviewDto>(`Tasks/${stepId}/Preview`, { values });
}

/** A field's choices from the process code ([Lookup]); values: what is typed so far. */
export function lookupTask(stepId: string, fieldId: string, query: string, values: Record<string, unknown>): Promise<LookupItemDto[]> {
  return post<LookupItemDto[]>(`Tasks/${stepId}/Lookups/${fieldId}`, { query, values });
}

/** A named command ([Command]) of the process code, called by the task page's page.js. */
export function callTask(stepId: string, name: string, args: Record<string, unknown>, values: Record<string, unknown>): Promise<unknown> {
  return post<unknown>(`Tasks/${stepId}/Commands/${encodeURIComponent(name)}`, { args, values });
}
