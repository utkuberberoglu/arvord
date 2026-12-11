import { get, put } from "./http.js";
import type { DetailedPermissionsDto, SetDetailedPermissionRequest } from "./types.js";

// The work tracker's detailed permissions (2026-11-06): who may create, move or delete tickets, edit anyone's comments,
// manage sprints... - a project's own, and the company's defaults every project follows until it writes its own. One
// permission is changed at a time (its list, or back to the default); the answer is the whole list afterwards. Who may
// change them, and what each one decides, is the backend's (ProjectPermissionsService, TicketPermissions).

/** A permission's code, as the backend's catalog names it (ProjectHeaderDto.allowed lists the caller's). */
export type TicketPermission =
  | "ticket.create" | "ticket.edit" | "ticket.transition" | "ticket.assign" | "ticket.assignable" | "ticket.schedule"
  | "ticket.link" | "ticket.delete" | "ticket.watchers"
  | "comment.add" | "comment.edit.own" | "comment.edit.all" | "comment.delete.own" | "comment.delete.all"
  | "file.add" | "file.delete.own" | "file.delete.all"
  | "worklog.add" | "worklog.delete.own" | "worklog.delete.all"
  | "project.sprints";

const projectRules = (code: string): string => `Projects/${encodeURIComponent(code)}/Permissions`;
const defaultRules = "TicketSettings/Permissions";

/** A project's permissions: each with where it comes from (its own rule, the company default, its base right). */
export function getProjectPermissions(code: string): Promise<DetailedPermissionsDto> {
  return get<DetailedPermissionsDto>(projectRules(code));
}

/** Who has one permission in the project (an excluded target is denied), or useDefault: no rule of its own any more. */
export function setProjectPermission(code: string, permission: string, body: SetDetailedPermissionRequest): Promise<DetailedPermissionsDto> {
  return put<DetailedPermissionsDto>(`${projectRules(code)}/${encodeURIComponent(permission)}`, body);
}

/** The company's defaults (Administration → Work tracking). */
export function getDefaultPermissions(): Promise<DetailedPermissionsDto> {
  return get<DetailedPermissionsDto>(defaultRules);
}

/** Who has one permission in every project without its own rule, or useDefault: back to its base right. */
export function setDefaultPermission(permission: string, body: SetDetailedPermissionRequest): Promise<DetailedPermissionsDto> {
  return put<DetailedPermissionsDto>(`${defaultRules}/${encodeURIComponent(permission)}`, body);
}
