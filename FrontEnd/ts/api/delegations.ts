import { del, get, post } from "./http.js";
import type { CreateDelegationRequest, DelegationsDto } from "./types.js";

// Delegations: the person's own (all = false) or, for an administrator, everyone's (all = true). Every
// change answers the same screen again; the rules (who may, overlaps, dates) are the backend's.

const query = (all: boolean): string => (all ? "?all=true" : "");

export function getDelegations(all: boolean): Promise<DelegationsDto> {
  return get<DelegationsDto>(`Delegations${query(all)}`);
}

export function createDelegation(body: CreateDelegationRequest, all: boolean): Promise<DelegationsDto> {
  return post<DelegationsDto>(`Delegations${query(all)}`, body);
}

// A running delegation ends now; its days so far stay on record.
export function endDelegation(id: string, all: boolean): Promise<DelegationsDto> {
  return post<DelegationsDto>(`Delegations/${id}/End${query(all)}`, {});
}

// One not started yet is removed.
export function removeDelegation(id: string, all: boolean): Promise<DelegationsDto> {
  return del<DelegationsDto>(`Delegations/${id}${query(all)}`);
}
