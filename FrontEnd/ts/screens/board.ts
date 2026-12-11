import { getBoard, hasFeature, moveCard } from "../api/projects.js";
import type { TicketPermission } from "../api/projectPermissions.js";
import type { BoardCardDto, BoardColumnDto, BoardDto, BoardMoveDto } from "../api/types.js";
import type { ProjectTabs } from "../components/project-tabs.js";
import type { SprintComplete } from "../components/sprint-complete.js";
import type { TicketCreate } from "../components/ticket-create.js";
import { avatar, dropSpot, element, formatDay, hideError, pageLink, personFilter, priorityChip, showError, showMenu, textElement } from "../dom.js";
import type { DropSpot } from "../dom.js";
import { t, type TextKey } from "../i18n.js";
import { followProject } from "../live.js";

// A project's board (the work tracker): its columns with its tickets as cards. The backend says which column a
// status shows in and which moves a card may make (its workflow's transitions); the screen only draws them. Dragging
// a card to another column takes the transition that leads there (several lead there: a small menu asks which);
// dropping it between two cards also gives it that place. Every move is one request, and the answer is the board
// afterwards - the screen redraws from it. While a sprint runs the board is that sprint's (the backend sends its
// tickets only) and a strip over it says which; a ticket made here starts in it. The filters only narrow what is shown.
// What the caller may do follows their detailed permissions (ProjectHeaderDto.allowed): cards are dragged with "Move
// tickets", "+ Create ticket" needs "Create tickets", "Complete sprint" needs "Manage sprints".
// A column's heading has its count, "count · max limit" with a limit (amber over it: BoardColumnDto.isOverLimit - a warning,
// never refused). Group (the address's lanes=, each viewer's own) puts the cards in folding lanes - by assignee, epic,
// priority or parent - under one row of the columns' headings; a card is dragged only within its lane. The quick filters
// (whoever administers the project saves them) are pills: a card shows when every pressed one lets it through
// (BoardDto.quickFilters, decided in the backend), with the other filters.

const code = new URLSearchParams(location.search).get("project") ?? "";
let shown: BoardDto = {};
let saving = false;
let dragging: HTMLElement | null = null;
const filter = { text: "", owner: "", mine: false, type: "" };
let lanes = new URLSearchParams(location.search).get("lanes") ?? ""; // the grouping (GROUPS' key; "": none)
const folded = new Set<string>();  // the lanes folded ("<grouping>:<lane>")
const pressed = new Set<string>(); // the quick filters on

// A lane: its key ("": the last one, the cards without it) and its name.
interface Lane {
  key: string;
  name: string;
}

// The groupings: what a card's lane is - its key, its name and its place among the lanes (numbers in it compare as
// numbers) - and the last lane's name. Assignees by name, epics in the backlog's order, priorities by their level, a
// sub-task under its parent ticket, a ticket under its component (2026-12-10; its first by name when it has several).
const GROUPS: Record<string, { label: TextKey; rest: TextKey; of: (c: BoardCardDto) => Lane & { rank: string } }> = {
  owner: { label: "boardPage.assignee", rest: "boardPage.unassigned", of: (c) => ({ key: c.ownerId ?? "", name: c.ownerName ?? "", rank: c.ownerName ?? "" }) },
  epic: {
    label: "boardPage.epic", rest: "boardPage.noEpic", of: (c) => {
      const at = (shown.epics ?? []).findIndex((e) => e.id === c.epicId);
      const epic = shown.epics?.[at];
      return { key: epic?.id ?? "", name: `${epic?.key ?? ""} ${epic?.title ?? ""}`, rank: String(at) };
    },
  },
  priority: { label: "boardPage.priority", rest: "boardPage.noPriority", of: (c) => ({ key: c.priority ?? "", name: c.priority ?? "", rank: `${c.priorityLevel ?? 9} ${c.priority ?? ""}` }) },
  parent: {
    label: "boardPage.parent", rest: "boardPage.noParent", of: (c) => c.kind === "SubTask" && c.parentKey
      ? { key: c.parentKey, name: `${c.parentKey} ${c.parentTitle ?? ""}`, rank: c.parentKey }
      : { key: "", name: "", rank: "" },
  },
  component: { label: "boardPage.component", rest: "boardPage.noComponent", of: (c) => ({ key: c.component ?? "", name: c.component ?? "", rank: c.component ?? "" }) },
};
if (GROUPS[lanes] === undefined) lanes = "";

/** Whether the caller has the detailed permission in the project (none on an archived one). */
const may = (permission: TicketPermission): boolean => shown.project?.allowed?.includes(permission) === true;

export async function renderBoard(): Promise<void> {
  wireFilters();
  wireDrag();
  element("project-tabs").addEventListener("create-ticket", createTicket);
  element("ticket-create").addEventListener("ticket-created", () => void load(() => getBoard(code)));
  const complete = element<SprintComplete>("sprint-complete");
  element("board-sprint-complete").addEventListener("click", () => void complete.open(shown.sprint?.id ?? ""));
  complete.addEventListener("sprint-completed", () => void load(() => getBoard(code)));
  await load(() => getBoard(code));
  // Someone else's change on the project is drawn too (not while a card is dragged or a move is on its way).
  followProject(() => shown.project?.id, () => load(() => getBoard(code)), () => saving || dragging !== null);
}

// A ticket made on the board starts in the running sprint (otherwise it would not be on the board).
function createTicket(): void {
  const sprintId = shown.sprint?.id;
  void element<TicketCreate>("ticket-create").open(code, sprintId ? { sprintId } : {});
}

async function load(send: () => Promise<BoardDto>): Promise<void> {
  hideError();
  try {
    shown = await send();
    render();
  } catch (error) {
    showError(error);
  }
}

// A move of a card: the screen waits for the answer and draws the board from it (nothing is moved on its own).
async function save(send: () => Promise<BoardDto>): Promise<void> {
  if (saving) return;
  saving = true;
  element("board-status").textContent = t("common.saving");
  hideError();
  try {
    shown = await send();
  } catch (error) {
    showError(error);
  } finally {
    saving = false;
    element("board-status").textContent = "";
    render();
  }
}

// ---- Drawing --------------------------------------------------------------------------------

function render(): void {
  const project = shown.project;
  element<ProjectTabs>("project-tabs").project = project;
  if (project?.code) document.title = t("boardPage.docTitle", { code: project.code });
  const columns = shown.columns ?? [];
  const canMove = may("ticket.transition");
  const canCreate = may("ticket.create");

  const warning = element("board-warning");
  const unmapped = shown.unmappedCount ?? 0;
  warning.hidden = unmapped === 0;
  if (unmapped > 0) {
    const statuses = (shown.unmappedStatuses ?? []).join(", ");
    warning.textContent = t(unmapped === 1 ? "boardPage.unmappedOne" : "boardPage.unmappedMany", { count: unmapped, statuses });
  }

  const sprint = shown.sprint;
  element("board-sprint").hidden = !sprint;
  if (sprint) {
    element("board-sprint-name").textContent = sprint.name ?? "";
    const end = element("board-sprint-end");
    end.textContent = t(sprint.isOverdue ? "boardPage.wasToEnd" : "boardPage.ends", { day: formatDay(sprint.endDate) });
    end.classList.toggle("is-overdue", sprint.isOverdue === true);
    element("board-sprint-goal").textContent = sprint.goal ?? "";
    element("board-sprint-complete").hidden = !may("project.sprints");
  }

  element("board-toolbar").hidden = columns.length === 0;
  drawPeople();
  drawTypes();
  drawQuick();
  element("board-group").textContent = t("boardPage.group", { name: t(GROUPS[lanes]?.label ?? "common.none") });
  const board = element("board");
  const rows = lanesOf();
  board.classList.toggle("has-lanes", rows !== null);
  board.replaceChildren(...(rows === null
    ? columns.map((column, index) => drawColumn(column, column.cards ?? [], canMove, canCreate && index === 0))
    : [drawHeads(columns), ...rows.map((lane) => drawLane(lane, columns, canMove))]));

  const empty = element("board-empty");
  const cards = columns.reduce((sum, column) => sum + (column.cards?.length ?? 0), 0);
  empty.hidden = columns.length > 0 && cards > 0;
  empty.textContent = columns.length === 0
    ? t("boardPage.noColumns")
    : sprint ? t("boardPage.sprintEmpty")
    : canCreate ? t("boardPage.noTicketsCreate") : t("boardPage.noTickets");
  applyFilters();
}

// A column with the cards given (all its cards, or a lane's: then without its heading - the one over all the lanes - and
// marked with the lane, which a dragged card does not leave).
function drawColumn(column: BoardColumnDto, cards: readonly BoardCardDto[], canMove: boolean, withCreate: boolean, lane?: string): HTMLElement {
  const section = document.createElement("section");
  section.className = "board-column";
  section.dataset["id"] = column.id ?? "";
  // The column's colour: its first status's category (to do, in progress, done).
  section.dataset["category"] = column.statuses?.[0]?.category ?? "";
  const list = document.createElement("ul");
  list.className = "board-cards";
  list.append(...cards.map((c) => drawCard(c, canMove)));
  if (lane === undefined) section.append(drawHead(column), list);
  else {
    section.dataset["lane"] = lane;
    section.append(list);
  }
  // A new ticket starts in its workflow's first status: the button sits under the first column.
  if (withCreate) {
    const add = textElement("button", t("boardPage.createTicket"), "btn-link board-add");
    add.type = "button";
    add.addEventListener("click", createTicket);
    section.append(add);
  }
  return section;
}

// A column's heading: its name, its count right after it (applyFilters writes it; "count · max limit" with a limit, amber
// over it), and what dropping a dragged card there does - always laid out, only hidden: when a drag starts nothing may
// move (the browser ends a drag whose card is no longer under the pointer).
function drawHead(column: BoardColumnDto): HTMLElement {
  const header = document.createElement("header");
  header.dataset["column"] = column.id ?? "";
  const count = textElement("span", "", "board-count");
  if (column.isOverLimit) {
    count.classList.add("is-over");
    count.title = t("boardPage.overLimit", { limit: column.wipLimit ?? "" });
  }
  header.append(textElement("span", column.name ?? "", "board-column-name"), count, textElement("span", " ", "board-drop-hint"));
  header.title = t("boardPage.statuses", { names: (column.statuses ?? []).map((s) => s.name ?? "").join(", ") });
  return header;
}

// With lanes: the columns' headings once, on top.
function drawHeads(columns: readonly BoardColumnDto[]): HTMLElement {
  const row = document.createElement("div");
  row.className = "board-heads";
  row.append(...columns.map((column) => {
    const head = drawHead(column);
    head.className = "board-head";
    head.dataset["category"] = column.statuses?.[0]?.category ?? "";
    return head;
  }));
  return row;
}

// The lanes of the grouping chosen, top to bottom (null: none) - only lanes with cards, the cards without one last.
function lanesOf(): Lane[] | null {
  const group = GROUPS[lanes];
  if (group === undefined) return null;
  const found = new Map<string, Lane & { rank: string }>();
  const cards = (shown.columns ?? []).flatMap((c) => c.cards ?? []);
  for (const card of cards) {
    const lane = group.of(card);
    if (lane.key !== "" && !found.has(lane.key)) found.set(lane.key, lane);
  }
  const named: Lane[] = [...found.values()].sort((a, b) => a.rank.localeCompare(b.rank, undefined, { numeric: true }));
  return cards.some((c) => group.of(c).key === "") ? [...named, { key: "", name: t(group.rest) }] : named;
}

// A lane: its name and count (it folds), then a cell of each column with its cards.
function drawLane(lane: Lane, columns: readonly BoardColumnDto[], canMove: boolean): HTMLElement {
  const group = GROUPS[lanes];
  const fold = `${lanes}:${lane.key}`;
  const box = document.createElement("details");
  box.className = "board-lane";
  box.open = !folded.has(fold);
  box.addEventListener("toggle", () => {
    if (box.open) folded.delete(fold);
    else folded.add(fold);
  });
  const head = document.createElement("summary");
  head.append(textElement("strong", lane.name, "board-lane-name"), textElement("span", "", "board-count"));
  const row = document.createElement("div");
  row.className = "board-lane-row";
  row.append(...columns.map((column) => drawColumn(column, (column.cards ?? []).filter((c) => group?.of(c).key === lane.key), canMove, false, lane.key)));
  box.append(head, row);
  return box;
}

// The quick filters as pills; pressing one again lets it go.
function drawQuick(): void {
  const quick = shown.quickFilters ?? [];
  for (const id of [...pressed]) if (!quick.some((q) => q.id === id)) pressed.delete(id);
  const row = element("board-quick");
  row.hidden = quick.length === 0;
  row.replaceChildren(...quick.map((q) => {
    const id = q.id ?? "";
    const pill = textElement("button", q.name ?? "", "monitor-chip");
    pill.type = "button";
    pill.setAttribute("aria-pressed", String(pressed.has(id)));
    pill.addEventListener("click", () => {
      if (pressed.has(id)) pressed.delete(id);
      else pressed.add(id);
      drawQuick();
      applyFilters();
    });
    return pill;
  }));
}

function drawCard(c: BoardCardDto, canMove: boolean): HTMLLIElement {
  const card = document.createElement("li");
  card.className = "board-card";
  Object.assign(card.dataset, {
    id: c.id ?? "",
    moveKey: c.moveKey ?? "",
    category: c.category ?? "",
    owner: c.ownerId ?? "",
    type: c.type ?? "",
    text: `${c.key ?? ""} ${c.title ?? ""}`.toLowerCase(),
  });
  card.draggable = canMove;

  const title = pageLink(`ticket.html?key=${encodeURIComponent(c.key ?? "")}`, c.title);
  title.className = "board-card-title";
  title.draggable = false; // the card is what is dragged, not its link
  card.append(title);
  if (c.parentKey) {
    const parent = textElement("span", c.parentTitle ?? c.parentKey, "ticket-parent");
    parent.title = `${c.parentKey} ${c.parentTitle ?? ""}`;
    card.append(parent);
  }
  const foot = document.createElement("div");
  foot.className = "board-card-foot";
  const type = textElement("span", c.type ?? "", "ticket-type");
  type.dataset["kind"] = c.kind ?? "";
  foot.append(type, textElement("span", c.key ?? "", "ticket-key"));
  if (c.priority) foot.append(priorityChip(c.priority, c.priorityLevel));
  if (c.storyPoints !== null && c.storyPoints !== undefined && hasFeature(shown.project, "Estimation")) {
    const points = textElement("span", String(c.storyPoints), "ticket-points");
    points.title = t("boardPage.storyPoints");
    foot.append(points);
  }
  foot.append(avatar(c.ownerName, c.ownerId));
  card.append(foot);
  return card;
}

// ---- Filters (what is shown, not what there is) ---------------------------------------------

function wireFilters(): void {
  element<HTMLInputElement>("board-search").addEventListener("input", (event) => {
    filter.text = (event.target as HTMLInputElement).value.trim().toLowerCase();
    applyFilters();
  });
  element<HTMLInputElement>("board-mine").addEventListener("change", (event) => {
    filter.mine = (event.target as HTMLInputElement).checked;
    applyFilters();
  });
  element<HTMLSelectElement>("board-type").addEventListener("change", (event) => {
    filter.type = (event.target as HTMLSelectElement).value;
    applyFilters();
  });
  // Group: the lanes, kept in the address (lanes=), the board drawn again.
  const group = element("board-group");
  group.addEventListener("click", () => {
    const box = group.getBoundingClientRect();
    const choose = (key: string): void => {
      lanes = key;
      const params = new URLSearchParams(location.search);
      if (key) params.set("lanes", key);
      else params.delete("lanes");
      history.replaceState(null, "", `${location.pathname}?${params.toString()}`);
      render();
    };
    const choices: [string, string][] = [["", t("common.none")], ...Object.entries(GROUPS).map(([key, g]): [string, string] => [key, t(g.label)])];
    showMenu(element("group-menu"), box.left, box.bottom + 4, choices.map(([key, label]) => ({ label: `${key === lanes ? "✓ " : ""}${label}`, run: () => choose(key) })));
  });
}

function drawPeople(): void {
  const people = shown.people ?? [];
  if (!people.some((p) => p.id === filter.owner)) filter.owner = "";
  element("board-people").replaceChildren(...personFilter(people, filter.owner, (id) => {
    filter.owner = id;
    drawPeople();
    applyFilters();
  }));
}

function drawTypes(): void {
  const types = shown.types ?? [];
  if (!types.includes(filter.type)) filter.type = "";
  const select = element<HTMLSelectElement>("board-type");
  select.replaceChildren(new Option(t("boardPage.all"), ""), ...types.map((type) => new Option(type, type)));
  select.value = filter.type;
}

function applyFilters(): void {
  const me = shown.userId ?? "";
  // A quick filter pressed lets through only its cards; several pressed: the cards all of them let through.
  const quick = (shown.quickFilters ?? []).filter((q) => pressed.has(q.id ?? "")).map((q) => new Set(q.cards ?? []));
  const filtered = filter.text !== "" || filter.owner !== "" || filter.mine || filter.type !== "" || quick.length > 0;
  const board = element("board");
  for (const card of board.querySelectorAll<HTMLElement>(".board-card")) {
    const owner = card.dataset["owner"] ?? "";
    card.hidden = !((filter.text === "" || (card.dataset["text"] ?? "").includes(filter.text))
      && (filter.owner === "" || owner === filter.owner)
      && (!filter.mine || owner === me)
      && (filter.type === "" || card.dataset["type"] === filter.type)
      && quick.every((cards) => cards.has(card.dataset["id"] ?? "")));
  }
  const count = (cards: HTMLElement[]): string => {
    const visible = cards.filter((c) => !c.hidden).length;
    return filtered ? t("boardPage.countOf", { shown: visible, count: cards.length }) : String(cards.length);
  };
  // A column's count over all its lanes, with its limit; a lane's in its head.
  for (const column of shown.columns ?? []) {
    const badge = board.querySelector(`[data-column="${column.id ?? ""}"] .board-count`);
    const cards = [...board.querySelectorAll<HTMLElement>(`.board-column[data-id="${column.id ?? ""}"] .board-card`)];
    if (badge !== null) badge.textContent = column.wipLimit ? t("boardPage.countMax", { count: count(cards), limit: column.wipLimit }) : count(cards);
  }
  for (const lane of board.querySelectorAll<HTMLElement>(".board-lane")) {
    const badge = lane.querySelector("summary .board-count");
    if (badge !== null) badge.textContent = count([...lane.querySelectorAll<HTMLElement>(".board-card")]);
  }
}

// ---- Dragging a card ------------------------------------------------------------------------

/** The moves the card may make that lead into the column. */
function movesInto(card: HTMLElement, columnId: string): BoardMoveDto[] {
  return (shown.moves?.[card.dataset["moveKey"] ?? ""] ?? []).filter((m) => m.columnId === columnId);
}

const columnOf = (card: HTMLElement): HTMLElement | null => card.closest<HTMLElement>(".board-column");

/** The cards of a column as they are seen, without the one being dragged. */
function others(column: HTMLElement): HTMLElement[] {
  return [...column.querySelectorAll<HTMLElement>(".board-card")].filter((c) => !c.hidden && c !== dragging);
}

function clearSpot(): void {
  for (const marked of element("board").querySelectorAll(".is-drop-before, .is-drop-after")) {
    marked.classList.remove("is-drop-before", "is-drop-after");
  }
}

function endDrag(): void {
  dragging?.classList.remove("is-dragging");
  dragging = null;
  const board = element("board");
  board.classList.remove("is-dragging");
  for (const column of board.querySelectorAll(".is-drop-target")) column.classList.remove("is-drop-target");
  clearSpot();
}

function wireDrag(): void {
  const board = element("board");
  const target = (at: EventTarget | null): HTMLElement | null =>
    dragging === null || !(at instanceof Element) ? null : at.closest<HTMLElement>(".board-column.is-drop-target");

  board.addEventListener("dragstart", (event) => {
    const source = event.target instanceof Element ? event.target.closest<HTMLElement>(".board-card") : null;
    if (source === null || !source.draggable || saving || event.dataTransfer === null) {
      event.preventDefault();
      return;
    }
    dragging = source;
    event.dataTransfer.effectAllowed = "move";
    event.dataTransfer.setData("text/plain", source.dataset["id"] ?? ""); // Firefox needs data to start a drag
    // The columns it may go to: its own (a new place) and the ones a move of its workflow leads into.
    const own = columnOf(source);
    for (const column of board.querySelectorAll<HTMLElement>(".board-column")) {
      const moves = movesInto(source, column.dataset["id"] ?? "");
      // A card stays in its lane (without lanes every column has none).
      if (column.dataset["lane"] !== own?.dataset["lane"] || (column !== own && moves.length === 0)) continue;
      column.classList.add("is-drop-target");
      const hint = column.querySelector(".board-drop-hint");
      if (hint !== null) hint.textContent = column === own ? t("boardPage.changePlace") : moves.map((m) => m.name ?? "").join(" · ");
    }
    // In lanes the hint is in the heading over them (the lane's own cells are the drop targets).
    for (const column of board.querySelectorAll<HTMLElement>(".board-lane-row .board-column.is-drop-target")) {
      const head = board.querySelector(`.board-heads [data-column="${column.dataset["id"] ?? ""}"]`);
      head?.classList.add("is-drop-target");
      const hint = head?.querySelector(".board-drop-hint");
      if (hint) hint.textContent = column === own ? t("boardPage.changePlace") : movesInto(source, column.dataset["id"] ?? "").map((m) => m.name ?? "").join(" · ");
    }
    requestAnimationFrame(() => {
      if (dragging !== source) return;
      source.classList.add("is-dragging");
      board.classList.add("is-dragging");
    });
  });

  board.addEventListener("dragover", (event) => {
    const column = target(event.target);
    clearSpot();
    if (column === null) return;
    event.preventDefault();
    const spot = dropSpot(others(column), event.clientY);
    if (spot.below !== null) spot.below.classList.add("is-drop-before");
    else spot.above?.classList.add("is-drop-after");
  });

  board.addEventListener("drop", (event) => {
    event.preventDefault();
    const column = target(event.target);
    const source = dragging;
    const spot = column === null ? null : dropSpot(others(column), event.clientY);
    endDrag();
    if (source !== null && column !== null && spot !== null) place(source, column, spot, event.clientX, event.clientY);
  });

  board.addEventListener("dragend", endDrag);
}

// The card dropped in a column at a spot: its own column - a new place only; another - the transition that leads
// there (several: the menu asks which) and the place.
function place(card: HTMLElement, column: HTMLElement, spot: DropSpot, x: number, y: number): void {
  const ticketId = card.dataset["id"] ?? "";
  const aboveId = spot.above?.dataset["id"] ?? null;
  const belowId = spot.below?.dataset["id"] ?? null;
  const send = (transitionId: string | null): void =>
    void save(() => moveCard(code, { ticketId, transitionId, aboveId, belowId }));

  if (columnOf(card) === column) {
    // Dropped where it already is: nothing to do.
    const seen = [...column.querySelectorAll<HTMLElement>(".board-card")].filter((c) => !c.hidden);
    const at = seen.indexOf(card);
    if ((seen[at - 1] ?? null) === spot.above && (seen[at + 1] ?? null) === spot.below) return;
    send(null);
    return;
  }
  const moves = movesInto(card, column.dataset["id"] ?? "");
  const only = moves[0];
  if (only === undefined) return;
  if (moves.length === 1) send(only.transitionId ?? null);
  else showMenu(element("move-menu"), x, y, moves.map((m) => ({ label: `${m.name ?? ""} → ${m.toStatus ?? ""}`, run: () => send(m.transitionId ?? null) })));
}
