import { del, get, post, put } from "./http.js";
import type { PermissionCheckDto, PermissionsDto, RuleDto } from "./types.js";

// Administration → Permissions: the rules of each process and each project (the ones named, allowed or left out;
// nobody else), a process's or project's own rule or the general one, and checking one person. The backend decides who
// may change what (an administrator everything, a project's administrator that project) and keeps at least one
// administrator.

export interface RuleRef {
  code: string;
  processId: string | null;
  projectId?: string | null;
}

const ruleQuery = (rule: RuleRef): string =>
  `code=${encodeURIComponent(rule.code)}${rule.processId ? `&process=${rule.processId}` : ""}${rule.projectId ? `&project=${rule.projectId}` : ""}`;

const ruleBody = (rule: RuleRef): { code: string; processId: string | null; projectId: string | null } =>
  ({ code: rule.code, processId: rule.processId, projectId: rule.projectId ?? null });

export function getPermissions(): Promise<PermissionsDto> {
  return get<PermissionsDto>("Permissions");
}

export function getRule(rule: RuleRef): Promise<RuleDto> {
  return get<RuleDto>(`Permissions/Rule?${ruleQuery(rule)}`);
}

/** Level: Everyone, Department, DepartmentTree, Position or User. Adds the exception, or changes it to allow / deny. */
export function setRuleException(rule: RuleRef, level: string, id: string, allow: boolean): Promise<RuleDto> {
  return put<RuleDto>("Permissions/Rule/Exceptions", { ...ruleBody(rule), level, id, allow });
}

export function removeRuleException(rule: RuleRef, level: string, id: string): Promise<RuleDto> {
  return del<RuleDto>(`Permissions/Rule/Exceptions?${ruleQuery(rule)}&level=${level}&id=${id}`);
}

/** The process or project gets its own rule, starting as a copy of the general one. */
export function giveOwnRule(rule: RuleRef): Promise<RuleDto> {
  return post<RuleDto>("Permissions/Rule/Own", ruleBody(rule));
}

/** The process or project follows the general rule again (its own rule goes). */
export function useGeneralRule(rule: RuleRef): Promise<RuleDto> {
  return del<RuleDto>(`Permissions/Rule/Own?${ruleQuery(rule)}`);
}

/** For a project, the answer's Verdicts holds its three questions (see, work, administer). */
export function checkPerson(rule: RuleRef, userId: string): Promise<PermissionCheckDto> {
  return get<PermissionCheckDto>(`Permissions/Check?userId=${userId}&${ruleQuery(rule)}`);
}
