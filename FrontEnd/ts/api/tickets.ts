import { del, get, post, put } from "./http.js";
import type { MoveTicketRequest, TicketCreatedDto, TicketDeletedDto, TicketDto, TicketMoveFormDto } from "./types.js";

// A ticket of the work tracker, named by its key (ERP-12). Every change answers with the ticket as it is afterwards.
const ticket = (key: string): string => `Tickets/${encodeURIComponent(key)}`;

export function getTicket(key: string): Promise<TicketDto> {
  return get<TicketDto>(ticket(key));
}

/** Sets one field: title, description, environment, priority, owner, parent, dueDate, startdate, sprint, points, estimate, remaining, resolution, flagged ("true" / "false"). The value is an Id, a day (yyyy-MM-dd), a number or the text; null clears it. */
export function setTicketField(key: string, field: string, value: string | null): Promise<TicketDto> {
  return put<TicketDto>(ticket(key), { field, value });
}

/** Takes a transition of the ticket's workflow (the backend lists the ones allowed from where it is). */
export function moveTicket(key: string, transitionId: string): Promise<TicketDto> {
  return post<TicketDto>(`${ticket(key)}/Transitions/${transitionId}`, {});
}

export function addComment(key: string, body: string): Promise<TicketDto> {
  return post<TicketDto>(`${ticket(key)}/Comments`, { body });
}

export function editComment(commentId: string, body: string): Promise<TicketDto> {
  return put<TicketDto>(`Tickets/Comments/${commentId}`, { body });
}

export function deleteComment(commentId: string): Promise<TicketDto> {
  return del<TicketDto>(`Tickets/Comments/${commentId}`);
}

/** Attaches files uploaded before (api/files.ts → uploadFile). */
export function addTicketFiles(key: string, fileIds: string[]): Promise<TicketDto> {
  return post<TicketDto>(`${ticket(key)}/Files`, { fileIds });
}

export function removeTicketFile(key: string, fileId: string): Promise<TicketDto> {
  return del<TicketDto>(`${ticket(key)}/Files/${fileId}`);
}

/** The ticket's labels, all of them (a name the project has not used yet becomes one of its labels). */
export function setTicketLabels(key: string, names: string[]): Promise<TicketDto> {
  return put<TicketDto>(`${ticket(key)}/Labels`, { names });
}

/** Links it to another ticket by its key; outward: this ticket is the side that reads the type's outward name ("blocks"). */
export function addTicketLink(key: string, typeId: string, otherKey: string, outward: boolean): Promise<TicketDto> {
  return post<TicketDto>(`${ticket(key)}/Links`, { typeId, otherKey, outward });
}

export function removeTicketLink(key: string, linkId: string): Promise<TicketDto> {
  return del<TicketDto>(`${ticket(key)}/Links/${linkId}`);
}

/** The people watching it, all of them (someone who may only see the project adds or removes only themselves). */
export function setTicketWatchers(key: string, people: string[]): Promise<TicketDto> {
  return put<TicketDto>(`${ticket(key)}/Watchers`, { people });
}

/** Logs time: how long ("1h 30m"), when it started (UTC; null: now), a note. */
export function logWork(key: string, duration: string, startedAt: string | null, note: string | null): Promise<TicketDto> {
  return post<TicketDto>(`${ticket(key)}/Worklogs`, { duration, startedAt, note });
}

export function removeWorklog(key: string, worklogId: string): Promise<TicketDto> {
  return del<TicketDto>(`${ticket(key)}/Worklogs/${worklogId}`);
}

/** A copy of the ticket in its project (the answer names the new ticket). */
export function copyTicket(key: string): Promise<TicketCreatedDto> {
  return post<TicketCreatedDto>(`${ticket(key)}/Copies`, {});
}

export function deleteTicket(key: string): Promise<TicketDeletedDto> {
  return del<TicketDeletedDto>(ticket(key));
}

/** Its fix or affects versions, all of them (the project's; an archived one only stays where it was). */
export function setTicketVersions(key: string, kind: "Fix" | "Affects", ids: string[]): Promise<TicketDto> {
  return put<TicketDto>(`${ticket(key)}/Versions`, { kind, ids });
}

/** Its components, all of them. */
export function setTicketComponents(key: string, ids: string[]): Promise<TicketDto> {
  return put<TicketDto>(`${ticket(key)}/Components`, { ids });
}

/** The caller's own vote for it, or taking it back. */
export function voteTicket(key: string, vote: boolean): Promise<TicketDto> {
  return put<TicketDto>(`${ticket(key)}/Vote`, { vote });
}

/** A link to a web page (http or https); without a title the address is its name. */
export function addWebLink(key: string, url: string, title: string | null): Promise<TicketDto> {
  return post<TicketDto>(`${ticket(key)}/WebLinks`, { url, title });
}

export function removeWebLink(key: string, linkId: string): Promise<TicketDto> {
  return del<TicketDto>(`${ticket(key)}/WebLinks/${linkId}`);
}

/** Reacts to a comment with an emoji; the same one again takes it back. */
export function reactToComment(commentId: string, emoji: string): Promise<TicketDto> {
  return post<TicketDto>(`Tickets/Comments/${commentId}/Reactions`, { emoji });
}

/** Where it may move: the projects the caller may create tickets in, with their types and statuses - or why it cannot. */
export function getTicketMoveForm(key: string): Promise<TicketMoveFormDto> {
  return get<TicketMoveFormDto>(`${ticket(key)}/MoveForm`);
}

/** Moves it (and its sub-tasks) to another project; the answer is the ticket there, with its new key. */
export function moveTicketToProject(key: string, body: MoveTicketRequest): Promise<TicketDto> {
  return post<TicketDto>(`${ticket(key)}/Move`, body);
}
