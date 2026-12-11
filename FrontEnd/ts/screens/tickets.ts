import { changeTicketFilter, changeTickets, deleteTicketFilter, getTicketList, hasFeature, may as mayIn, saveTicketFilter } from "../api/projects.js";
import type { TicketPermission } from "../api/projectPermissions.js";
import { moveTicket, setTicketField } from "../api/tickets.js";
import type { TicketBulkDto, TicketFilterDto, TicketListDto, TicketListQuery, TicketRowDto } from "../api/types.js";
import type { ProjectTabs } from "../components/project-tabs.js";
import type { TicketCreate } from "../components/ticket-create.js";
import { avatar, element, errorText, formatDate, formatDay, hideError, lineDrawing, pageLink, personFilter, priorityChip, showError, showMenu, textElement } from "../dom.js";
import type { MenuEntry } from "../dom.js";
import { t } from "../i18n.js";
import { followProject } from "../live.js";

// A project's Tickets list (the work tracker; Jira's list, user decision 2026-10-30): its tickets as a table. The
// filters, the sort and how many rows are the page's address - a link opens the same list - and the backend filters,
// sorts and cuts it (only the rows shown are read). A row's status (the moves its workflow allows, as on the board) and
// its assignee (the project's workers) change in place for someone with "Move tickets" / "Assign tickets" (the caller's
// detailed permissions, ProjectHeaderDto.allowed; "Create ticket" in the bar needs "Create tickets"); every change is one
// request, then the list is read again. A click elsewhere on a row opens the ticket. The project's features decide two
// columns: Sprint (and its filter) with Sprints, Points with Estimation.
// Saved filters (2026-11-06): "Filters" lists the caller's, the shared ones and the board's quick filters (the backend's
// order); choosing one puts its query in the address like the page's own controls. "Save filter…" saves the list's filter
// - shared, or as the board's quick filter for whoever administers the project; the one put on last is renamed, updated
// or deleted there when the caller may change it. Bulk change: ticked rows (100 at most) take one change together from a
// bar at the bottom of the window - Edit fields, Change status, Delete, each only with its permission; the ones that did
// not change stay ticked, with the reasons in a line over the list.

const code = new URLSearchParams(location.search).get("project") ?? "";
// The address's filters: what the backend's TicketListQuery takes (the same names).
const FILTERS = ["q", "type", "status", "owner", "priority", "sprint", "label", "component", "hideDone", "sort", "desc", "take"] as const;
type Filter = (typeof FILTERS)[number];
const MOST = 100; // a bulk change takes this many tickets at most (TicketBulkService.Most)
let shown: TicketListDto = {};
let saving = false;
let searchTimer = 0;
// The columns the project's features and the caller's permissions show (render sets them, the rows follow).
let columns = { sprint: true, points: true, pick: false };
let selected = new Set<string>();             // the rows ticked for a bulk change (ids; only rows shown)
let chosen = "";                              // the saved filter put on the list last
let editing: TicketFilterDto | null = null;   // the saved filter the filter window renames (null: a new one)
let asked: (() => Promise<void>) | null = null; // what the change window's button does

/** Whether the caller has the detailed permission in the project (none on an archived one). */
const may = (permission: TicketPermission): boolean => mayIn(shown.project, permission);

export async function renderTickets(): Promise<void> {
  wireFilters();
  wireSaved();
  wireBulk();
  element("project-tabs").addEventListener("create-ticket", () => void element<TicketCreate>("ticket-create").open(code));
  element("ticket-create").addEventListener("ticket-created", () => void load());
  await load();
  // Someone else's change on the project is drawn too (not while a change of a row is on its way).
  followProject(() => shown.project?.id, load, () => saving);
}

// ---- The address ----------------------------------------------------------------------------

function param(name: Filter): string {
  return new URLSearchParams(location.search).get(name) ?? "";
}

// Sets filters in the address (an empty value removes it) and reads the list again.
function setFilters(values: Partial<Record<Filter, string>>): void {
  const params = new URLSearchParams(location.search);
  for (const [name, value] of Object.entries(values)) {
    if (value) params.set(name, value);
    else params.delete(name);
  }
  history.replaceState(null, "", `${location.pathname}?${params.toString()}`);
  void load();
}

function query(): string {
  const params = new URLSearchParams();
  for (const name of FILTERS) {
    const value = param(name);
    if (value) params.set(name, value);
  }
  return params.toString();
}

function filtering(): boolean {
  return FILTERS.some((name) => !["sort", "desc", "take"].includes(name) && param(name) !== "");
}

// The list's filter now, to save (the address's values in TicketListQuery's shape).
function currentQuery(): TicketListQuery {
  const text = (name: Filter): string | null => param(name) || null;
  return {
    q: text("q"), type: text("type"), status: text("status"), owner: text("owner"), priority: text("priority"),
    sprint: text("sprint"), label: text("label"), component: text("component"), hideDone: param("hideDone") === "true", sort: text("sort"),
    desc: param("desc") === "true", take: param("take") ? Number(param("take")) : null,
  };
}

// A saved filter on the list: its query becomes the address, as the page's own controls set it.
function useFilter(saved: TicketFilterDto): void {
  chosen = saved.id ?? "";
  const kept: TicketListQuery = saved.query ?? {};
  const values = Object.fromEntries(FILTERS.map((name): [Filter, string] => {
    const value = kept[name];
    return [name, value === null || value === undefined || value === false ? "" : String(value)];
  })) as Record<Filter, string>;
  element<HTMLInputElement>("tickets-search").value = values.q;
  element<HTMLInputElement>("tickets-hide-done").checked = values.hideDone === "true";
  setFilters(values);
}

// ---- Loading --------------------------------------------------------------------------------

async function load(): Promise<void> {
  hideError();
  try {
    shown = await getTicketList(code, query());
    render();
  } catch (error) {
    showError(error);
  }
}

// A change in a row: the screen waits for the answer, then reads the list again (nothing changes on its own).
async function save(send: () => Promise<unknown>): Promise<void> {
  if (saving) return;
  saving = true;
  element("tickets-saving").textContent = t("common.saving");
  hideError();
  try {
    await send();
    shown = await getTicketList(code, query());
  } catch (error) {
    showError(error);
  } finally {
    saving = false;
    element("tickets-saving").textContent = "";
    render();
  }
}

// ---- Filters --------------------------------------------------------------------------------

function wireFilters(): void {
  const search = element<HTMLInputElement>("tickets-search");
  search.value = param("q");
  search.addEventListener("input", () => {
    window.clearTimeout(searchTimer);
    searchTimer = window.setTimeout(() => setFilters({ q: search.value.trim() }), 300);
  });
  const selects: [string, Filter][] = [["tickets-type", "type"], ["tickets-status", "status"], ["tickets-priority", "priority"], ["tickets-sprint", "sprint"], ["tickets-label", "label"],
    ["tickets-component", "component"]];
  for (const [id, name] of selects) {
    element<HTMLSelectElement>(id).addEventListener("change", (event) => setFilters({ [name]: (event.target as HTMLSelectElement).value }));
  }
  const hideDone = element<HTMLInputElement>("tickets-hide-done");
  hideDone.checked = param("hideDone") === "true";
  hideDone.addEventListener("change", () => setFilters({ hideDone: hideDone.checked ? "true" : "" }));
  // The Filter panel closes when anything outside it is clicked.
  const panel = element<HTMLDetailsElement>("tickets-filter-panel");
  document.addEventListener("click", (event) => {
    if (panel.open && !panel.contains(event.target as Node)) panel.open = false;
  });
  element<HTMLSelectElement>("tickets-take").addEventListener("change", (event) => setFilters({ take: (event.target as HTMLSelectElement).value }));
  element("tickets-clear").addEventListener("click", () => {
    search.value = "";
    hideDone.checked = false;
    chosen = "";
    setFilters({ q: "", type: "", status: "", owner: "", priority: "", sprint: "", label: "", component: "", hideDone: "" });
  });
  // A heading sorts by its column; again: the other way.
  for (const th of element("tickets-table").querySelectorAll<HTMLElement>("th[data-sort]")) {
    th.querySelector("button")?.addEventListener("click", () => {
      const column = th.dataset["sort"] ?? "key";
      const same = (param("sort") || "key") === column;
      setFilters({ sort: column === "key" ? "" : column, desc: same && param("desc") !== "true" ? "true" : "" });
    });
  }
  // A click on a row opens its ticket - but not on what changes the row in place, nor on its tick.
  element("tickets-rows").addEventListener("click", (event) => {
    const target = event.target instanceof Element ? event.target : null;
    if (!target || target.closest("a, button, select, input, .tickets-pick")) return;
    const link = target.closest("tr")?.querySelector<HTMLAnchorElement>("a.tickets-title");
    if (!link) return;
    if (event.ctrlKey || event.metaKey) window.open(link.href, "_blank");
    else window.location.assign(link.href);
  });
}

function options(select: HTMLSelectElement, all: string, items: readonly { id?: string; name?: string | null }[], chosen: string, extra: [string, string][] = []): void {
  const first = new Option(all, "");
  select.replaceChildren(first, ...extra.map(([value, label]) => new Option(label, value)), ...items.map((i) => new Option(i.name ?? "", i.id ?? "")));
  select.value = chosen;
}

function drawFilters(): void {
  options(element<HTMLSelectElement>("tickets-type"), t("boardPage.all"), shown.types ?? [], param("type"));
  // Statuses grouped by their category (to do, in progress, done).
  const status = element<HTMLSelectElement>("tickets-status");
  const groups = new Map<string, HTMLOptGroupElement>();
  const labels: Record<string, string> = { ToDo: t("backlogPage.toDo"), InProgress: t("backlogPage.inProgress"), Done: t("backlogPage.done") };
  for (const s of shown.statuses ?? []) {
    const category = s.category ?? "";
    if (!groups.has(category)) {
      const group = document.createElement("optgroup");
      group.label = labels[category] ?? category;
      groups.set(category, group);
    }
    groups.get(category)!.append(new Option(s.name ?? "", s.id ?? ""));
  }
  status.replaceChildren(new Option(t("boardPage.all"), ""), ...groups.values());
  status.value = param("status");
  options(element<HTMLSelectElement>("tickets-priority"), t("boardPage.all"), shown.priorities ?? [], param("priority"), [["none", t("boardPage.noPriority")]]);
  options(element<HTMLSelectElement>("tickets-sprint"), t("boardPage.all"), shown.sprints ?? [], param("sprint"), [["backlog", t("ticketsPage.backlogNoSprint")]]);
  // Without Sprints the filter goes - unless the address still narrows by one (Clear filters takes it away).
  element("tickets-sprint-filter").hidden = !columns.sprint && param("sprint") === "";
  options(element<HTMLSelectElement>("tickets-label"), t("boardPage.all"), shown.labels ?? [], param("label"), []);
  element("tickets-label-filter").hidden = (shown.labels ?? []).length === 0 && param("label") === "";
  options(element<HTMLSelectElement>("tickets-component"), t("boardPage.all"), shown.components ?? [], param("component"), [["none", t("ticketsPage.noComponent")]]);
  element("tickets-component-filter").hidden = (shown.components ?? []).length === 0 && param("component") === "";
  // The panel's button says how many of its filters are in use.
  const inUse = (["type", "status", "priority", "sprint", "label", "component"] as const).filter((name) => param(name) !== "").length
    + (param("hideDone") === "true" ? 1 : 0);
  element("tickets-filter-summary").textContent = inUse > 0 ? t("ticketsPage.filterCount", { count: inUse }) : t("ticketsPage.filter");

  // The people, then the caller themselves ("me": whoever looks) and nobody.
  const owner = param("owner");
  const toggle = (value: string, label: string, content: Node): HTMLButtonElement => {
    const button = document.createElement("button");
    button.type = "button";
    button.setAttribute("aria-pressed", String(owner === value));
    button.setAttribute("aria-label", label);
    button.append(content);
    button.addEventListener("click", () => setFilters({ owner: owner === value ? "" : value }));
    return button;
  };
  const me = toggle("me", t("boardPage.onlyMine"), document.createTextNode(t("ticketsPage.me")));
  me.className = "tickets-me";
  const unassigned = toggle("none", t("ticketsPage.onlyUnassigned"), avatar(null));
  unassigned.title = t("boardPage.unassigned");
  element("tickets-people").replaceChildren(
    ...personFilter(shown.people ?? [], owner, (id) => setFilters({ owner: id })),
    me,
    unassigned,
  );

  const take = element<HTMLSelectElement>("tickets-take");
  take.replaceChildren(...(shown.takes ?? []).map((n) => new Option(String(n), String(n))));
  take.value = String(shown.take ?? "");
}

// ---- Saved filters --------------------------------------------------------------------------

function wireSaved(): void {
  element("tickets-filters").addEventListener("click", () => {
    const box = element("tickets-filters").getBoundingClientRect();
    showMenu(element("tickets-menu"), box.left, box.bottom + 4, savedEntries());
  });
  const dialog = element<HTMLDialogElement>("filter-dialog");
  const form = dialog.querySelector("form")!;
  const input = (name: string): HTMLInputElement => form.querySelector<HTMLInputElement>(`[name="${name}"]`)!;
  const error = dialog.querySelector<HTMLElement>("[data-error]")!;
  dialog.querySelector("[data-close]")?.addEventListener("click", () => dialog.close());
  // The board's quick filters are everyone's anyway.
  input("board").addEventListener("change", () => { input("shared").disabled = input("board").checked; });
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (!form.reportValidity()) return;
    error.hidden = true;
    const name = input("name").value.trim();
    const board = editing === null && input("board").checked;
    const body = { name, query: editing?.query ?? currentQuery(), shared: input("shared").checked, forBoard: board };
    try {
      const answer = await (editing ? changeTicketFilter(code, editing.id ?? "", body) : saveTicketFilter(code, body));
      chosen = (answer.filters ?? []).find((f) => f.name === name && (f.isBoard ?? false) === board)?.id ?? chosen;
      dialog.close();
      await load();
    } catch (failure) {
      error.textContent = errorText(failure);
      error.hidden = false;
    }
  });
}

// The Filters menu: the saved filters, saving the list's filter, and for the one put on last (when the caller may change
// it) renaming it, updating it with the list's filter and deleting it.
function savedEntries(): MenuEntry[] {
  const filters = shown.filters ?? [];
  const entries: MenuEntry[] = filters.map((f) => ({
    label: `${f.id === chosen ? "✓ " : ""}${f.name ?? ""}${f.isBoard ? t("ticketsPage.onBoard") : !f.isMine ? t("ticketsPage.byOwner", { name: f.ownerName ?? "" }) : f.isShared ? t("ticketsPage.shared") : ""}`,
    run: () => useFilter(f),
  }));
  entries.push({ label: t("ticketsPage.saveFilterAsk"), run: () => openFilter(null) });
  const current = filters.find((f) => f.id === chosen && f.canChange);
  if (current) {
    const name = current.name ?? "";
    const id = current.id ?? "";
    entries.push(
      { label: t("ticketsPage.renameAsk", { name }), run: () => openFilter(current) },
      { label: t("ticketsPage.updateWith", { name }), run: () => void save(() => changeTicketFilter(code, id, { name, query: currentQuery(), shared: current.isShared === true })) },
      {
        label: t("ticketsPage.deleteAsk", { name }),
        run: () => ask(t("ticketsPage.deleteQuestion", { name }), current.isBoard ? t("ticketsPage.deleteBoard") : current.isShared ? t("ticketsPage.deleteShared") : t("ticketsPage.deleteOwn"),
          [], t("ticketsPage.deleteFilter"), true, () => save(async () => {
            await deleteTicketFilter(code, id);
            chosen = "";
          })),
      },
    );
  }
  return entries;
}

// The filter window: a new filter (the list's own; the board's choice for whoever administers the project) or a saved
// one renamed (its query stays).
function openFilter(saved: TicketFilterDto | null): void {
  editing = saved;
  const dialog = element<HTMLDialogElement>("filter-dialog");
  const input = (name: string): HTMLInputElement => dialog.querySelector<HTMLInputElement>(`[name="${name}"]`)!;
  element("filter-dialog-title").textContent = saved ? t("ticketsPage.rename", { name: saved.name ?? "" }) : t("ticketsPage.saveFilter");
  input("name").value = saved?.name ?? "";
  input("shared").checked = saved?.isShared === true;
  input("shared").disabled = false;
  input("board").checked = false;
  element("filter-shared").hidden = saved?.isBoard === true;
  element("filter-board").hidden = saved !== null || shown.project?.canAdmin !== true;
  dialog.querySelector<HTMLElement>("[data-error]")!.hidden = true;
  dialog.showModal();
  input("name").focus();
}

// ---- Bulk change ----------------------------------------------------------------------------

// The bar's icons: our own 16 px line drawings on a 24 grid (dom.ts → lineDrawing).
const ICONS: Record<string, string> = {
  edit: "M4 20h4L19 9l-4-4L4 16v4zM13 7l4 4",
  status: "M4 12h13M12 6l6 6-6 6",
  delete: "M5 7h14M10 7V4h4v3M7 7l1 13h8l1-13",
  close: "M6 6l12 12M18 6L6 18",
};

// A field of "Edit fields": its change (TicketBulkRequest.Change), the permission the same change needs on the ticket
// page, whether the project shows it, and the value to choose.
interface FieldChange {
  label: string;
  change: string;
  needs: TicketPermission;
  on?: boolean;
  field: () => HTMLElement;
}

function wireBulk(): void {
  for (const button of element("tickets-bulk").querySelectorAll<HTMLElement>("[data-icon]")) {
    button.prepend(lineDrawing(ICONS[button.dataset["icon"] ?? ""] ?? "", "tickets-bulk-icon"));
  }
  const pickAll = (all: boolean): void => {
    selected = all ? new Set((shown.rows ?? []).slice(0, MOST).map((r) => r.id ?? "")) : new Set<string>();
    drawPicked();
  };
  element<HTMLInputElement>("tickets-all").addEventListener("change", (event) => pickAll((event.target as HTMLInputElement).checked));
  element("tickets-pick-all").addEventListener("click", () => pickAll(true));
  element("tickets-unpick").addEventListener("click", () => {
    pickAll(false);
    element("tickets-result").hidden = true;
  });
  const text = (): string => t("ticketsPage.eachOnItsOwn");
  element("tickets-edit").addEventListener("click", () => {
    // The field first; its value's control follows the field chosen.
    const fields = fieldChanges();
    const which = choice(t("ticketsPage.field"), fields.map((f): [string, string] => [f.change, f.label]));
    const select = which.querySelector("select")!;
    const value = document.createElement("div");
    const show = (): void => value.replaceChildren(fields.find((f) => f.change === select.value)?.field() ?? "");
    select.addEventListener("change", show);
    show();
    ask(t("ticketsPage.editFieldsOf", { tickets: tickets(selected.size) }), text(), [which, value], t("ticketsPage.change"), false,
      () => bulk(select.value, value.querySelector<HTMLInputElement | HTMLSelectElement>("input, select")?.value.trim() ?? ""));
  });
  element("tickets-move").addEventListener("click", () => {
    const status = choice(t("common.status"), optionsOf(shown.statuses));
    ask(t("ticketsPage.changeStatusOf", { tickets: tickets(selected.size) }), text(), [status], t("ticketsPage.change"), false, () => bulk("status", status.querySelector("select")!.value));
  });
  element("tickets-delete").addEventListener("click", () => {
    const count = tickets(selected.size);
    ask(t("ticketsPage.deleteTickets", { tickets: count }), t("ticketsPage.deleteText"), [], t("ticketsPage.deleteCount", { tickets: count }), true, () => bulk("delete", ""));
  });
  const dialog = element<HTMLDialogElement>("ask-dialog");
  const form = dialog.querySelector("form")!;
  dialog.querySelector("[data-close]")?.addEventListener("click", () => dialog.close());
  // The window closes and the change runs: "Saving…", then the list and the answer's line (or the refusal) on the page.
  form.addEventListener("submit", (event) => {
    event.preventDefault();
    if (!form.reportValidity() || asked === null) return;
    dialog.close();
    void asked();
  });
}

// The change window: a title, what will happen, the choices (none: a yes), and its button.
function ask(title: string, text: string, controls: readonly HTMLElement[], ok: string, danger: boolean, run: () => Promise<void>): void {
  const dialog = element<HTMLDialogElement>("ask-dialog");
  element("ask-dialog-title").textContent = title;
  dialog.querySelector("[data-text]")!.textContent = text;
  dialog.querySelector("[data-control]")!.replaceChildren(...controls);
  const button = dialog.querySelector<HTMLButtonElement>("[data-ok]")!;
  button.textContent = ok;
  button.className = danger ? "btn-danger" : "btn-primary";
  asked = run;
  dialog.showModal();
  (controls[0]?.querySelector<HTMLElement>("input, select") ?? button).focus();
}

const tickets = (n: number): string => t(n === 1 ? "backlogPage.ticketOne" : "backlogPage.ticketMany", { count: n });
const optionsOf = (items: readonly { id?: string; name?: string | null }[] | null | undefined): [string, string][] =>
  (items ?? []).map((i) => [i.id ?? "", i.name ?? ""]);

// A choice of a bulk change: one of the list's own options.
function choice(label: string, values: readonly [string, string][]): HTMLLabelElement {
  const field = textElement("label", label, "field");
  const select = document.createElement("select");
  select.append(...values.map(([value, text]) => new Option(text, value)));
  field.append(select);
  return field;
}

// A label to put on: any name (a new one makes a project label), the project's own offered.
function labelField(): HTMLLabelElement {
  const field = textElement("label", t("ticketsPage.label"), "field");
  const input = document.createElement("input");
  input.required = true;
  input.autocomplete = "off";
  input.setAttribute("list", "bulk-labels");
  const names = document.createElement("datalist");
  names.id = "bulk-labels";
  names.append(...(shown.labels ?? []).map((l) => new Option(l.name ?? "")));
  field.append(input, names);
  return field;
}

// The fields "Edit fields" offers: only those the caller may change.
function fieldChanges(): FieldChange[] {
  const all: FieldChange[] = [
    { label: t("boardPage.assignee"), change: "owner", needs: "ticket.assign", field: () => choice(t("boardPage.assignee"), [["", t("boardPage.unassigned")], ...optionsOf(shown.workers)]) },
    { label: t("boardPage.priority"), change: "priority", needs: "ticket.edit", field: () => choice(t("boardPage.priority"), optionsOf(shown.priorities)) },
    { label: t("ticketsPage.sprint"), change: "sprint", needs: "ticket.edit", on: columns.sprint, field: () => choice(t("ticketsPage.sprint"), [["", t("ticketsPage.backlogNoSprint")], ...optionsOf(shown.sprints)]) },
    { label: t("ticketsPage.addLabel"), change: "labels.add", needs: "ticket.edit", field: labelField },
    { label: t("ticketsPage.removeLabel"), change: "labels.remove", needs: "ticket.edit", on: (shown.labels ?? []).length > 0, field: () => choice(t("ticketsPage.label"), (shown.labels ?? []).map((l): [string, string] => [l.name ?? "", l.name ?? ""])) },
    { label: t("ticketsPage.fixVersion"), change: "fixversion", needs: "ticket.edit", field: () => choice(t("ticketsPage.fixVersion"), [["", t("common.none")], ...optionsOf(shown.versions)]) },
  ];
  return all.filter((f) => f.on !== false && may(f.needs));
}

// One change for the ticked tickets; the answer says ticket by ticket what happened, and the ones that did not change stay ticked.
function bulk(change: string, value: string): Promise<void> {
  return save(async () => {
    const answer = await changeTickets(code, { ticketIds: [...selected], change, value: value || null });
    showResult(answer);
  });
}

function showResult(answer: TicketBulkDto): void {
  const failed = (answer.results ?? []).filter((r) => r.problem);
  selected = new Set(failed.map((r) => r.ticketId ?? ""));
  const line = element("tickets-result");
  line.textContent = t("ticketsPage.changed", { count: answer.changed ?? 0 })
    + (failed.length > 0 ? t("ticketsPage.notChanged", { count: failed.length, list: failed.map((r) => `${r.key || "?"} – ${r.problem ?? ""}`).join("; ") }) : "");
  line.hidden = false;
  line.scrollIntoView({ block: "nearest" });
}

// The actions the caller may take on ticked tickets (none: no ticks at all).
const mayBulk = (): boolean => fieldChanges().length > 0 || may("ticket.transition") || may("ticket.delete");

// The ticks as chosen: the rows', the heading's (all shown / some), and the bar at the bottom while some are ticked -
// with only the actions the caller may take.
function drawPicked(): void {
  const boxes = [...element("tickets-rows").querySelectorAll<HTMLInputElement>("input[data-id]")];
  for (const box of boxes) {
    box.checked = selected.has(box.dataset["id"] ?? "");
    box.disabled = !box.checked && selected.size >= MOST;
  }
  const all = element<HTMLInputElement>("tickets-all");
  const most = Math.min(boxes.length, MOST);
  all.checked = selected.size > 0 && selected.size >= most;
  all.indeterminate = selected.size > 0 && selected.size < most;
  element("tickets-bulk").hidden = selected.size === 0;
  element("tickets-picked").textContent = t(selected.size >= MOST ? "ticketsPage.selectedMost" : "ticketsPage.selected", { count: selected.size });
  element("tickets-pick-all").hidden = selected.size >= most;
  element("tickets-edit").hidden = fieldChanges().length === 0;
  element("tickets-move").hidden = !may("ticket.transition");
  element("tickets-delete").hidden = !may("ticket.delete");
}

// ---- Drawing --------------------------------------------------------------------------------

function render(): void {
  const project = shown.project;
  element<ProjectTabs>("project-tabs").project = project;
  if (project?.code) document.title = t("ticketsPage.docTitle", { code: project.code });
  element("tickets-toolbar").hidden = !project;
  columns = { sprint: hasFeature(project, "Sprints"), points: hasFeature(project, "Estimation"), pick: false };
  columns.pick = mayBulk();
  const table = element("tickets-table");
  table.querySelector<HTMLElement>('th[data-sort="sprint"]')!.hidden = !columns.sprint;
  table.querySelector<HTMLElement>('th[data-sort="points"]')!.hidden = !columns.points;
  table.querySelector<HTMLElement>("th.tickets-pick")!.hidden = !columns.pick;
  drawFilters();

  const rows = shown.rows ?? [];
  const total = shown.total ?? 0;
  element("tickets-count").hidden = total === 0;
  element("tickets-showing").textContent = rows.length < total ? t("ticketsPage.showing", { shown: rows.length, count: total }) : tickets(total);

  const sort = param("sort") || "key";
  const desc = param("desc") === "true";
  for (const th of element("tickets-table").querySelectorAll<HTMLElement>("th[data-sort]")) {
    if (th.dataset["sort"] === sort) th.setAttribute("aria-sort", desc ? "descending" : "ascending");
    else th.removeAttribute("aria-sort");
  }

  // Only rows shown stay ticked.
  const ids = new Set(rows.map((r) => r.id ?? ""));
  selected = columns.pick ? new Set([...selected].filter((id) => ids.has(id))) : new Set<string>();
  element("tickets-card").hidden = rows.length === 0;
  element("tickets-rows").replaceChildren(...rows.map((r) => drawRow(r)));
  drawPicked();
  element("tickets-empty").hidden = rows.length > 0;
  const filtered = filtering();
  element("tickets-empty-text").textContent = filtered ? t("ticketsPage.noMatch") : may("ticket.create") ? t("boardPage.noTicketsCreate") : t("boardPage.noTickets");
  element("tickets-clear").hidden = !filtered;
}

function drawRow(r: TicketRowDto): HTMLTableRowElement {
  const row = document.createElement("tr");
  row.dataset["category"] = r.category ?? "";

  if (columns.pick) {
    const id = r.id ?? "";
    const box = document.createElement("input");
    box.type = "checkbox";
    box.dataset["id"] = id;
    box.setAttribute("aria-label", t("ticketsPage.select", { key: r.key ?? "" }));
    box.addEventListener("change", () => {
      if (box.checked) selected.add(id);
      else selected.delete(id);
      drawPicked();
    });
    const pick = cellOf(box);
    pick.className = "tickets-pick";
    row.append(pick);
  }

  const ticket = document.createElement("td");
  const what = textElement("span", "", "tickets-ticket");
  const type = textElement("span", r.type ?? "", "ticket-type");
  type.dataset["kind"] = r.kind ?? "";
  const title = pageLink(`ticket.html?key=${encodeURIComponent(r.key ?? "")}`, r.title);
  title.className = "tickets-title";
  what.append(type, textElement("span", r.key ?? "", "ticket-key"), title, ...(r.labels ?? []).map((l) => textElement("span", l, "ticket-label")));
  ticket.append(what);

  const assignee = document.createElement("td");
  assignee.append(may("ticket.assign") ? ownerSelect(r) : person(r.ownerName, r.ownerId, t("boardPage.unassigned")));

  const points = textElement("td", r.storyPoints === null || r.storyPoints === undefined ? "" : String(r.storyPoints), "num");
  row.append(
    ticket,
    cellOf(statusControl(r)),
    assignee,
    cellOf(r.priority ? priorityChip(r.priority, r.priorityLevel) : textElement("span", "—")),
    cellOf(person(r.reporterName, r.reporterId, "")),
    ...(columns.sprint ? [textElement("td", r.sprint ?? "")] : []),
    ...(columns.points ? [points] : []),
    textElement("td", formatDay(r.dueDate)),
    textElement("td", formatDate(r.updatedAt)),
  );
  return row;
}

function cellOf(content: HTMLElement): HTMLTableCellElement {
  const td = document.createElement("td");
  td.append(content);
  return td;
}

function person(name: string | null | undefined, id: string | null | undefined, nobody: string): HTMLElement {
  const box = textElement("span", "", "tickets-person");
  box.append(avatar(name, id), textElement("span", name ?? nobody));
  return box;
}

// The status as a pill; for someone who may move tickets, a button that offers its moves (the board's moves).
function statusControl(r: TicketRowDto): HTMLElement {
  const moves = may("ticket.transition") ? shown.moves?.[r.moveKey ?? ""] ?? [] : [];
  const pill = textElement(moves.length > 0 ? "button" : "span", r.status ?? "", "ticket-status");
  pill.dataset["category"] = r.category ?? "";
  if (pill instanceof HTMLButtonElement) {
    pill.type = "button";
    pill.setAttribute("aria-haspopup", "menu");
    pill.title = t("ticketsPage.changeTheStatus");
    pill.addEventListener("click", () => {
      const box = pill.getBoundingClientRect();
      showMenu(element("status-menu"), box.left, box.bottom + 4, moves.map((m) => ({
        label: m.name === m.toStatus ? m.name ?? "" : `${m.name} → ${m.toStatus}`,
        run: () => void save(() => moveTicket(r.key ?? "", m.transitionId ?? "")),
      })));
    });
  }
  return pill;
}

// Who has the ticket, chosen among the project's workers.
function ownerSelect(r: TicketRowDto): HTMLSelectElement {
  const select = document.createElement("select");
  select.className = "tickets-owner";
  select.setAttribute("aria-label", t("ticketsPage.assigneeOf", { key: r.key ?? "" }));
  const workers = shown.workers ?? [];
  select.append(new Option(t("boardPage.unassigned"), ""), ...workers.map((w) => new Option(w.name ?? "", w.id ?? "")));
  // Someone who no longer works in the project keeps showing until the ticket is given to another.
  if (r.ownerId && !workers.some((w) => w.id === r.ownerId)) select.append(new Option(r.ownerName ?? "", r.ownerId));
  select.value = r.ownerId ?? "";
  select.addEventListener("change", () => void save(() => setTicketField(r.key ?? "", "owner", select.value || null)));
  return select;
}
