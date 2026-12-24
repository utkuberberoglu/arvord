import { del, get, post, put } from "./http.js";
import type { ProcessGroupsDto } from "./types.js";

// The menu groups of processes (Processes → Products, Buying, …): seen by whoever designs, changed by administrators.

export function getProcessGroups(processId?: string): Promise<ProcessGroupsDto> {
  return get<ProcessGroupsDto>(`ProcessGroups${processId ? `?process=${encodeURIComponent(processId)}` : ""}`);
}

export function createProcessGroup(name: string): Promise<ProcessGroupsDto> {
  return post<ProcessGroupsDto>("ProcessGroups", { name });
}

export function renameProcessGroup(id: string, name: string): Promise<ProcessGroupsDto> {
  return put<ProcessGroupsDto>(`ProcessGroups/${encodeURIComponent(id)}`, { name });
}

export function orderProcessGroups(ids: string[]): Promise<ProcessGroupsDto> {
  return put<ProcessGroupsDto>("ProcessGroups/Order", { ids });
}

export function deleteProcessGroup(id: string): Promise<ProcessGroupsDto> {
  return del<ProcessGroupsDto>(`ProcessGroups/${encodeURIComponent(id)}`);
}

export function setProcessGroup(processId: string, groupId: string | null): Promise<ProcessGroupsDto> {
  return put<ProcessGroupsDto>(`ProcessGroups/Process/${encodeURIComponent(processId)}`, { groupId });
}
