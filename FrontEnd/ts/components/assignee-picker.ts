// <bpm-assignee-picker> - chooses who a step is assigned to: any number of targets (people,
// positions, departments - alone, or with their sub-departments -, department managers, the requester, the requester's manager), found by
// typing; each can be denied ("Deny": its people are taken away from the others' and cannot act - a department
// allowed, one person in it denied; denied always wins; to take that back, remove the
// row). With confirmRemove (a step's panel, where every change is saved at once) × asks in the row first. On the start step
// (forStart) it chooses who may start the process: Everyone, departments, positions, people - no
// requester-based targets (user decision 2026-10-04). For delegates (forDelegates: a dated delegation, a step
// delegated at the moment) only people, positions and departments. For a project's detailed permission
// (forPermission) everyone, people, positions and departments. The choices, their names and details come from
// the backend (DesignDto.Targets); the element only filters, lists the chosen ones and hands them back.
// It announces "change". A target's type badge is drawn by assigneeBadge(), a chosen target outside a picker by
// assigneeChip() - other screens listing targets use them too.
//
// Look (Sally, 2026-11-15): the chosen targets are a list under a line saying the rule ("anyone of them can act"),
// each row a type badge - one family, the ink on its tint, a hue for each kind (navy person, cobalt position, teal
// department, violet decided by the request) -, the name, a muted detail and a remove button. The matches below the
// search box: the people first, everywhere (user decision 2026-11-15), then the other kinds, each under a heading with
// its count. When they don't all fit, every kind shows its first three - so the kinds are all in sight at once - and
// its heading offers "Show all" (that kind alone; "‹ All kinds" goes back).
import type { AssigneeRequest, FlowAssigneeDto } from "../api/types.js";
import { textElement } from "../dom.js";
import { t, type TextKey } from "../i18n.js";

const MAX_SHOWN = 60; // matches shown at once; typing narrows the rest
// More matches than MAX_SHOWN: every kind shows its first few, all of them in sight in the list's height (Sally,
// 2026-11-15: a long list of one kind hid the others - positions only, then people only).
const PER_KIND = 3;

// Whether a pointer is pressed right now (one record for every picker on the page): a picker losing the focus to a press
// waits for its release before its list closes.
let pointerIsDown = false;
window.addEventListener("pointerdown", () => { pointerIsDown = true; }, true);
window.addEventListener("pointerup", () => { pointerIsDown = false; }, true);
window.addEventListener("pointercancel", () => { pointerIsDown = false; }, true);
// Who may start a process: nobody has started it yet, so no requester-based targets (the backend says the same).
const START_TYPES = ["Everyone", "User", "Position", "Department", "DepartmentTree", "DepartmentManager"];
// Who a task is delegated to (the backend's AssigneeTypes.People).
const DELEGATE_TYPES = ["User", "Position", "Department", "DepartmentTree"];
// Who has a project's detailed permission (the backend's ProjectPermissionsService targets).
const PERMISSION_TYPES = ["Everyone", ...DELEGATE_TYPES];

// How each assignment type looks: its badge text, tone (CSS class), the kind it is listed under in the matches, and a
// word after its name where the name alone would not say it. A kind (group) is named by its key; GROUPS gives its words.
interface Kind {
  badge: TextKey;
  tone: string;
  group: string;
  suffix?: TextKey;
}

const KINDS: Record<string, Kind> = {
  Everyone: { badge: "assigneePicker.everyone", tone: "department", group: "Everyone" },
  Initiator: { badge: "assigneePicker.initiator", tone: "request", group: "From the process" },
  InitiatorManager: { badge: "assigneePicker.initiator", tone: "request", group: "From the process" },
  Position: { badge: "assigneePicker.position", tone: "position", group: "Positions" },
  User: { badge: "common.person", tone: "person", group: "People" },
  Department: { badge: "assigneePicker.department", tone: "department", group: "Departments" },
  DepartmentTree: { badge: "assigneePicker.department", tone: "department", group: "Departments", suffix: "assigneePicker.andSubDepartments" },
  DepartmentManager: { badge: "assigneePicker.manager", tone: "department", group: "Departments" },
};

// A kind's heading in the matches.
const GROUPS: Readonly<Record<string, TextKey>> = {
  Everyone: "assigneePicker.everyone",
  "From the process": "assigneePicker.fromProcess",
  Positions: "assigneePicker.positions",
  People: "common.people",
  Departments: "assigneePicker.departments",
  Other: "assigneePicker.other",
};

function kindOf(target: { type?: string | null }): Kind | undefined {
  return KINDS[target.type ?? ""];
}

// A target's type in words (an unknown type: as it came).
function badgeText(target: { type?: string | null }): string {
  const kind = kindOf(target);
  return kind ? t(kind.badge) : target.type ?? "";
}

// The kind a target is listed under in the matches.
function groupOf(target: { type?: string | null }): string {
  return kindOf(target)?.group ?? "Other";
}

// What the open list shows: each kind with its number of matches, the kind chosen ("" = all), the options shown in
// order (the keyboard moves over them), the kinds with matches left out, and how many of the chosen kind are left for
// typing.
interface ListView {
  counts: Map<string, number>;
  group: string;
  shown: FlowAssigneeDto[];
  cut: Set<string>;
  rest: number;
}

/** A target's type as its badge (Department, Position, Person, Everyone...): the ink of its kind on its tint. */
export function assigneeBadge(type: string | null | undefined): HTMLElement {
  return textElement("span", badgeText({ type }), `assignee-badge is-${kindOf({ type })?.tone ?? "person"}`);
}

/**
 * A chosen target outside a picker (a delegation's delegates, a permission's rule): its badge and name in one chip; a
 * denied one struck through with "Denied" (the caller says why, in its title). Everyone has no name of its own.
 */
export function assigneeChip(type: string | null | undefined, name: string | null | undefined, denied = false): HTMLElement {
  const chip = textElement("span", "", `assignee-chip${denied ? " is-denied" : ""}`);
  chip.append(assigneeBadge(type));
  if (type !== "Everyone") chip.append(textElement("span", name ?? "", "assignee-chip-name"));
  const suffix = kindOf({ type })?.suffix;
  if (suffix) chip.append(textElement("span", t(suffix), "assignee-chip-detail"));
  if (denied) chip.append(textElement("span", t("assigneePicker.denied"), "assignee-chip-denied"));
  return chip;
}

/** Chosen targets as a request sends them (the picker's request; a list kept apart from a picker, the workflow editor's). */
export function assigneeRequests(targets: readonly FlowAssigneeDto[]): AssigneeRequest[] {
  return targets.map((target) => ({
    type: target.type ?? null,
    userId: target.userId ?? null,
    positionId: target.positionId ?? null,
    departmentId: target.departmentId ?? null,
    excluded: Boolean(target.isExcluded),
  }));
}

// A target is its type plus the Id it needs.
function keyOf(target: FlowAssigneeDto): string {
  return [target.type, target.userId ?? "", target.positionId ?? "", target.departmentId ?? ""].join("|");
}

// Badge, name and detail: the same three parts in the chosen list and in the matches.
function describe(target: FlowAssigneeDto, detail: string | null | undefined): HTMLElement[] {
  const parts: HTMLElement[] = [
    assigneeBadge(target.type),
    textElement("span", target.name || target.label || "", "picker-name"),
  ];
  if (detail) {
    parts.push(textElement("span", detail, "picker-detail"));
  }
  return parts;
}

export class AssigneePicker extends HTMLElement {
  #options: FlowAssigneeDto[] = [];
  #chosen: FlowAssigneeDto[] = [];
  #forStart = false;
  #forWatchers = false;
  #forDelegates = false;
  #forMembers = false;
  #forPermission = false;
  #confirmRemove = false;
  #confirming = -1; // the row asking "Remove …?"
  #summary = document.createElement("p");
  #rows = document.createElement("ul");
  #search = document.createElement("input");
  #list = document.createElement("div");
  #active = -1; // highlighted match (keyboard)
  #group = ""; // the kind the list shows alone ("" = all)

  connectedCallback(): void {
    if (this.childElementCount > 0) {
      return;
    }
    this.#summary.className = "picker-summary";
    this.#rows.className = "picker-chosen";
    this.#search.type = "search";
    this.#search.className = "picker-search";
    this.#search.placeholder = t("assigneePicker.addTarget");
    this.#search.autocomplete = "off";
    this.#search.setAttribute("aria-label", t("assigneePicker.searchLabel"));
    this.#list.className = "picker-list";
    this.#list.setAttribute("role", "listbox");
    this.#list.hidden = true;
    this.append(this.#summary, this.#rows, this.#search, this.#list);

    this.#search.addEventListener("input", () => this.renderList(true));
    this.#search.addEventListener("focus", () => {
      if (this.#list.hidden) this.#group = ""; // opened again: every kind
      this.renderList(true);
    });
    this.#search.addEventListener("keydown", (event) => this.onKey(event));
    // A pointerdown on a match keeps the focus in the box, so the list stays open for the next pick.
    this.#list.addEventListener("pointerdown", (event) => event.preventDefault());
    this.addEventListener("focusout", (event) => {
      if (event.relatedTarget instanceof Node && this.contains(event.relatedTarget)) return;
      // Focus taken by a press elsewhere (a Save under the list): the list goes once that press is over, so nothing moves
      // under the pointer before its click lands (2026-11-07: a Save the closing list had moved was never clicked).
      if (pointerIsDown) {
        document.addEventListener("pointerup", () => setTimeout(() => { this.#list.hidden = true; }), { once: true });
      } else {
        this.#list.hidden = true;
      }
    });
    this.renderChosen();
  }

  /** Everything that can be chosen (active records, named by the backend). */
  set options(value: FlowAssigneeDto[]) {
    this.#options = value;
    this.renderChosen();
  }

  /** The start step's list (who may start the process) rather than who does a step. */
  set forStart(value: boolean) {
    this.#forStart = value;
    this.#search.placeholder = value ? t("assigneePicker.addStartTarget") : t("assigneePicker.addTarget");
    this.renderChosen();
  }

  /** The step's watchers rather than who does it: the wording says they follow it, they do not act. */
  set forWatchers(value: boolean) {
    this.#forWatchers = value;
    this.#search.placeholder = value ? t("assigneePicker.addWatcher") : t("assigneePicker.addTarget");
    this.renderChosen();
  }

  /** Delegates rather than who does a step: people (listed first), positions and departments; they can do the tasks too. */
  set forDelegates(value: boolean) {
    this.#forDelegates = value;
    this.#search.placeholder = value ? t("assigneePicker.addTarget") : this.#search.placeholder;
    this.renderChosen();
  }

  /** The people of something (a private chat channel, a direct message): people, positions, departments; nothing about acting. */
  set forMembers(value: boolean) {
    this.#forMembers = value;
    this.#search.placeholder = value ? t("assigneePicker.addTarget") : this.#search.placeholder;
    this.renderChosen();
  }

  /** Who has a project's detailed permission: everyone, people, positions, departments; nobody named = only the lead and administrators. */
  set forPermission(value: boolean) {
    this.#forPermission = value;
    this.#search.placeholder = value ? t("assigneePicker.addStartTarget") : this.#search.placeholder;
    this.renderChosen();
  }

  /** × asks in the row before removing (where removing is saved at once). */
  set confirmRemove(value: boolean) {
    this.#confirmRemove = value;
  }

  /** The chosen targets. */
  get value(): FlowAssigneeDto[] {
    return [...this.#chosen];
  }

  set value(targets: FlowAssigneeDto[]) {
    this.#chosen = [...targets];
    this.#confirming = -1;
    this.#search.value = "";
    this.#group = "";
    this.#list.hidden = true;
    this.renderChosen();
  }

  /** The chosen targets as the request sends them. */
  get request(): AssigneeRequest[] {
    return assigneeRequests(this.#chosen);
  }

  private found(): FlowAssigneeDto[] {
    const chosen = new Set(this.#chosen.map(keyOf));
    const words = this.#search.value.trim().toLocaleLowerCase().split(/\s+/).filter(Boolean);
    const found = this.#options.filter((option) => {
      const type = option.type ?? "";
      const allowed = this.#forStart ? START_TYPES.includes(type)
        : this.#forPermission ? PERMISSION_TYPES.includes(type)
        : this.#forDelegates || this.#forMembers ? DELEGATE_TYPES.includes(type) : type !== "Everyone";
      if (!allowed || chosen.has(keyOf(option))) {
        return false;
      }
      const text = `${option.label ?? ""} ${option.detail ?? ""} ${badgeText(option)}`.toLocaleLowerCase();
      return words.every((word) => text.includes(word));
    });
    // The people first, everywhere (user decision 2026-11-15); the other kinds in the backend's order.
    return [...found.filter((o) => o.type === "User"), ...found.filter((o) => o.type !== "User")];
  }

  // The detail of a chosen target (a position's department, a person's email) is the option's.
  private detailOf(target: FlowAssigneeDto): string | null | undefined {
    const key = keyOf(target);
    return target.detail ?? this.#options.find((o) => keyOf(o) === key)?.detail;
  }

  private renderChosen(): void {
    const count = this.#chosen.length;
    const included = this.#chosen.filter((t) => !t.isExcluded).length;
    const leftOut = count - included;
    const less = leftOut ? ` · ${t("assigneePicker.deniedCount", { count: leftOut })}` : "";
    // "3 delegates · 1 denied · they can do it too": how many, how many denied, what they may.
    const many = (one: TextKey, more: TextKey, rule: TextKey): string =>
      `${included === 1 ? t(one) : t(more, { count: included })}${less} · ${t(rule)}`;
    this.#summary.textContent = this.#forPermission
      ? (included === 0 ? t("assigneePicker.nobodyNamed") : `${t("assigneePicker.namedCount", { count: included })}${less} · ${t("assigneePicker.theyHaveIt")}`)
      : this.#forMembers
      ? (included === 0 ? t("assigneePicker.nobodyChosen") : `${t("assigneePicker.chosenCount", { count: included })}${less}`)
      : this.#forDelegates
      ? (included === 0 ? t("assigneePicker.noDelegate") : many("assigneePicker.delegateOne", "assigneePicker.delegateMany", "assigneePicker.canDoItToo"))
      : this.#forWatchers
      ? (included === 0 ? t("assigneePicker.noWatchers") : many("assigneePicker.watcherOne", "assigneePicker.watcherMany", "assigneePicker.canFollow"))
      : this.#forStart
      ? (included === 0 ? t("assigneePicker.nobodyCanStart") : many("assigneePicker.targetOne", "assigneePicker.targetMany", "assigneePicker.canStart"))
      : (included === 0 ? t("assigneePicker.notAssigned")
        : included === 1 ? `${t("assigneePicker.assigneeOne")}${less}`
        : many("assigneePicker.assigneeOne", "assigneePicker.assigneeMany", "assigneePicker.anyoneCanAct"));
    this.#summary.classList.toggle("is-empty", included === 0);
    // Delegates: nobody chosen is where everyone starts, not a state to report (Sally, 2026-11-15: "No delegate." in a
    // dashed box over the search box read as a problem); the search box says what to do.
    this.#summary.hidden = this.#forDelegates && count === 0;
    this.#rows.replaceChildren(
      ...this.#chosen.map((target, index) => {
        const row = document.createElement("li");
        row.className = `picker-row${target.isExcluded ? " is-excluded" : ""}`;
        const name = target.name || target.label || "";
        // Asking first: "Remove Yazilim?" with Remove / Cancel in the row itself.
        if (index === this.#confirming) {
          row.classList.add("is-confirming");
          const yes = textElement("button", t("common.remove"), "picker-confirm-yes") as HTMLButtonElement;
          yes.type = "button";
          yes.addEventListener("click", () => this.drop(index));
          const no = textElement("button", t("common.cancel"), "picker-confirm-no") as HTMLButtonElement;
          no.type = "button";
          no.addEventListener("click", () => {
            this.#confirming = -1;
            this.renderChosen();
          });
          row.append(textElement("span", t("assigneePicker.removeAsk", { name }), "picker-confirm-text"), yes, no);
          queueMicrotask(() => yes.focus());
          return row;
        }
        // Denied: a tag (remove the row to take it back); otherwise "Deny" takes the target's people out of the
        // others' (a department, less one person in it).
        let exclude: HTMLElement;
        if (target.isExcluded) {
          exclude = textElement("span", t("assigneePicker.denied"), "picker-exclude is-tag");
        } else {
          const button = textElement("button", t("assigneePicker.deny"), "picker-exclude") as HTMLButtonElement;
          button.type = "button";
          button.title = t("assigneePicker.denyHint");
          button.setAttribute("aria-label", t("assigneePicker.denyName", { name }));
          button.addEventListener("click", () => this.leaveOut(index));
          exclude = button;
        }
        const remove = textElement("button", "×", "picker-remove");
        remove.type = "button";
        remove.title = t("common.remove");
        remove.setAttribute("aria-label", t("assigneePicker.removeName", { name: target.label ?? "" }));
        remove.addEventListener("click", () => {
          if (!this.#confirmRemove) return this.drop(index);
          this.#confirming = index;
          this.renderChosen();
        });
        row.append(...describe(target, this.detailOf(target)), exclude, remove);
        return row;
      }),
    );
    this.#rows.hidden = count === 0;
  }

  // The matches as the list shows them: all of them while they fit; more than that, the first few of every kind (its
  // heading shows the rest); a kind chosen, that kind alone (typing narrows what doesn't fit).
  private view(): ListView {
    const found = this.found();
    const counts = new Map<string, number>();
    for (const option of found) {
      const group = groupOf(option);
      counts.set(group, (counts.get(group) ?? 0) + 1);
    }
    const group = this.#group;
    if (group !== "") {
      if (!counts.has(group)) counts.set(group, 0);
      const ofGroup = found.filter((option) => groupOf(option) === group);
      return { counts, group, shown: ofGroup.slice(0, MAX_SHOWN), cut: new Set(), rest: Math.max(0, ofGroup.length - MAX_SHOWN) };
    }
    if (found.length <= MAX_SHOWN) {
      return { counts, group, shown: found, cut: new Set(), rest: 0 };
    }
    const shown: FlowAssigneeDto[] = [];
    const cut = new Set<string>();
    const taken = new Map<string, number>();
    for (const option of found) {
      const kind = groupOf(option);
      const count = taken.get(kind) ?? 0;
      if (count < PER_KIND) {
        shown.push(option);
        taken.set(kind, count + 1);
      } else {
        cut.add(kind);
      }
    }
    return { counts, group, shown, cut, rest: 0 };
  }

  private renderList(reset: boolean): void {
    const view = this.view();
    if (reset) {
      this.#active = view.shown.length > 0 ? 0 : -1;
    }
    const items: HTMLElement[] = [];
    // One kind alone: its heading first, with the way back, even when nothing of it matches.
    if (view.group !== "") items.push(this.heading(view.group, view));
    let group = view.group;
    view.shown.forEach((option, index) => {
      // The kinds come one after another (people first, then the backend's order); a heading starts each.
      const kind = groupOf(option);
      if (kind !== group) {
        group = kind;
        items.push(this.heading(kind, view));
      }
      const item = document.createElement("div");
      item.className = `picker-option${index === this.#active ? " is-active" : ""}`;
      item.setAttribute("role", "option");
      item.append(...describe(option, option.detail));
      item.addEventListener("click", () => this.add(option));
      items.push(item);
    });
    if (view.rest > 0) {
      items.push(textElement("div", t("assigneePicker.moreKeepTyping", { count: view.rest }), "picker-more"));
    }
    if (view.shown.length === 0) {
      items.push(textElement("div", t("formField.noMatch"), "picker-more"));
    }
    this.#list.replaceChildren(...items);
    this.#list.hidden = false;
    this.#list.querySelector(".is-active")?.scrollIntoView({ block: "nearest" });
  }

  // A kind's heading: "PEOPLE 204" and, at its end, "Show all" when some of it is left out, or "‹ All kinds" when it is
  // shown alone. The links take no focus: the keyboard stays in the search box.
  private heading(group: string, view: ListView): HTMLElement {
    const heading = document.createElement("div");
    heading.className = "picker-group";
    heading.append(textElement("span", GROUPS[group] ? t(GROUPS[group]) : group, "picker-group-name"));
    const count = view.counts.get(group) ?? 0;
    if (count > 1) heading.append(textElement("span", String(count), "picker-group-count"));
    const link = view.group !== "" ? { text: t("assigneePicker.allKinds"), to: "" } : view.cut.has(group) ? { text: t("common.showAll"), to: group } : null;
    if (link) {
      const button = textElement("button", link.text, "picker-group-link") as HTMLButtonElement;
      button.type = "button";
      button.tabIndex = -1;
      button.addEventListener("click", () => this.choose(link.to));
      heading.append(button);
    }
    return heading;
  }

  private choose(group: string): void {
    this.#group = group;
    this.renderList(true);
    this.#list.scrollTop = 0;
  }

  private onKey(event: KeyboardEvent): void {
    const shown = this.view().shown;
    if (event.key === "ArrowDown" || event.key === "ArrowUp") {
      event.preventDefault();
      const step = event.key === "ArrowDown" ? 1 : -1;
      this.#active = Math.max(0, Math.min(shown.length - 1, this.#active + step));
      this.renderList(false);
    } else if (event.key === "Enter") {
      // Enter picks the highlighted match; it never submits the surrounding form.
      event.preventDefault();
      const pick = shown[this.#active];
      if (pick !== undefined && !this.#list.hidden) {
        this.add(pick);
      }
    } else if (event.key === "Escape" && !this.#list.hidden) {
      event.preventDefault();
      event.stopPropagation(); // closes the list, not the dialog around it
      this.#list.hidden = true;
    } else if (event.key === "Backspace" && this.#search.value === "" && this.#chosen.length > 0) {
      this.drop(this.#chosen.length - 1);
    }
  }

  private add(option: FlowAssigneeDto): void {
    this.#chosen.push(option);
    this.#search.value = "";
    this.renderChosen();
    this.renderList(true);
    this.#search.focus();
    this.dispatchEvent(new Event("change", { bubbles: true }));
  }

  private leaveOut(index: number): void {
    const target = this.#chosen[index];
    if (!target) return;
    this.#chosen[index] = { ...target, isExcluded: true };
    this.renderChosen();
    this.dispatchEvent(new Event("change", { bubbles: true }));
  }

  private drop(index: number): void {
    this.#chosen.splice(index, 1);
    this.#confirming = -1;
    this.renderChosen();
    if (!this.#list.hidden) {
      this.renderList(false);
    }
    this.#search.focus();
    this.dispatchEvent(new Event("change", { bubbles: true }));
  }
}

customElements.define("bpm-assignee-picker", AssigneePicker);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-assignee-picker": AssigneePicker;
  }
}
