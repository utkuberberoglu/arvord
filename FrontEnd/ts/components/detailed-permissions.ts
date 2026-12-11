import type {
  DetailedPermissionDto, DetailedPermissionsDto, FlowAssigneeDto, RuleTargetDto, SetDetailedPermissionRequest,
} from "../api/types.js";
import { errorText, textElement } from "../dom.js";
import { t, type TextKey } from "../i18n.js";
import { assigneeChip } from "./assignee-picker.js";

// <bpm-detailed-permissions> - the work tracker's detailed permissions (2026-11-06), written once for the two places
// that show them: a project's Settings (its own) and Administration → Work tracking (the company's defaults). The page
// hands it where they come from and go (a PermissionSource); the card's header is the page's. The permissions sit in
// their groups (Tickets, Comments, Attachments, Time tracking, Planning), a row each: what it is and what it lets one
// do, who has it - while no rule is written its base right in words ("Everyone who works in the project"), otherwise
// the deciding rule's targets as chips (a denied one struck through, "Denied") - and where that comes from (Default,
// Company default, This project). With canChange, "Change" opens the assignee picker in the row (Save / Cancel; Escape
// cancels), and a rule written at this level can go back to the default ("Use the default"). Every change is one
// request whose answer is the whole list; the card draws from it. What each permission means, who may change it and
// that the lead and administrators always have them are the backend's. Announces "permissions-changed".

/** Where the card's permissions come from and go. */
export interface PermissionSource {
  /** The source a rule written here has: "Project" in a project's Settings, "General" for the company's defaults. */
  own: "Project" | "General";
  read(): Promise<DetailedPermissionsDto>;
  write(permission: string, change: SetDetailedPermissionRequest): Promise<DetailedPermissionsDto>;
}

/** Who has a permission while no rule is written: its base right, in words. */
const BASE_WORDS: Readonly<Record<string, TextKey>> = {
  Browse: "detailedPermissions.baseBrowse",
  Work: "detailedPermissions.baseWork",
  Admin: "detailedPermissions.baseAdmin",
};

/** Where it comes from, as its badge says it. */
const SOURCE_WORDS: Readonly<Record<string, TextKey>> = {
  Base: "detailedPermissions.sourceBase",
  General: "detailedPermissions.sourceGeneral",
  Project: "detailedPermissions.sourceProject",
};

/** A key's words, or the backend's word when there is no key for it. */
const said = (keys: Readonly<Record<string, TextKey>>, word: string | null | undefined): string => {
  const key = keys[word ?? ""];
  return key ? t(key) : word ?? "";
};

// A rule's target as the picker holds it: the matching choice (with its detail), denied or not; a target no longer among
// the choices keeps its own name.
function asChosen(target: RuleTargetDto, choices: readonly FlowAssigneeDto[]): FlowAssigneeDto {
  const type = target.type ?? "";
  const id = target.id?.toLowerCase() ?? null;
  const ids = {
    userId: type === "User" ? id : null,
    positionId: type === "Position" ? id : null,
    departmentId: type === "Department" || type === "DepartmentTree" ? id : null,
  };
  const same = (a: string | null | undefined, b: string | null): boolean => (a?.toLowerCase() ?? null) === b;
  const known = choices.find((c) => c.type === type && same(c.userId, ids.userId) && same(c.positionId, ids.positionId)
    && same(c.departmentId, ids.departmentId));
  return { ...(known ?? { type, ...ids, label: target.name ?? "", name: target.name ?? "" }), isExcluded: target.excluded === true };
}

export class DetailedPermissions extends HTMLElement {
  #source: PermissionSource | null = null;
  #data: DetailedPermissionsDto = {};
  #editing = ""; // the permission whose list is open in its row
  #saving = false;
  #problem = ""; // why the permissions could not be read

  /** Reads the permissions; without a source, again from the one given before. */
  async load(source?: PermissionSource): Promise<void> {
    if (source) this.#source = source;
    if (!this.#source) return;
    try {
      this.#data = await this.#source.read();
      this.#problem = "";
    } catch (error) {
      this.#problem = errorText(error);
    }
    this.#editing = "";
    this.#render();
  }

  // One change: the buttons wait while it goes; the answer is drawn, a refusal stays in the row (the list being edited too).
  async #change(code: string, change: SetDetailedPermissionRequest): Promise<void> {
    if (this.#saving || !this.#source) return;
    this.#saving = true;
    const buttons = [...this.querySelectorAll<HTMLButtonElement>("button")];
    for (const button of buttons) button.disabled = true;
    const error = this.#rowOf(code)?.querySelector<HTMLElement>(".dperm-error");
    if (error) error.hidden = true;
    try {
      this.#data = await this.#source.write(code, change);
      this.#editing = "";
      this.#render();
      this.#focusChange(code);
      this.dispatchEvent(new Event("permissions-changed", { bubbles: true }));
    } catch (failure) {
      for (const button of buttons) button.disabled = false;
      if (error) {
        error.textContent = errorText(failure);
        error.hidden = false;
      }
    } finally {
      this.#saving = false;
    }
  }

  #rowOf(code: string): HTMLElement | undefined {
    return [...this.querySelectorAll<HTMLElement>(".dperm-row")].find((row) => row.dataset["code"] === code);
  }

  #focusChange(code: string): void {
    this.#rowOf(code)?.querySelector<HTMLButtonElement>(".dperm-change")?.focus();
  }

  #edit(code: string): void {
    this.#editing = code;
    this.#render();
  }

  #cancel(code: string): void {
    this.#editing = "";
    this.#render();
    this.#focusChange(code);
  }

  // ---- Drawing --------------------------------------------------------------------------------

  #render(): void {
    const parts: HTMLElement[] = [];
    if (this.#problem) {
      const problem = textElement("p", this.#problem, "form-error");
      problem.setAttribute("role", "alert");
      parts.push(problem);
    }
    // The groups in the order the backend lists the permissions.
    const groups = new Map<string, DetailedPermissionDto[]>();
    for (const permission of this.#data.permissions ?? []) {
      const group = permission.group ?? "";
      groups.set(group, [...(groups.get(group) ?? []), permission]);
    }
    for (const [group, permissions] of groups) {
      const section = document.createElement("section");
      section.className = "dperm-group";
      const list = document.createElement("ul");
      list.className = "dperm-list";
      list.append(...permissions.map((p) => this.#row(p)));
      section.append(textElement("h3", group), list);
      parts.push(section);
    }
    this.replaceChildren(...parts);
  }

  // A permission: what it is, who has it, where that comes from - and, for whoever may change it, Change / Use the default.
  #row(p: DetailedPermissionDto): HTMLLIElement {
    const code = p.code ?? "";
    const label = p.label ?? "";
    const editing = this.#editing === code;
    const row = document.createElement("li");
    row.className = `dperm-row${editing ? " is-editing" : ""}`;
    row.dataset["code"] = code;

    const what = document.createElement("div");
    what.className = "dperm-what";
    what.append(textElement("strong", label), textElement("span", p.description ?? "", "dperm-description"));

    const side = document.createElement("div");
    side.className = "dperm-side";
    const source = textElement("span", said(SOURCE_WORDS, p.source), "dperm-source");
    source.dataset["source"] = p.source ?? "";
    side.append(source);
    if (this.#data.canChange && !editing) {
      side.append(this.#button(t("ticketsPage.change"), "btn-secondary dperm-change", t("detailedPermissions.changeWho", { label }), () => this.#edit(code)));
      if (p.source === this.#source?.own) {
        side.append(this.#button(t("detailedPermissions.useDefault"), "btn-link", t("detailedPermissions.useDefaultFor", { label }),
          () => void this.#change(code, { targets: null, useDefault: true })));
      }
    }

    const error = textElement("p", "", "form-error dperm-error");
    error.setAttribute("role", "alert");
    error.hidden = true;
    row.append(what, this.#who(p), side);
    if (editing) row.append(this.#editor(p));
    row.append(error);
    return row;
  }

  // Who has it: its base right in words, or the deciding rule's targets (a denied one struck through).
  #who(p: DetailedPermissionDto): HTMLElement {
    const who = document.createElement("div");
    who.className = "dperm-who";
    const targets = p.targets ?? [];
    if (p.source === "Base" || targets.length === 0) {
      who.append(textElement("span", p.source === "Base" ? said(BASE_WORDS, p.base) : t("detailedPermissions.nobody"), "dperm-base"));
      return who;
    }
    for (const target of targets) {
      const chip = assigneeChip(target.type, target.name, Boolean(target.excluded));
      if (target.excluded) {
        chip.title = t("detailedPermissions.deniedHint");
      }
      who.append(chip);
    }
    return who;
  }

  // The list being changed: it starts from who has it now (the deciding rule; a base right names nobody).
  #editor(p: DetailedPermissionDto): HTMLElement {
    const code = p.code ?? "";
    const choices = this.#data.choices ?? [];
    const box = document.createElement("div");
    box.className = "dperm-edit";
    const picker = document.createElement("bpm-assignee-picker");
    picker.forPermission = true;
    picker.options = choices;
    picker.value = p.source === "Base" ? [] : (p.targets ?? []).map((t) => asChosen(t, choices));
    const actions = document.createElement("div");
    actions.className = "card-actions";
    actions.append(
      this.#button(t("common.cancel"), "btn-secondary", "", () => this.#cancel(code)),
      this.#button(t("common.save"), "btn-primary", "", () => void this.#change(code, { targets: picker.request, useDefault: false })),
    );
    box.append(
      textElement("p", t("detailedPermissions.deniedText"), "form-text"),
      picker,
      actions,
    );
    // Escape closes the picker's matches first (it stops there), then the editing.
    box.addEventListener("keydown", (event) => {
      if (event.key === "Escape" && !event.defaultPrevented && !this.#saving) {
        event.preventDefault();
        this.#cancel(code);
      }
    });
    queueMicrotask(() => picker.querySelector<HTMLInputElement>(".picker-search")?.focus());
    return box;
  }

  #button(text: string, className: string, label: string, run: () => void): HTMLButtonElement {
    const button = textElement("button", text, className);
    button.type = "button";
    if (label) button.setAttribute("aria-label", label);
    button.addEventListener("click", run);
    return button;
  }
}

customElements.define("bpm-detailed-permissions", DetailedPermissions);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-detailed-permissions": DetailedPermissions;
  }
}
