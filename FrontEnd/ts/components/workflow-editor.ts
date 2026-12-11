import type { FlowAssigneeDto, SaveWorkflowRequest, SettingsStatusDto, SettingsWorkflowDto } from "../api/types.js";
import { showMenu, textElement } from "../dom.js";
import { t } from "../i18n.js";
import type { Point } from "../status-flow-geometry.js";
import { assigneeChip, assigneeRequests } from "./assignee-picker.js";
import type { StatusFlow } from "./status-flow.js";

// <bpm-workflow-editor> - edits one ticket workflow (user decision 2026-10-30): a project's own copy (Settings) or a
// template (Administration → Work tracking). A workflow is the status a new ticket starts in and its moves - "from a
// status (or from any status) to another, the button says this"; its statuses are not kept anywhere else, they are
// the start status and the moves' ends (SSOT, the backend's TicketFlow). "Add status" adds a move to it from any
// status; removing a status removes its moves. The element only edits and hands the whole workflow back
// ("workflow-save", detail: SaveWorkflowRequest); the page saves it and gives back what the backend answered. The rules
// (a status with tickets cannot leave, two moves to the same place…) are the backend's (TicketWorkflowBook).
// Easier to read (owner, 2026-12-10, README "To do" 5 and 6 A): above the lists the workflow is drawn as in Jira from the
// same moves (<bpm-status-flow>) and edited there too - a box is dragged (or moved with the arrow keys) where the owner
// wants it, its handle dragged onto another box makes a move, an arrow's end dragged onto another box changes where it
// leads, a right click offers what a box or a move can do; the lists stay beside it for the keyboard. Where the boxes sit
// is saved with the workflow (Places: every box as drawn). A move's "Both ways" box says
// whether the way back exists: ticking it adds that move (its button words to type, the back status's name until
// then), unticking removes it - two moves, nothing stored about the pair. A move's "Who" (the backend's
// ITicketMoveRights): the people, positions and departments that may take it, a denied one winning; nobody named -
// whoever may move tickets. A passive status (2026-12-10) is marked and is not offered anew; an administrator
// (canAddStatus) makes a new status in place - "+ New status…" asks its name and category, the host makes it
// ("status-create" { name, category }) and gives it back (addNewStatus), and it joins the workflow as "Add status" does.

interface Move {
  from: string | null;
  to: string;
  name: string;
  who: FlowAssigneeDto[];
}

export class WorkflowEditor extends HTMLElement {
  #workflow: SettingsWorkflowDto = {};
  #statuses: SettingsStatusDto[] = [];
  #targets: FlowAssigneeDto[] = [];
  #name = "";
  #initial = "";
  #moves: Move[] = [];
  #places = new Map<string, Point>(); // the boxes the owner placed (and, after a save, every box as drawn)
  #focus: number | null = null; // a move just added or chosen in the drawing: its button words get the focus after drawing
  #whoOpen: number | null = null; // the move whose "Who" is being chosen
  #canAddStatus = false;
  #newStatusOpen = false; // the new status's name and category are being asked
  #menu = Object.assign(document.createElement("div"), { className: "context-menu", hidden: true });
  #wired = false;

  /** The workflow to edit, the company's statuses it chooses from and who a move may name; resets what was being edited. */
  set data(value: { workflow: SettingsWorkflowDto; statuses: SettingsStatusDto[]; targets?: FlowAssigneeDto[]; canAddStatus?: boolean }) {
    this.#workflow = value.workflow;
    this.#statuses = value.statuses;
    this.#targets = value.targets ?? [];
    this.#canAddStatus = value.canAddStatus ?? false;
    this.#newStatusOpen = false;
    this.#name = value.workflow.name ?? "";
    this.#initial = value.workflow.initialStatusId ?? "";
    this.#moves = (value.workflow.moves ?? []).map((m) => ({ from: m.fromStatusId ?? null, to: m.toStatusId ?? "", name: m.name ?? "", who: m.who ?? [] }));
    this.#places = new Map((value.workflow.places ?? []).map((p) => [p.statusId ?? "", { x: p.x ?? 0, y: p.y ?? 0 }]));
    this.#whoOpen = null;
    this.render();
  }

  /** A status the host just made ("status-create"): it is offered from now on and joins this workflow, from any status. */
  addNewStatus(status: SettingsStatusDto): void {
    if (!this.#statuses.some((s) => s.id === status.id)) this.#statuses = [...this.#statuses, status];
    this.#moves.push({ from: null, to: status.id ?? "", name: status.name ?? "", who: [] });
    this.#newStatusOpen = false;
    this.render();
  }

  connectedCallback(): void {
    if (this.#wired) return;
    this.#wired = true;
    this.#menu.setAttribute("role", "menu");
    // The drawing says what was dragged or right-clicked; what it means is decided here.
    // A box placed: every box keeps where it is drawn now (one laid out by itself would otherwise move with the others);
    // the drawing shows it already, nothing to draw again.
    this.addEventListener("status-moved", (event) => {
      if (event.target instanceof HTMLElement && event.target.localName === "bpm-status-flow") this.#places = (event.target as StatusFlow).places;
    });
    this.addEventListener("move-add", (event) => {
      const { from, to } = (event as CustomEvent<{ from: string; to: string }>).detail;
      this.addMove(from, to);
    });
    this.addEventListener("move-retarget", (event) => {
      const { index, to } = (event as CustomEvent<{ index: number; to: string }>).detail;
      this.retarget(index, to);
    });
    this.addEventListener("move-select", (event) => this.chooseMove((event as CustomEvent<{ index: number }>).detail.index));
    this.addEventListener("move-menu", (event) => {
      const { index, x, y } = (event as CustomEvent<{ index: number; x: number; y: number }>).detail;
      if (this.#moves[index] === undefined) return;
      showMenu(this.#menu, x, y, [
        { label: t("workflowEditor.renameMove"), run: () => this.chooseMove(index) },
        {
          label: t("workflowEditor.whoMayTake"), run: () => {
            this.#whoOpen = index;
            this.render();
          },
        },
        { label: t("workflowEditor.removeMove"), run: () => this.removeMove(index) },
      ]);
    });
    this.addEventListener("status-menu", (event) => {
      const { statusId, x, y } = (event as CustomEvent<{ statusId?: string; x: number; y: number }>).detail;
      const id = statusId ?? "";
      if (id === this.#initial) return;
      showMenu(this.#menu, x, y, [
        {
          label: t("workflowEditor.makeStart"), run: () => {
            this.#initial = id;
            this.render();
          },
        },
        { label: t("workflowEditor.removeStatus", { status: this.nameOf(id) }), run: () => this.removeStatus(id) },
      ]);
    });
  }

  // The workflow's statuses as edited now: the start status, then the moves' ends, in the company list's order.
  private inFlow(): string[] {
    const ids = new Set([this.#initial, ...this.#moves.flatMap((m) => (m.from ? [m.from, m.to] : [m.to]))].filter((id) => id !== ""));
    return this.#statuses.map((s) => s.id ?? "").filter((id) => ids.has(id));
  }

  private nameOf(id: string | null): string {
    return id === null ? t("workflowEditor.anyStatus") : this.#statuses.find((s) => s.id === id)?.name ?? "";
  }

  // A box's handle dragged onto another box: a move between them (not to itself); one that is there is chosen.
  private addMove(from: string | null, to: string): void {
    if (to === "" || to === from) return;
    const there = this.#moves.findIndex((m) => m.from === from && m.to === to);
    if (there >= 0) {
      this.chooseMove(there);
      return;
    }
    this.#moves.push({ from, to, name: this.nameOf(to), who: [] });
    this.#focus = this.#moves.length - 1;
    this.render();
  }

  // An arrow's end dropped on another box: the move leads there (its words follow while they were the status's name).
  private retarget(index: number | null, to: string): void {
    const move = index === null ? undefined : this.#moves[index];
    if (move === undefined || to === "" || to === move.from || to === move.to) return;
    if (move.name === "" || move.name === this.nameOf(move.to)) move.name = this.nameOf(to);
    move.to = to;
    this.render();
  }

  private chooseMove(index: number | null): void {
    if (index === null || this.#moves[index] === undefined) return;
    this.#focus = index;
    this.render();
  }

  private removeMove(index: number): void {
    this.#moves.splice(index, 1);
    this.#whoOpen = null;
    this.render();
  }

  private removeStatus(id: string): void {
    this.#moves = this.#moves.filter((m) => m.from !== id && m.to !== id);
    this.#whoOpen = null;
    this.render();
  }

  private render(): void {
    const statuses = this.inFlow();
    const tickets = this.#workflow.tickets ?? {};

    const name = document.createElement("input");
    name.value = this.#name;
    name.maxLength = 200;
    name.setAttribute("aria-label", t("workflowEditor.name"));
    name.addEventListener("input", () => (this.#name = name.value));

    const initial = document.createElement("select");
    initial.setAttribute("aria-label", t("workflowEditor.startIn"));
    initial.append(...this.#statuses.filter((s) => !s.isDeleted || s.id === this.#initial).map((s) => new Option(s.name ?? "", s.id ?? "")));
    initial.value = this.#initial;
    initial.addEventListener("change", () => {
      this.#initial = initial.value;
      this.render();
    });

    const head = document.createElement("div");
    head.className = "workflow-head";
    name.className = "workflow-name";
    head.append(labelled(t("common.name"), name), labelled(t("workflowEditor.startIn"), initial));

    // The statuses as chips: how many tickets each holds, and × (not the start status).
    const chips = document.createElement("div");
    chips.className = "workflow-statuses";
    for (const id of statuses) {
      const status = this.#statuses.find((s) => s.id === id);
      const chip = textElement("span", status?.name ?? "", "ticket-status");
      chip.dataset["category"] = status?.category ?? "";
      if (status?.isPassive) chip.append(textElement("span", ` · ${t("workflowEditor.passive")}`, "workflow-count"));
      const count = tickets[id] ?? 0;
      if (count > 0) chip.append(textElement("span", ` ${count}`, "workflow-count"));
      chip.title = count > 0 ? (count === 1 ? t("workflowEditor.ticketsOne") : t("workflowEditor.ticketsMany", { count })) : t("workflowEditor.noTickets");
      if (id !== this.#initial) {
        const remove = textElement("button", "×", "workflow-remove");
        remove.type = "button";
        remove.setAttribute("aria-label", t("workflowEditor.removeStatus", { status: status?.name ?? "" }));
        remove.addEventListener("click", () => this.removeStatus(id));
        chip.append(remove);
      }
      chips.append(chip);
    }
    const add = document.createElement("select");
    add.setAttribute("aria-label", t("workflowEditor.addStatusLabel"));
    const missing = this.#statuses.filter((s) => !s.isDeleted && !s.isPassive && !statuses.includes(s.id ?? ""));
    add.append(new Option(t("workflowEditor.addStatus"), ""), ...missing.map((s) => new Option(s.name ?? "", s.id ?? "")));
    if (this.#canAddStatus) add.append(new Option(t("workflowEditor.newStatus"), NEW_STATUS));
    add.hidden = missing.length === 0 && !this.#canAddStatus;
    add.addEventListener("change", () => {
      if (add.value === NEW_STATUS) this.#newStatusOpen = true;
      else if (add.value) this.#moves.push({ from: null, to: add.value, name: this.nameOf(add.value), who: [] });
      this.render();
    });
    chips.append(add);
    if (this.#newStatusOpen) chips.append(this.newStatusForm());

    // The moves: from (any status or one), to, the button's text, whether the way back exists too, who may take it.
    const table = document.createElement("table");
    table.className = "table workflow-moves";
    const headRow = table.createTHead().insertRow();
    for (const title of [t("workflowEditor.from"), "", t("workflowEditor.to"), t("workflowEditor.buttonText"), t("workflowEditor.bothWays"), t("workflowEditor.who"), ""]) {
      headRow.append(textElement("th", title));
    }
    const body = table.createTBody();
    this.#moves.forEach((move, index) => {
      const from = document.createElement("select");
      from.setAttribute("aria-label", t("workflowEditor.from"));
      from.append(new Option(t("workflowEditor.anyStatus"), ""), ...statuses.map((id) => new Option(this.nameOf(id), id)));
      from.value = move.from ?? "";
      from.addEventListener("change", () => {
        move.from = from.value || null;
        this.render();
      });
      const to = document.createElement("select");
      to.setAttribute("aria-label", t("workflowEditor.to"));
      to.append(...statuses.map((id) => new Option(this.nameOf(id), id)));
      to.value = move.to;
      to.addEventListener("change", () => {
        if (move.name === "" || move.name === this.nameOf(move.to)) move.name = this.nameOf(to.value);
        move.to = to.value;
        this.render();
      });
      const text = document.createElement("input");
      text.value = move.name;
      text.maxLength = 100;
      text.setAttribute("aria-label", t("workflowEditor.buttonText"));
      text.addEventListener("input", () => (move.name = text.value));
      text.addEventListener("change", () => this.render()); // the drawing's button follows its words
      const both = this.bothWays(move, index);
      const who = this.whoCell(move, index);
      const remove = textElement("button", "×", "btn-link workflow-remove");
      remove.type = "button";
      remove.setAttribute("aria-label", t("workflowEditor.removeMove"));
      remove.addEventListener("click", () => this.removeMove(index));
      const row = body.insertRow();
      row.dataset["any"] = String(move.from === null);
      row.dataset["move"] = String(index);
      const arrow = textElement("span", "→", "workflow-arrow");
      arrow.setAttribute("aria-hidden", "true");
      for (const control of [from, arrow, to, text, both, who, remove]) {
        const cell = row.insertCell();
        cell.append(control);
      }
      if (this.#whoOpen === index) {
        const cell = body.insertRow().insertCell();
        cell.colSpan = 7;
        cell.append(this.whoEditor(move));
      }
    });
    const addMove = textElement("button", t("workflowEditor.addMove"), "btn-link");
    addMove.type = "button";
    addMove.disabled = statuses.length < 2;
    addMove.addEventListener("click", () => {
      const to = statuses.find((id) => id !== this.#initial) ?? statuses[0] ?? "";
      this.#moves.push({ from: null, to, name: this.nameOf(to), who: [] });
      this.#focus = this.#moves.length - 1;
      this.render();
    });

    const save = textElement("button", t("workflowEditor.save"), "btn-primary");
    save.type = "button";
    save.addEventListener("click", () => {
      const detail: SaveWorkflowRequest = {
        name: this.#name,
        initialStatusId: this.#initial,
        moves: this.#moves.map((m) => ({ fromStatusId: m.from, toStatusId: m.to, name: m.name, who: assigneeRequests(m.who) })),
        // Every box where it is drawn now: what the owner sees is what the next one sees.
        places: [...flow.places].map(([statusId, at]) => ({ statusId, x: Math.round(at.x), y: Math.round(at.y) })),
      };
      this.dispatchEvent(new CustomEvent("workflow-save", { bubbles: true, detail }));
    });
    const actions = document.createElement("div");
    actions.className = "card-actions";
    actions.append(addMove, save);

    const statusesBox = document.createElement("div");
    statusesBox.className = "workflow-box";
    statusesBox.append(textElement("h3", t("workflowEditor.statuses")), chips,
      textElement("p", t("workflowEditor.statusesHint"), "form-text"));
    const movesBox = document.createElement("div");
    movesBox.className = "workflow-box";
    movesBox.append(textElement("h3", t("workflowEditor.moves")),
      textElement("p", t("workflowEditor.movesHint"), "form-text"), table);

    // The drawing of what is being edited, above the lists; edited there too.
    const flow: StatusFlow = document.createElement("bpm-status-flow");
    flow.setAttribute("editable", "");
    const drawing = document.createElement("div");
    drawing.className = "workflow-drawing";
    drawing.setAttribute("role", "group");
    drawing.setAttribute("aria-label", t("workflowEditor.drawing"));
    drawing.append(flow);
    const drawingHint = textElement("p", t("workflowEditor.drawingHint"), "form-text");

    this.replaceChildren(head, drawing, drawingHint, statusesBox, movesBox, actions, this.#menu);
    // Drawn once it is on the page (it lays itself out there).
    flow.data = {
      statuses: statuses.flatMap((id) => this.#statuses.filter((s) => s.id === id)).map((s) => ({ id: s.id ?? "", name: s.name ?? "", category: s.category ?? "" })),
      initial: this.#initial,
      moves: this.#moves.map((m) => ({ from: m.from, to: m.to, name: m.name, limited: m.who.length > 0 })),
      places: this.#places,
    };

    if (this.#focus !== null) {
      const row = body.querySelector<HTMLTableRowElement>(`tr[data-move="${this.#focus}"]`);
      const words = row?.querySelector<HTMLInputElement>("input:not([type])");
      this.#focus = null;
      row?.scrollIntoView({ block: "nearest" });
      words?.focus();
      words?.select();
    }
  }

  // "Both ways": ticked while the move back exists - as a move of its own, or "from any status" (then it cannot be
  // unticked here). A move from any status has no single way back.
  private bothWays(move: Move, index: number): HTMLInputElement {
    const box = document.createElement("input");
    box.type = "checkbox";
    const back = (): number => this.#moves.findIndex((m) => move.from !== null && m.from === move.to && m.to === move.from);
    const fromAny = move.from !== null && this.#moves.some((m) => m.from === null && m.to === move.from);
    box.checked = back() >= 0 || fromAny;
    box.disabled = move.from === null || fromAny;
    box.setAttribute("aria-label", move.from === null
      ? t("workflowEditor.bothWays")
      : t("workflowEditor.bothWaysLabel", { from: this.nameOf(move.from), to: this.nameOf(move.to) }));
    if (fromAny) box.title = t("workflowEditor.backFromAny", { status: this.nameOf(move.from) });
    box.addEventListener("change", () => {
      const at = back();
      if (box.checked && at < 0 && move.from !== null) {
        this.#moves.splice(index + 1, 0, { from: move.to, to: move.from, name: this.nameOf(move.from), who: [] });
        this.#focus = index + 1;
      } else if (!box.checked && at >= 0) {
        this.#moves.splice(at, 1);
      }
      this.#whoOpen = null;
      this.render();
    });
    return box;
  }

  // Who may take the move: its people as chips (a denied one struck through), or that everyone who moves tickets may.
  private whoCell(move: Move, index: number): HTMLElement {
    const cell = document.createElement("div");
    cell.className = "workflow-who";
    if (move.who.length === 0) cell.append(textElement("span", t("workflowEditor.whoEveryone"), "workflow-who-all"));
    for (const target of move.who) cell.append(assigneeChip(target.type, target.name, Boolean(target.isExcluded)));
    const change = textElement("button", this.#whoOpen === index ? t("common.close") : t("workflowEditor.whoChange"), "btn-link");
    change.type = "button";
    change.setAttribute("aria-expanded", String(this.#whoOpen === index));
    change.setAttribute("aria-label", t("workflowEditor.whoChangeLabel", { move: move.name }));
    change.addEventListener("click", () => {
      this.#whoOpen = this.#whoOpen === index ? null : index;
      this.render();
    });
    cell.append(change);
    return cell;
  }

  // The list being chosen, under its move's row: it is the move's at once (saved with the workflow).
  // The new status's name and category, asked in place; the host makes it and calls addNewStatus.
  private newStatusForm(): HTMLElement {
    const form = document.createElement("div");
    form.className = "ticket-inline-form workflow-new-status";
    const name = document.createElement("input");
    name.maxLength = 100;
    name.placeholder = t("workflowEditor.newStatusName");
    name.setAttribute("aria-label", t("common.name"));
    const category = document.createElement("select");
    category.setAttribute("aria-label", t("projectsPage.category"));
    category.append(...STATUS_CATEGORIES().map(([value, words]) => new Option(words, value)));
    category.value = "InProgress";
    const make = textElement("button", t("workflowEditor.makeStatus"), "btn-primary");
    make.type = "button";
    make.addEventListener("click", () => {
      if (name.value.trim() === "") return name.focus();
      this.dispatchEvent(new CustomEvent("status-create", { bubbles: true, detail: { name: name.value.trim(), category: category.value } }));
    });
    const cancel = textElement("button", t("common.cancel"), "btn-secondary");
    cancel.type = "button";
    cancel.addEventListener("click", () => {
      this.#newStatusOpen = false;
      this.render();
    });
    form.append(name, category, make, cancel);
    queueMicrotask(() => name.focus());
    return form;
  }

  private whoEditor(move: Move): HTMLElement {
    const box = document.createElement("div");
    box.className = "workflow-who-edit";
    const picker = document.createElement("bpm-assignee-picker");
    picker.forMembers = true;
    picker.options = this.#targets;
    picker.value = move.who;
    picker.addEventListener("change", () => (move.who = picker.value));
    const done = textElement("button", t("common.done"), "btn-secondary");
    done.type = "button";
    done.addEventListener("click", () => {
      this.#whoOpen = null;
      this.render();
    });
    const actions = document.createElement("div");
    actions.className = "card-actions";
    actions.append(done);
    box.append(textElement("p", t("workflowEditor.whoHint"), "form-text"), picker, actions);
    queueMicrotask(() => picker.querySelector<HTMLInputElement>(".picker-search")?.focus());
    return box;
  }
}

// "+ New status…" in the "Add status" list.
const NEW_STATUS = "__new";

/** A status's three categories with what each means (Administration's list and the editor's new status use the same words). */
export const STATUS_CATEGORIES = (): [string, string][] => [
  ["ToDo", t("ticketSettings.categoryToDo")],
  ["InProgress", t("ticketSettings.categoryInProgress")],
  ["Done", t("ticketSettings.categoryDone")],
];

function labelled(text: string, control: HTMLElement): HTMLLabelElement {
  const label = textElement("label", text, "field");
  label.append(control);
  return label;
}

customElements.define("bpm-workflow-editor", WorkflowEditor);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-workflow-editor": WorkflowEditor;
  }
}
