import { get, put } from "./http.js";
import type { AssigneeRequest, StepDelegationsDto } from "./types.js";

// Who can act on a waiting step, and delegating it at the moment to a list (people, positions, departments; they
// are added, the others still can act). Who may change it is the backend's.

export function getStepDelegations(stepId: string): Promise<StepDelegationsDto> {
  return get<StepDelegationsDto>(`StepDelegations/${stepId}`);
}

// The whole list (empty: delegated to nobody).
export function setStepDelegations(stepId: string, delegates: AssigneeRequest[]): Promise<StepDelegationsDto> {
  return put<StepDelegationsDto>(`StepDelegations/${stepId}`, { delegates });
}
