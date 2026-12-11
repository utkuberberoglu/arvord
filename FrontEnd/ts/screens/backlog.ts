import { createSprint, getBacklog, hasFeature, moveBacklogTicket } from "../api/projects.js";
import type { TicketPermission } from "../api/projectPermissions.js";
import { deleteSprint, saveSprint, startSprint } from "../api/sprints.js";
import type { BacklogDto, BacklogSprintDto, BacklogTicketDto } from "../api/types.js";
import type { ProjectTabs } from "../components/project-tabs.js";
import type { SprintComplete } from "../components/sprint-complete.js";
import type { TicketCreate } from "../components/ticket-create.js";
import {
  avatar, dropSpot, element, errorText, formatDay, hideError, pageLink, personFilter, priorityChip, showError, showMenu, textElement,
} from "../dom.js";
import type { DropSpot, MenuEntry } from "../dom.js";
import { t } from "../i18n.js";
import { followProject } from "../live.js";

// A project's backlog (the work tracker): its open sprints with their tickets - the running one first - and then
// the tickets planned nowhere. What is in which section, the order, a sprint's state and its sums are the backend's
// answer; the screen draws them. Dragging a ticket gives it a new place, and dropping it in another section puts it
// in that sprint (or back in the backlog): one request, and the answer is the backlog afterwards. Someone with "Manage
// sprints" makes, edits, starts, completes and removes sprints here; dragging (planning) needs "Plan tickets", "+ Create
// ticket" "Create tickets" (the caller's detailed permissions, ProjectHeaderDto.allowed). The filters only narrow what is
// shown. A project without Sprints (Kanban) shows only the backlog and no sprint control; one without Estimation shows
// no story points.

const BACKLOG = ""; // the section of the tickets in no sprint
const NO_EPIC = "none";

const code = new URLSearchParams(location.search).get("project") ?? "";
let shown: BacklogDto = {};
let saving = false;
let dragging: HTMLElement | null = null;
let removing = "";  // the sprint asked to be removed, waiting for a yes
let editing = "";   // the sprint the sprint window is about
let starting = false; // whether saving the sprint window also starts the sprint
const folded = new Set<string>(); // the sections folded shut, while the page is open
const filter = { text: "", owner: "", mine: false, type: "", epic: "" };

/** Whether the caller has the detailed permission in the project (none on an archived one). */
const may = (permission: TicketPermission): boolean => shown.project?.allowed?.includes(permission) === true;

/** What the caller may do here: plan (drag rows), create tickets, manage sprints. */
interface Rights {
  plan: boolean;
  create: boolean;
  sprints: boolean;
}

export async function renderBacklog(): Promise<void> {
  wireFilters();
  wireDrag();
  wireSprintDialog();
  const create = element<TicketCreate>("ticket-create");
  element("project-tabs").addEventListener("create-ticket", () => void create.open(code));
  create.addEventListener("ticket-created", () => void load(() => getBacklog(code)));
  element("sprint-complete").addEventListener("sprint-completed", (event) => {
    shown = (event as CustomEvent<BacklogDto>).detail;
    render();
  });
  await load(() => getBacklog(code));
  // Someone else's change on the project is drawn too (not while a row is dragged or a change is on its way).
  followProject(() => shown.project?.id, () => load(() => getBacklog(code)), () => saving || dragging !== null);
}

async function load(send: () => Promise<BacklogDto>): Promise<void> {
  hideError();
  try {
    shown = await send();
    render();
  } catch (error) {
    showError(error);
  }
}

// A change: the screen waits for the answer and draws the backlog from it (nothing is moved on its own).
async function save(send: () => Promise<BacklogDto>): Promise<void> {
  if (saving) return;
  saving = true;
  element("backlog-status").textContent = t("common.saving");
  hideError();
  try {
    shown = await send();
  } catch (error) {
    showError(error);
  } finally {
    saving = false;
    element("backlog-status").textContent = "";
    if (shown.project) render();
  }
}

const tickets = (n: number): string => t(n === 1 ? "backlogPage.ticketOne" : "backlogPage.ticketMany", { count: n });

// ---- Drawing --------------------------------------------------------------------------------

function render(): void {
  const project = shown.project;
  element<ProjectTabs>("project-tabs").project = project;
  if (project?.code) document.title = t("backlogPage.docTitle", { code: project.code });
  const rights: Rights = { plan: may("ticket.schedule"), create: may("ticket.create"), sprints: may("project.sprints") };
  element("backlog-toolbar").hidden = false;
  drawPeople();
  drawTypes();
  drawEpics();
  const sprints = hasFeature(project, "Sprints") ? shown.sprints ?? [] : [];
  element("backlog").replaceChildren(
    ...sprints.map((s) => drawSprint(s, rights)),
    drawBacklog(rights),
  );
  applyFilters();
}

interface Section {
  /** The sprint's Id; "" for the backlog. */
  id: string;
  heading: (HTMLElement | string)[];
  actions: HTMLElement[];
  /** What stands between the heading and the rows (a goal, a question). */
  under: HTMLElement[];
  rows: BacklogTicketDto[];
  empty: string;
}

function button(label: string, className: string, action: () => void): HTMLButtonElement {
  const el = textElement("button", label, className);
  el.type = "button";
  el.addEventListener("click", action);
  return el;
}

function drawSection(s: Section, rights: Rights): HTMLElement {
  const section = document.createElement("details");
  section.className = "card backlog-section";
  section.dataset["sprint"] = s.id;
  section.open = !folded.has(s.id);
  section.addEventListener("toggle", () => {
    if (section.open) folded.delete(s.id);
    else folded.add(s.id);
  });

  const summary = document.createElement("summary");
  const heading = document.createElement("div");
  heading.className = "backlog-heading";
  heading.append(...s.heading, textElement("span", "", "backlog-meta backlog-count"));
  const actions = document.createElement("div");
  actions.className = "backlog-actions";
  actions.append(...s.actions);
  // A button in the heading does its own work; it does not fold the section.
  actions.addEventListener("click", (event) => event.preventDefault());
  summary.append(heading, actions);

  const list = document.createElement("ul");
  list.className = "backlog-rows";
  list.append(...s.rows.map((ticket) => drawRow(ticket, rights.plan)));
  const empty = textElement("p", s.empty, "backlog-empty");
  empty.hidden = s.rows.length > 0;
  section.append(summary, ...s.under, list, empty);
  if (rights.create) {
    section.append(button(t("boardPage.createTicket"), "btn-link backlog-add", () =>
      void element<TicketCreate>("ticket-create").open(code, s.id === BACKLOG ? {} : { sprintId: s.id })));
  }
  return section;
}

function drawSprint(s: BacklogSprintDto, rights: Rights): HTMLElement {
  const id = s.id ?? "";
  const running = s.state === "Active";
  const heading: (HTMLElement | string)[] = [textElement("strong", s.name ?? "")];
  if (running) heading.push(textElement("span", t("backlogPage.running"), "backlog-running"));
  heading.push(textElement("span", sprintDays(s), s.isOverdue ? "backlog-meta is-overdue" : "backlog-meta"), sprintSums(s));

  const actions: HTMLElement[] = [];
  if (rights.sprints) {
    if (running) {
      actions.push(button(t("boardPage.completeSprint"), "btn-secondary", () => void element<SprintComplete>("sprint-complete").open(id)));
    } else {
      // Why it cannot be started (another one runs, it is empty) is the backend's answer.
      const start = button(t("backlogPage.startSprint"), "btn-secondary", () => openSprintDialog(s, true));
      start.disabled = Boolean(s.startProblem);
      start.title = s.startProblem ?? "";
      actions.push(start);
    }
    const more = button("⋯", "btn-link backlog-more", () => {
      const entries: MenuEntry[] = [{ label: t("backlogPage.editSprint"), run: () => openSprintDialog(s, false) }];
      if (!running) {
        entries.push({
          label: t("backlogPage.removeSprintAsk"),
          run: () => {
            removing = id;
            folded.delete(id); // the question is asked inside the section
            render();
          },
        });
      }
      const box = more.getBoundingClientRect();
      showMenu(element("sprint-menu"), box.left, box.bottom + 4, entries);
    });
    more.setAttribute("aria-label", t("backlogPage.moreFor", { name: s.name ?? t("backlogPage.theSprint") }));
    more.setAttribute("aria-haspopup", "menu");
    actions.push(more);
  }

  const under: HTMLElement[] = [];
  if (s.goal) under.push(textElement("p", s.goal, "backlog-goal"));
  if (removing === id) under.push(removeQuestion(s));
  return drawSection({
    id,
    heading,
    actions,
    under,
    rows: s.tickets ?? [],
    empty: rights.plan ? t("backlogPage.dragHere") : t("backlogPage.sprintEmpty"),
  }, rights);
}

function drawBacklog(rights: Rights): HTMLElement {
  return drawSection({
    id: BACKLOG,
    heading: [textElement("strong", t("projectTabs.backlog"))],
    actions: rights.sprints && hasFeature(shown.project, "Sprints")
      ? [button(t("backlogPage.createSprint"), "btn-secondary", () => void save(() => createSprint(code)))]
      : [],
    under: [],
    rows: shown.backlog ?? [],
    empty: t("backlogPage.backlogEmpty"),
  }, rights);
}

// When the sprint runs (or that it has not started), as its heading says it.
function sprintDays(s: BacklogSprintDto): string {
  if (s.state !== "Active") return s.endDate ? t("backlogPage.plannedToEnd", { day: formatDay(s.endDate) }) : t("backlogPage.notStarted");
  const days = `${formatDay(s.startedAt)} – ${formatDay(s.endDate)}`;
  return s.isOverdue ? t("backlogPage.pastEnd", { days }) : days;
}

// The sprint's tickets by where they stand (to do, in progress, done), then its story points.
function sprintSums(s: BacklogSprintDto): HTMLElement {
  const box = document.createElement("span");
  box.className = "backlog-sums";
  const chip = (category: string, label: string, n: number): HTMLElement => {
    const el = textElement("span", String(n), "ticket-status");
    el.dataset["category"] = category;
    el.title = t("backlogPage.sumTitle", { label, tickets: tickets(n) });
    return el;
  };
  box.append(chip("ToDo", t("backlogPage.toDo"), s.toDoCount ?? 0), chip("InProgress", t("backlogPage.inProgress"), s.inProgressCount ?? 0), chip("Done", t("backlogPage.done"), s.doneCount ?? 0));
  const points = s.points ?? 0;
  if (points > 0 && hasFeature(shown.project, "Estimation")) {
    box.append(textElement("span", s.state === "Active" ? t("backlogPage.pointsDone", { done: s.donePoints ?? 0, points }) : t("backlogPage.points", { points }), "backlog-meta"));
  }
  return box;
}

function removeQuestion(s: BacklogSprintDto): HTMLElement {
  const id = s.id ?? "";
  const count = (s.tickets ?? []).length;
  const bar = document.createElement("div");
  bar.className = "confirm-bar";
  const name = s.name ?? t("backlogPage.thisSprint");
  const buttons = document.createElement("div");
  buttons.className = "confirm-actions";
  buttons.append(
    button(t("backlogPage.keepIt"), "btn-secondary", () => {
      removing = "";
      render();
    }),
    button(t("backlogPage.removeSprint"), "btn-danger", () => {
      removing = "";
      void save(() => deleteSprint(id));
    }),
  );
  bar.append(
    textElement("p", count === 0 ? t("backlogPage.removeAsk", { name }) : t("backlogPage.removeAskTickets", { name, tickets: tickets(count) })),
    buttons,
  );
  return bar;
}

function drawRow(ticket: BacklogTicketDto, canPlan: boolean): HTMLLIElement {
  const row = document.createElement("li");
  row.className = "backlog-row";
  Object.assign(row.dataset, {
    id: ticket.id ?? "",
    category: ticket.category ?? "",
    owner: ticket.ownerId ?? "",
    type: ticket.type ?? "",
    epic: ticket.parentId ?? "",
    text: `${ticket.key ?? ""} ${ticket.title ?? ""}`.toLowerCase(),
  });
  row.draggable = canPlan;

  const title = pageLink(`ticket.html?key=${encodeURIComponent(ticket.key ?? "")}`, ticket.title);
  title.className = "backlog-row-title";
  title.draggable = false; // the row is what is dragged, not its link
  row.append(textElement("span", ticket.type ?? "", "ticket-type"), textElement("span", ticket.key ?? "", "ticket-key"), title);
  if (ticket.parentKey) {
    const parent = textElement("span", ticket.parentTitle ?? ticket.parentKey, "ticket-parent");
    parent.title = `${ticket.parentKey} ${ticket.parentTitle ?? ""}`;
    row.append(parent);
  }
  const status = textElement("span", ticket.status ?? "", "ticket-status");
  status.dataset["category"] = ticket.category ?? "";
  row.append(status);
  if (ticket.priority) row.append(priorityChip(ticket.priority, ticket.priorityLevel));
  if (hasFeature(shown.project, "Estimation")) {
    const points = textElement("span", ticket.storyPoints === null || ticket.storyPoints === undefined ? "–" : String(ticket.storyPoints), "ticket-points");
    points.title = t("boardPage.storyPoints");
    row.append(points);
  }
  row.append(avatar(ticket.ownerName, ticket.ownerId));
  return row;
}

// ---- Filters (what is shown, not what there is) ---------------------------------------------

function wireFilters(): void {
  element<HTMLInputElement>("backlog-search").addEventListener("input", (event) => {
    filter.text = (event.target as HTMLInputElement).value.trim().toLowerCase();
    applyFilters();
  });
  element<HTMLInputElement>("backlog-mine").addEventListener("change", (event) => {
    filter.mine = (event.target as HTMLInputElement).checked;
    applyFilters();
  });
  element<HTMLSelectElement>("backlog-type").addEventListener("change", (event) => {
    filter.type = (event.target as HTMLSelectElement).value;
    applyFilters();
  });
  element<HTMLSelectElement>("backlog-epic").addEventListener("change", (event) => {
    filter.epic = (event.target as HTMLSelectElement).value;
    applyFilters();
  });
}

function drawPeople(): void {
  const people = shown.people ?? [];
  if (!people.some((p) => p.id === filter.owner)) filter.owner = "";
  element("backlog-people").replaceChildren(...personFilter(people, filter.owner, (id) => {
    filter.owner = id;
    drawPeople();
    applyFilters();
  }));
}

function drawTypes(): void {
  const types = shown.types ?? [];
  if (!types.includes(filter.type)) filter.type = "";
  const select = element<HTMLSelectElement>("backlog-type");
  select.replaceChildren(new Option(t("boardPage.all"), ""), ...types.map((type) => new Option(type, type)));
  select.value = filter.type;
}

function drawEpics(): void {
  const epics = shown.epics ?? [];
  if (epics.length === 0 || (filter.epic !== NO_EPIC && !epics.some((e) => e.id === filter.epic))) filter.epic = "";
  const select = element<HTMLSelectElement>("backlog-epic");
  select.replaceChildren(
    new Option(t("boardPage.all"), ""),
    new Option(t("boardPage.noEpic"), NO_EPIC),
    ...epics.map((e) => new Option(`${e.key ?? ""} ${e.title ?? ""}`, e.id ?? "")),
  );
  select.value = filter.epic;
  const label = select.closest<HTMLElement>("label");
  if (label !== null) label.hidden = epics.length === 0;
}

function applyFilters(): void {
  const me = shown.userId ?? "";
  const filtered = filter.text !== "" || filter.owner !== "" || filter.mine || filter.type !== "" || filter.epic !== "";
  for (const section of element("backlog").querySelectorAll<HTMLElement>(".backlog-section")) {
    const rows = [...section.querySelectorAll<HTMLElement>(".backlog-row")];
    let visible = 0;
    for (const row of rows) {
      const owner = row.dataset["owner"] ?? "";
      const epic = row.dataset["epic"] ?? "";
      const show = (filter.text === "" || (row.dataset["text"] ?? "").includes(filter.text))
        && (filter.owner === "" || owner === filter.owner)
        && (!filter.mine || owner === me)
        && (filter.type === "" || row.dataset["type"] === filter.type)
        && (filter.epic === "" || (filter.epic === NO_EPIC ? epic === "" : epic === filter.epic));
      row.hidden = !show;
      if (show) visible++;
    }
    const count = section.querySelector(".backlog-count");
    if (count !== null) count.textContent = filtered ? t("backlogPage.countOf", { shown: visible, tickets: tickets(rows.length) }) : tickets(rows.length);
  }
}

// ---- Dragging a ticket ----------------------------------------------------------------------

/** The rows of a section as they are seen, without the one being dragged. */
function others(section: HTMLElement): HTMLElement[] {
  return [...section.querySelectorAll<HTMLElement>(".backlog-row")].filter((r) => !r.hidden && r !== dragging);
}

function clearSpot(): void {
  for (const marked of element("backlog").querySelectorAll(".is-drop-before, .is-drop-after, .is-drop-target")) {
    marked.classList.remove("is-drop-before", "is-drop-after", "is-drop-target");
  }
}

function endDrag(): void {
  dragging?.classList.remove("is-dragging");
  dragging = null;
  clearSpot();
}

function wireDrag(): void {
  const backlog = element("backlog");
  const target = (at: EventTarget | null): HTMLElement | null =>
    dragging === null || !(at instanceof Element) ? null : at.closest<HTMLElement>(".backlog-section");

  backlog.addEventListener("dragstart", (event) => {
    const source = event.target instanceof Element ? event.target.closest<HTMLElement>(".backlog-row") : null;
    if (source === null || !source.draggable || saving || event.dataTransfer === null) {
      event.preventDefault();
      return;
    }
    dragging = source;
    event.dataTransfer.effectAllowed = "move";
    event.dataTransfer.setData("text/plain", source.dataset["id"] ?? ""); // Firefox needs data to start a drag
    requestAnimationFrame(() => {
      if (dragging === source) source.classList.add("is-dragging");
    });
  });

  backlog.addEventListener("dragover", (event) => {
    const section = target(event.target);
    clearSpot();
    if (section === null) return;
    event.preventDefault();
    section.classList.add("is-drop-target");
    const spot = dropSpot(others(section), event.clientY);
    if (spot.below !== null) spot.below.classList.add("is-drop-before");
    else spot.above?.classList.add("is-drop-after");
  });

  backlog.addEventListener("drop", (event) => {
    event.preventDefault();
    const section = target(event.target);
    const source = dragging;
    const spot = section === null ? null : dropSpot(others(section), event.clientY);
    endDrag();
    if (source !== null && section !== null && spot !== null) place(source, section, spot);
  });

  backlog.addEventListener("dragend", endDrag);
}

// The row dropped in a section at a spot: the section says the sprint (the backlog: none), the spot the place.
function place(row: HTMLElement, section: HTMLElement, spot: DropSpot): void {
  if (row.closest(".backlog-section") === section) {
    // Dropped where it already is: nothing to do.
    const seen = [...section.querySelectorAll<HTMLElement>(".backlog-row")].filter((r) => !r.hidden);
    const at = seen.indexOf(row);
    if ((seen[at - 1] ?? null) === spot.above && (seen[at + 1] ?? null) === spot.below) return;
  }
  void save(() => moveBacklogTicket(code, {
    ticketId: row.dataset["id"] ?? "",
    sprintId: section.dataset["sprint"] || null,
    aboveId: spot.above?.dataset["id"] ?? null,
    belowId: spot.below?.dataset["id"] ?? null,
  }));
}

// ---- The sprint window: its name, goal and end; "Start sprint" also starts it ----------------

// A day counted from today, as a date input takes it.
function dayFromNow(days: number): string {
  const day = new Date();
  day.setDate(day.getDate() + days);
  const two = (n: number): string => String(n).padStart(2, "0");
  return `${day.getFullYear()}-${two(day.getMonth() + 1)}-${two(day.getDate())}`;
}

function sprintForm(): { dialog: HTMLDialogElement; form: HTMLFormElement; name: HTMLInputElement; goal: HTMLTextAreaElement; end: HTMLInputElement; error: HTMLElement } {
  const dialog = element<HTMLDialogElement>("sprint-dialog");
  const form = dialog.querySelector("form")!;
  const control = <T extends HTMLElement>(name: string): T => form.elements.namedItem(name) as unknown as T;
  return {
    dialog,
    form,
    name: control<HTMLInputElement>("name"),
    goal: control<HTMLTextAreaElement>("goal"),
    end: control<HTMLInputElement>("end"),
    error: dialog.querySelector<HTMLElement>("[data-error]")!,
  };
}

function wireSprintDialog(): void {
  const { dialog, form, name, goal, end, error } = sprintForm();
  dialog.querySelector("[data-close]")?.addEventListener("click", () => dialog.close());
  element("sprint-weeks").addEventListener("click", (event) => {
    const weeks = event.target instanceof HTMLElement ? Number(event.target.dataset["weeks"] ?? "0") : 0;
    if (weeks > 0) end.value = dayFromNow(7 * weeks);
  });
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (!form.reportValidity()) return;
    error.hidden = true;
    const body = { name: name.value, goal: goal.value, endDate: end.value || null };
    try {
      shown = await (starting ? startSprint(editing, body) : saveSprint(editing, body));
      dialog.close();
      render();
    } catch (failure) {
      error.textContent = errorText(failure);
      error.hidden = false;
    }
  });
}

function openSprintDialog(s: BacklogSprintDto, start: boolean): void {
  const { dialog, name, goal, end, error } = sprintForm();
  editing = s.id ?? "";
  starting = start;
  element("sprint-dialog-title").textContent = start ? t("backlogPage.startName", { name: s.name ?? t("backlogPage.sprint") }) : t("backlogPage.editSprint");
  const note = element("sprint-dialog-note");
  note.hidden = !start;
  note.textContent = t("backlogPage.willBeIn", { tickets: tickets((s.tickets ?? []).length) });
  name.value = s.name ?? "";
  goal.value = s.goal ?? "";
  // A sprint that runs has an end day; one that only waits may not have one yet.
  end.required = start || s.state === "Active";
  end.value = s.endDate ?? (start ? dayFromNow(14) : "");
  const submit = dialog.querySelector<HTMLButtonElement>("button[type=submit]");
  if (submit !== null) submit.textContent = start ? t("backlogPage.startSprint") : t("common.save");
  error.hidden = true;
  dialog.showModal();
  name.focus();
}
