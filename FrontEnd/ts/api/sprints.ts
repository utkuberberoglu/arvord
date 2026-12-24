import { del, get, post, put } from "./http.js";
import type { BacklogDto, CompleteSprintRequest, SaveSprintRequest, SprintCompleteFormDto } from "./types.js";

// A project's sprint (the work tracker), by its Id. Only someone who administers the project changes one; every
// change answers with the project's backlog as it is afterwards. A sprint is made in its project (api/projects.ts).
const sprint = (id: string): string => `Sprints/${id}`;

/** Its name, goal and planned end day (yyyy-MM-dd; null: none yet). */
export function saveSprint(id: string, body: SaveSprintRequest): Promise<BacklogDto> {
  return put<BacklogDto>(sprint(id), body);
}

/** Starts it, with the name, goal and end day it runs with. */
export function startSprint(id: string, body: SaveSprintRequest): Promise<BacklogDto> {
  return post<BacklogDto>(`${sprint(id)}/Start`, body);
}

/** What the "Complete sprint" window shows: how it ends and where its open tickets may go. */
export function getSprintCompleteForm(id: string): Promise<SprintCompleteFormDto> {
  return get<SprintCompleteFormDto>(`${sprint(id)}/CompleteForm`);
}

/** Completes the running sprint; its unfinished tickets go to a new sprint, the sprint named, or the backlog. */
export function completeSprint(id: string, body: CompleteSprintRequest): Promise<BacklogDto> {
  return post<BacklogDto>(`${sprint(id)}/Complete`, body);
}

/** Removes a sprint that has not started; its tickets go back to the backlog. */
export function deleteSprint(id: string): Promise<BacklogDto> {
  return del<BacklogDto>(sprint(id));
}
