import { del, get, post, put } from "./http.js";
import type {
  AddPathRequest,
  AddScheduleRequest,
  AddSubProcessRequest,
  ConditionFileDto,
  SetSubProcessStartRequest,
  SetSubProcessesDoneRequest,
  DesignDto,
  DesignSummaryDto,
  SaveActionRequest,
  SaveProcessRequest,
  SaveStepRequest,
} from "./types.js";

// The process designer. Every change answers with the whole design; the screen redraws from it.
// Validation, deletion rules and code files are the backend's (README decisions 1, 4, 8).

type Design = Promise<DesignDto>;
const BASE = "Design";

export function getProcesses(): Promise<DesignSummaryDto[]> {
  return get<DesignSummaryDto[]>(`${BASE}/Processes`);
}

export function createProcess(body: SaveProcessRequest): Design {
  return post<DesignDto>(`${BASE}/Processes`, body);
}

export function getDesign(id: string): Design {
  return get<DesignDto>(`${BASE}/Processes/${id}`);
}

export function renameProcess(id: string, body: SaveProcessRequest): Design {
  return put<DesignDto>(`${BASE}/Processes/${id}`, body);
}

// The design as it is now becomes a version; new requests start on it only once an administrator chooses it.
export function saveVersion(id: string): Design {
  return post<DesignDto>(`${BASE}/Processes/${id}/Versions`, {});
}

export function saveStep(id: string, body: SaveStepRequest): Design {
  return put<DesignDto>(`${BASE}/Steps/${id}`, body);
}

export function deleteStep(id: string): Design {
  return del<DesignDto>(`${BASE}/Steps/${id}`);
}

export function addAction(stepId: string, body: SaveActionRequest): Design {
  return post<DesignDto>(`${BASE}/Steps/${stepId}/Actions`, body);
}

export function renameAction(id: string, body: SaveActionRequest): Design {
  return put<DesignDto>(`${BASE}/Actions/${id}`, body);
}

export function deleteAction(id: string): Design {
  return del<DesignDto>(`${BASE}/Actions/${id}`);
}

// Scheduled starts (the start step): the process starts by itself at set times, on someone's behalf.
export function addSchedule(stepId: string, body: AddScheduleRequest): Design {
  return post<DesignDto>(`${BASE}/Steps/${stepId}/Schedules`, body);
}

export function deleteSchedule(id: string): Design {
  return del<DesignDto>(`${BASE}/Schedules/${id}`);
}

/** Clears the problem that stopped it: it runs again when due. */
export function retrySchedule(id: string): Design {
  return post<DesignDto>(`${BASE}/Schedules/${id}/Retry`, {});
}

// Sub-processes (a task step): the processes it starts when a process arrives at it, and waits for.
export function addSubProcess(stepId: string, body: AddSubProcessRequest): Design {
  return post<DesignDto>(`${BASE}/Steps/${stepId}/SubProcesses`, body);
}

export function deleteSubProcess(id: string): Design {
  return del<DesignDto>(`${BASE}/SubProcesses/${id}`);
}

/** The started process's start action, for a start with several (null: its start's one action). */
export function setSubProcessStart(id: string, body: SetSubProcessStartRequest): Design {
  return put<DesignDto>(`${BASE}/SubProcesses/${id}/StartAction`, body);
}

/** The action the step takes by itself once its sub-processes have all finished (null: a person acts). */
export function setSubProcessesDone(stepId: string, body: SetSubProcessesDoneRequest): Design {
  return put<DesignDto>(`${BASE}/Steps/${stepId}/SubProcessesDone`, body);
}

/** A sub-process's start forms (how many start, with what): writes its skeleton once (development machine). */
export function addSubProcessCode(id: string): Promise<ConditionFileDto> {
  return post<ConditionFileDto>(`${BASE}/SubProcesses/${id}/Code`, {});
}

export function openSubProcessCode(id: string, editor: string): Promise<void> {
  return post<void>(`${BASE}/SubProcesses/${id}/Code/Open`, { editor });
}

export function addPath(actionId: string, body: AddPathRequest): Design {
  return post<DesignDto>(`${BASE}/Actions/${actionId}/Paths`, body);
}

/** Where an existing path leads from now on (it keeps its action, GUID and condition). */
export function movePath(id: string, toStepId: string): Design {
  return put<DesignDto>(`${BASE}/Paths/${id}`, { toStepId });
}

export function deletePath(id: string): Design {
  return del<DesignDto>(`${BASE}/Paths/${id}`);
}

/** Development only: opens the path's condition file in an editor on this machine (one of design.editors). */
export function openCondition(id: string, editor: string): Promise<void> {
  return post<void>(`${BASE}/Paths/${id}/Condition/Open`, { editor });
}

/** Development only: writes the path's condition file; answers its path and the design. */
/** A step's code on arriving ("enter") or on leaving ("exit"): writes its skeleton once (development machine). */
export function addStepCode(stepId: string, kind: StepCodeKind): Promise<ConditionFileDto> {
  return post<ConditionFileDto>(`${BASE}/Steps/${stepId}/Code/${kind}`, {});
}

export function openStepCode(stepId: string, kind: StepCodeKind, editor: string): Promise<void> {
  return post<void>(`${BASE}/Steps/${stepId}/Code/${kind}/Open`, { editor });
}

export type StepCodeKind = "enter" | "exit";

/** Development only: the action's own [Action] code - written once (Saves/On<Step><Action>.cs), or the file binding it. */
export function addActionCode(actionId: string): Promise<ConditionFileDto> {
  return post<ConditionFileDto>(`${BASE}/Actions/${actionId}/Code`, {});
}

export function openActionCode(actionId: string, editor: string): Promise<void> {
  return post<void>(`${BASE}/Actions/${actionId}/Code/Open`, { editor });
}

export function addCondition(id: string): Promise<ConditionFileDto> {
  return post<ConditionFileDto>(`${BASE}/Paths/${id}/Condition`, {});
}

/** Development only: "Remove condition" - deletes the condition file while it is the designer's untouched skeleton. */
export function removeCondition(id: string): Design {
  return del<DesignDto>(`${BASE}/Paths/${id}/Condition`);
}
