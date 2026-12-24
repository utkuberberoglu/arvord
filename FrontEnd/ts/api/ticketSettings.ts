import { del, get, post, put } from "./http.js";
import type { DefinitionItemRequest, ProjectTemplateRequest, SaveWorkflowRequest, SettingsStatusDto, SetupRequest, TicketSettingsDto } from "./types.js";

// Administration → Work tracking: the definitions every project shares, the workflow templates new projects copy, the
// company setups shared-setup projects use and the project templates a new project starts from. Every list is saved whole, in its order; every answer is the whole
// page afterwards. The rules are the backend's.

/** Which list: ticket types, priorities, resolutions, statuses, link types, custom fields or project categories. */
export type DefinitionList = "Types" | "Priorities" | "Resolutions" | "Statuses" | "LinkTypes" | "Fields" | "Categories";

export function getTicketSettings(): Promise<TicketSettingsDto> {
  return get<TicketSettingsDto>("TicketSettings");
}

export function saveDefinitions(list: DefinitionList, items: DefinitionItemRequest[]): Promise<TicketSettingsDto> {
  return put<TicketSettingsDto>(`TicketSettings/${list}`, { items });
}

/** One new company status, made from a workflow editor (an administrator; 2026-12-10). */
export function createStatus(name: string, category: string): Promise<SettingsStatusDto> {
  return post<SettingsStatusDto>("TicketSettings/Statuses", { name, category });
}

export function addTemplate(name: string): Promise<TicketSettingsDto> {
  return post<TicketSettingsDto>("TicketSettings/Workflows", { name });
}

export function saveTemplate(id: string, body: SaveWorkflowRequest): Promise<TicketSettingsDto> {
  return put<TicketSettingsDto>(`TicketSettings/Workflows/${id}`, body);
}

export function deleteTemplate(id: string): Promise<TicketSettingsDto> {
  return del<TicketSettingsDto>(`TicketSettings/Workflows/${id}`);
}

/** The company setups, the whole list (one left out is removed - refused while a project shares it). */
export function saveSetups(setups: SetupRequest[]): Promise<TicketSettingsDto> {
  return put<TicketSettingsDto>("TicketSettings/Setups", { setups });
}

/** The project templates, the whole list in its order (one left out is removed). */
export function saveProjectTemplates(templates: ProjectTemplateRequest[]): Promise<TicketSettingsDto> {
  return put<TicketSettingsDto>("TicketSettings/ProjectTemplates", { templates });
}
