import { del, download, get, post, put } from "./http.js";
import type { TicketPermission } from "./projectPermissions.js";
import type {
  BacklogDto, BoardDto, ComponentRequest, CreateProjectRequest, CreateTicketRequest, MoveBacklogTicketRequest, MoveCardRequest,
  NewProjectFormDto, ProjectCreatedDto, ProjectDeletedDto, ProjectHeaderDto, ProjectReleasesDto, ProjectSettingsDto, ProjectsDto,
  ReleaseRequest, SaveBoardRequest, SaveProjectRequest, SaveWorkflowRequest, TicketCreatedDto, TicketFormDto, TicketListDto,
  TrashedProjectDto, TypeFieldRequest, VersionRequest,
} from "./types.js";
import type { SaveTicketFilterRequest, SprintReportDto, TicketBulkDto, TicketBulkRequest, TicketFiltersDto } from "./types.js";
import type { ComponentReportDto, FlowReportDto, PerformanceReportDto, TimeReportDto, VersionReportDto } from "./types.js";

// The work tracker's projects. A project is named by its code (ERP); who may see and do what is the backend's.
const project = (code: string): string => `Projects/${encodeURIComponent(code)}`;

/** What a project can turn on (the backend's ProjectFeatureRules): the Backlog page, Sprints in it, story points. */
export type ProjectFeature = "Backlog" | "Sprints" | "Estimation";

/** Whether the project has the feature on - the one test every page asks (the pages and fields it shows follow it). */
export function hasFeature(project: ProjectHeaderDto | null | undefined, feature: ProjectFeature): boolean {
  return (project?.features ?? []).includes(feature);
}

/**
 * Whether the caller may do it in the project (ProjectHeaderDto.allowed, the backend's TicketPermissions) - the one test the
 * screens ask before they offer a control; the backend refuses the same request anyway.
 */
export function may(project: ProjectHeaderDto | null | undefined, permission: TicketPermission): boolean {
  return (project?.allowed ?? []).includes(permission);
}

/** The projects the caller may see: the active ones, or the archived ones. */
export function getProjects(archived = false): Promise<ProjectsDto> {
  return get<ProjectsDto>(archived ? "Projects?archived=true" : "Projects");
}

/** The projects removed to the trash, the latest first (for someone who may create projects). */
export function getProjectTrash(): Promise<TrashedProjectDto[]> {
  return get<TrashedProjectDto[]>("Projects/Trash");
}

/** Brings a project back from the trash; the answer is the trash afterwards. */
export function restoreProject(id: string): Promise<TrashedProjectDto[]> {
  return post<TrashedProjectDto[]>(`Projects/Trash/${id}/Restore`, undefined);
}

/** What the "New project" window offers (the templates to start from, people, categories, colours). */
export function getNewProjectForm(): Promise<NewProjectFormDto> {
  return get<NewProjectFormDto>("Projects/NewForm");
}

export function createProject(body: CreateProjectRequest): Promise<ProjectCreatedDto> {
  return post<ProjectCreatedDto>("Projects", body);
}

export function getBoard(code: string): Promise<BoardDto> {
  return get<BoardDto>(`${project(code)}/Board`);
}

/** Moves a card (a transition and/or its place between two cards); the answer is the board afterwards. */
export function moveCard(code: string, body: MoveCardRequest): Promise<BoardDto> {
  return post<BoardDto>(`${project(code)}/Board/Moves`, body);
}

/** The project's open sprints with their tickets, and the tickets planned nowhere. */
export function getBacklog(code: string): Promise<BacklogDto> {
  return get<BacklogDto>(`${project(code)}/Backlog`);
}

/** Puts a ticket in a sprint (null: the backlog) and/or between two tickets; the answer is the backlog afterwards. */
export function moveBacklogTicket(code: string, body: MoveBacklogTicketRequest): Promise<BacklogDto> {
  return post<BacklogDto>(`${project(code)}/Backlog/Moves`, body);
}

/** Makes the project's next sprint (named by count, not started); the answer is the backlog afterwards. */
export function createSprint(code: string): Promise<BacklogDto> {
  return post<BacklogDto>(`${project(code)}/Sprints`, undefined);
}

/** What the "Create ticket" window offers in the project. */
export function getTicketForm(code: string): Promise<TicketFormDto> {
  return get<TicketFormDto>(`${project(code)}/TicketForm`);
}

export function createTicket(code: string, body: CreateTicketRequest): Promise<TicketCreatedDto> {
  return post<TicketCreatedDto>(`${project(code)}/Tickets`, body);
}

/** The Tickets list: the query is the page's own address (q, type, status, owner, priority, sprint, hideDone, sort, desc, take). */
export function getTicketList(code: string, query: string): Promise<TicketListDto> {
  return get<TicketListDto>(`${project(code)}/Tickets${query ? `?${query}` : ""}`);
}

/** The project's Settings screen. Every write below answers with the settings afterwards. */
export function getProjectSettings(code: string): Promise<ProjectSettingsDto> {
  return get<ProjectSettingsDto>(`${project(code)}/Settings`);
}

/** Name, code, lead, description, category and colour (all sent). A new code: the old one keeps opening the project's tickets. */
export function saveProject(code: string, body: SaveProjectRequest): Promise<ProjectSettingsDto> {
  return put<ProjectSettingsDto>(project(code), body);
}

export function deleteProject(code: string): Promise<ProjectDeletedDto> {
  return del<ProjectDeletedDto>(project(code));
}

/** Which features the project has on (the backend refuses Sprints without Backlog, or Sprints off while one runs). */
export function saveProjectFeatures(code: string, features: string[]): Promise<ProjectSettingsDto> {
  return put<ProjectSettingsDto>(`${project(code)}/Features`, { features });
}

/** Archives the project (read only, out of the list) or brings it back. */
export function setProjectArchived(code: string, archived: boolean): Promise<ProjectSettingsDto> {
  return put<ProjectSettingsDto>(`${project(code)}/Archived`, { archived });
}

export function saveProjectTypes(code: string, typeIds: string[]): Promise<ProjectSettingsDto> {
  return put<ProjectSettingsDto>(`${project(code)}/Types`, { typeIds });
}

/** A type's custom fields in the project, in order, and which ones a new ticket must fill. */
export function saveTypeFields(code: string, typeId: string, fields: TypeFieldRequest[]): Promise<ProjectSettingsDto> {
  return put<ProjectSettingsDto>(`${project(code)}/Types/${typeId}/Fields`, { fields });
}

export function saveBoard(code: string, body: SaveBoardRequest): Promise<ProjectSettingsDto> {
  return put<ProjectSettingsDto>(`${project(code)}/Board`, body);
}

export function saveProjectWorkflow(code: string, workflowId: string, body: SaveWorkflowRequest): Promise<ProjectSettingsDto> {
  return put<ProjectSettingsDto>(`${project(code)}/Workflows/${workflowId}`, body);
}

/** A new workflow of the project's own (2026-12-10: each ticket type may follow its own, as in Jira). */
export function addProjectWorkflow(code: string, name: string): Promise<ProjectSettingsDto> {
  return post<ProjectSettingsDto>(`${project(code)}/Workflows`, { name });
}

/** Removes a workflow of the project's own that no type follows. */
export function deleteProjectWorkflow(code: string, workflowId: string): Promise<ProjectSettingsDto> {
  return del<ProjectSettingsDto>(`${project(code)}/Workflows/${workflowId}`);
}

/** A type's tickets follow another of the project's own workflows from now on. */
export function setTypeWorkflow(code: string, typeId: string, workflowId: string): Promise<ProjectSettingsDto> {
  return put<ProjectSettingsDto>(`${project(code)}/Types/${typeId}/Workflow`, { workflowId });
}

/** The project's versions (with their tickets done) and components. Every write below answers with them afterwards. */
export function getReleases(code: string): Promise<ProjectReleasesDto> {
  return get<ProjectReleasesDto>(`${project(code)}/Releases`);
}

/** The versions, the whole list in its order (one left out is removed: its tickets lose it). */
export function saveVersions(code: string, versions: VersionRequest[]): Promise<ProjectReleasesDto> {
  return put<ProjectReleasesDto>(`${project(code)}/Versions`, { versions });
}

/** Releases a version (its day; its unfinished tickets may move to another) or takes the release back. */
export function setVersionReleased(code: string, versionId: string, body: ReleaseRequest): Promise<ProjectReleasesDto> {
  return put<ProjectReleasesDto>(`${project(code)}/Versions/${versionId}/Released`, body);
}

/** The components, the whole list (one left out is removed: its tickets lose it). */
export function saveComponents(code: string, components: ComponentRequest[]): Promise<ProjectReleasesDto> {
  return put<ProjectReleasesDto>(`${project(code)}/Components`, { components });
}

/** Saves the Tickets list's filter under a name (the caller's, shared, or the board's quick filter). Every filter write answers with the filters afterwards. */
export function saveTicketFilter(code: string, body: SaveTicketFilterRequest): Promise<TicketFiltersDto> {
  return post<TicketFiltersDto>(`${project(code)}/Filters`, body);
}

/** A saved filter's name, sharing and what it lets through (all sent; it stays the caller's or the board's). */
export function changeTicketFilter(code: string, filterId: string, body: SaveTicketFilterRequest): Promise<TicketFiltersDto> {
  return put<TicketFiltersDto>(`${project(code)}/Filters/${filterId}`, body);
}

export function deleteTicketFilter(code: string, filterId: string): Promise<TicketFiltersDto> {
  return del<TicketFiltersDto>(`${project(code)}/Filters/${filterId}`);
}

/** One change for up to 100 tickets of the project; the answer says, ticket by ticket, what happened. */
export function changeTickets(code: string, body: TicketBulkRequest): Promise<TicketBulkDto> {
  return post<TicketBulkDto>(`${project(code)}/Tickets/Bulk`, body);
}

/** The sprint reports: a sprint's burndown (none given: the running one, else the latest closed) and the last closed sprints' velocity. */
export function getSprintReports(code: string, sprintId: string): Promise<SprintReportDto> {
  return get<SprintReportDto>(`${project(code)}/Reports${sprintId ? `?sprint=${encodeURIComponent(sprintId)}` : ""}`);
}

/** The work reports' period (yyyy-MM-dd days; none: the last 30 days) and the time report's group and person. */
export interface WorkReportPeriod {
  from?: string;
  to?: string;
  group?: string;
  person?: string;
}

// Only the values given go into the address.
function periodQuery(period: WorkReportPeriod, more: Record<string, string> = {}): string {
  const params = new URLSearchParams(Object.entries({ ...period, ...more }).filter(([, value]) => value) as [string, string][]);
  return params.size > 0 ? `?${params}` : "";
}

export function getVersionReport(code: string, versionId: string): Promise<VersionReportDto> {
  return get<VersionReportDto>(`${project(code)}/Reports/Version${versionId ? `?version=${encodeURIComponent(versionId)}` : ""}`);
}

export function getComponentReport(code: string): Promise<ComponentReportDto> {
  return get<ComponentReportDto>(`${project(code)}/Reports/Components`);
}

export function getTimeReport(code: string, period: WorkReportPeriod): Promise<TimeReportDto> {
  return get<TimeReportDto>(`${project(code)}/Reports/Time${periodQuery(period)}`);
}

/** The time report as a file of that format (CSV...). */
export function downloadTimeReport(code: string, period: WorkReportPeriod, format: string): Promise<void> {
  return download("GET", `${project(code)}/Reports/Time/File${periodQuery(period, { format })}`);
}

export function getPerformanceReport(code: string, period: WorkReportPeriod): Promise<PerformanceReportDto> {
  return get<PerformanceReportDto>(`${project(code)}/Reports/Performance${periodQuery({ from: period.from, to: period.to })}`);
}

export function getFlowReport(code: string, period: WorkReportPeriod): Promise<FlowReportDto> {
  return get<FlowReportDto>(`${project(code)}/Reports/Flow${periodQuery({ from: period.from, to: period.to })}`);
}
