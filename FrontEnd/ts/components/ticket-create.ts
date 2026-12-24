import { createTicket, getTicketForm, hasFeature, may } from "../api/projects.js";
import type { TicketFormDto, TicketFormFieldDto, TicketRefDto } from "../api/types.js";
import { errorText, textElement } from "../dom.js";
import { t } from "../i18n.js";
import { useEditorStyles } from "./rich-editor.js";

// <bpm-ticket-create> - the "Create ticket" window of a project, the same on every project page. open(code) asks the
// backend what may be chosen there (the project's ticket types, the priorities, the people who can work in it, the
// tickets that can be a parent, the open sprints) and shows the form; which parents a type takes follows its kind (a
// standard ticket: an epic, optional; a sub-task: a ticket, needed; an epic: none), and only a standard ticket is put
// in a sprint, in a project with Sprints on - the rules themselves are the backend's. The custom fields the project requires on the chosen type are
// asked too (TicketFormDto.Fields). The description is rich text (<bpm-rich-editor>), without pictures: the ticket they
// would be attached to does not exist yet. The Assignee shows only for who may assign tickets (projects.ts → may).
// A ticket made is announced (ticket-created, detail: its key);
// the page then shows itself again. "Create another" keeps the window open for the next one. The window is made when it
// first opens, in the screens' language (the element itself is made before the language's file is loaded).

export interface TicketCreatePreset {
  /** The parent the new ticket starts with (a ticket page's "Add child"). */
  parentId?: string;
  /**
   * That parent as the form shows it ("ERP-12 Its title"): a parent the lists leave out (a finished ticket - the backend takes
   * it) is still offered when it is the one asked for.
   */
  parentLabel?: string;
  /** The kind of type to start with: "Standard", "SubTask" or "Epic". */
  kind?: string;
  /** The sprint a standard ticket starts in (the backlog's section, the board's running sprint). */
  sprintId?: string;
}

export class TicketCreate extends HTMLElement {
  readonly #dialog = document.createElement("dialog");
  readonly #form = document.createElement("form");
  readonly #project = input("text");
  readonly #type = document.createElement("select");
  readonly #title = input("text");
  // Rich text, without pictures: the ticket they would be attached to does not exist yet.
  readonly #description = document.createElement("bpm-rich-editor");
  readonly #priority = document.createElement("select");
  readonly #owner = document.createElement("select");
  readonly #ownerField = document.createElement("label");
  readonly #parent = document.createElement("select");
  readonly #parentField = document.createElement("label");
  readonly #sprint = document.createElement("select");
  readonly #sprintField = document.createElement("label");
  readonly #fields = document.createElement("div");
  #fieldControls = new Map<string, HTMLInputElement | HTMLSelectElement>();
  readonly #another = input("checkbox");
  readonly #note = textElement("p", "", "form-text");
  readonly #error = textElement("p", "", "form-error");
  readonly #submit = textElement("button", "", "btn-primary");
  #code = "";
  #presetParent: { id: string; label: string } | null = null;
  #meta: TicketFormDto = {};
  #built = false;

  // The editor's stylesheet comes with the page (the window itself is made when it first opens).
  connectedCallback(): void {
    useEditorStyles();
  }

  private build(): void {
    if (this.#built) return;
    this.#built = true;
    this.#dialog.className = "dialog is-wide";
    this.#dialog.setAttribute("aria-label", t("projectTabs.createTicket"));
    this.#form.className = "form";
    this.#form.noValidate = true;

    this.#project.readOnly = true;
    this.#title.required = true;
    this.#title.maxLength = 255;
    this.#description.setAttribute("label", t("projectsPage.description"));
    this.#description.setAttribute("placeholder", t("ticketCreate.descriptionHint"));
    this.#description.pictureNote = t("ticketCreate.pictureNote");
    this.#description.addEventListener("save", () => this.#form.requestSubmit());
    this.#error.setAttribute("role", "alert");
    this.#error.hidden = true;
    this.#note.hidden = true;
    this.#submit.type = "submit";
    this.#submit.textContent = t("common.create");
    const cancel = textElement("button", t("common.cancel"), "btn-secondary");
    cancel.type = "button";
    cancel.addEventListener("click", () => this.#dialog.close());
    const another = document.createElement("label");
    another.className = "field is-check";
    another.append(this.#another, t("ticketCreate.another"));
    field(t("boardPage.assignee"), this.#owner, this.#ownerField);
    field(t("boardPage.parent"), this.#parent, this.#parentField);
    field(t("ticketsPage.sprint"), this.#sprint, this.#sprintField);

    this.#form.append(
      textElement("h3", t("projectTabs.createTicket")),
      row(field(t("ticketCreate.project"), this.#project), field(t("common.type"), this.#type)),
      field(t("ticketCreate.title"), this.#title),
      textField(t("projectsPage.description"), this.#description),
      row(field(t("boardPage.priority"), this.#priority), this.#ownerField),
      this.#parentField,
      this.#sprintField,
      this.#fields,
      another,
      this.#note,
      this.#error,
      actions(cancel, this.#submit),
    );
    this.#dialog.append(this.#form);
    this.append(this.#dialog);

    this.#type.addEventListener("change", () => this.showForKind(null));
    this.#form.addEventListener("submit", (event) => {
      event.preventDefault();
      void this.create();
    });
  }

  /** Opens the window for the project (named by its code). */
  async open(code: string, preset: TicketCreatePreset = {}): Promise<void> {
    this.build();
    this.#code = code;
    this.#error.hidden = true;
    this.#note.hidden = true;
    this.#title.value = "";
    this.#description.value = "";
    this.#description.people = [];
    this.#another.checked = false;
    this.#fieldControls = new Map();
    this.#submit.disabled = false;
    try {
      this.#meta = await getTicketForm(code);
    } catch (error) {
      this.#meta = {};
      this.fail(error);
      this.#submit.disabled = true;
    }
    const meta = this.#meta;
    this.#project.value = meta.project ? `${meta.project.code ?? ""} · ${meta.project.name ?? ""}` : code;
    const types = meta.types ?? [];
    options(this.#type, types.map((type): [string, string] => [type.id ?? "", type.name ?? ""]));
    // Start with the kind asked for (a child of an epic is a standard ticket, of a ticket a sub-task); otherwise the first standard type.
    const wanted = preset.kind ?? "Standard";
    const first = types.find((type) => type.kind === wanted) ?? types[0];
    this.#type.value = first?.id ?? "";
    options(this.#priority, [["", t("ticketCreate.none")], ...(meta.priorities ?? []).map((p): [string, string] => [p.id ?? "", p.name ?? ""])]);
    options(this.#owner, [["", t("ticketCreate.nobody")], ...(meta.people ?? []).map((p): [string, string] => [p.id ?? "", p.name ?? ""])]);
    // Given to someone only by who may assign tickets; "@" offers the people who can work in the project.
    this.#ownerField.hidden = !may(meta.project, "ticket.assign");
    this.#description.people = (meta.people ?? []).map((p) => ({ id: p.id ?? "", name: p.name ?? "", detail: p.detail ?? null }));
    const sprints = meta.sprints ?? [];
    options(this.#sprint, [
      ["", t("ticketCreate.noSprint")],
      ...sprints.map((s): [string, string] => [s.id ?? "", s.state === "Active" ? t("ticketCreate.running", { name: s.name ?? "" }) : s.name ?? ""]),
    ]);
    this.#sprint.value = sprints.some((s) => s.id === preset.sprintId) ? preset.sprintId ?? "" : "";
    this.#presetParent = preset.parentId && preset.parentLabel ? { id: preset.parentId, label: preset.parentLabel } : null;
    this.showForKind(preset.parentId ?? null);
    this.#dialog.showModal();
    this.#title.focus();
  }

  // What the chosen type takes, by its kind (the backend checks the same rules when it saves): the parents it may
  // have, and - a standard ticket only - a sprint.
  private showForKind(parent: string | null): void {
    const kind = (this.#meta.types ?? []).find((type) => type.id === this.#type.value)?.kind ?? "";
    const tickets: TicketRefDto[] = kind === "SubTask" ? this.#meta.tickets ?? [] : kind === "Standard" ? this.#meta.epics ?? [] : [];
    this.#parentField.hidden = kind === "Epic" || kind === "";
    const none: [string, string][] = kind === "SubTask" ? [["", t("ticketCreate.chooseTicket")]] : [["", t("ticketCreate.none")]];
    const choices = tickets.map((ticket): [string, string] => [ticket.id ?? "", `${ticket.key ?? ""} ${ticket.title ?? ""}`]);
    // The parent the page asked for, even when the list leaves it out (a finished ticket).
    const asked = this.#presetParent;
    if (asked && asked.id === parent && kind !== "Epic" && !choices.some(([id]) => id === asked.id)) choices.unshift([asked.id, asked.label]);
    options(this.#parent, [...none, ...choices]);
    this.#parent.required = kind === "SubTask";
    this.#parent.value = parent !== null && choices.some(([id]) => id === parent) ? parent : "";
    this.#sprintField.hidden = kind !== "Standard" || !hasFeature(this.#meta.project, "Sprints") || (this.#meta.sprints ?? []).length === 0;
    this.showFields();
  }

  // The custom fields the chosen type must have here, each with its control (a value typed stays while the type changes).
  private showFields(): void {
    const typeId = this.#type.value;
    const wanted = (this.#meta.fields ?? []).filter((f) => f.typeId === typeId);
    const kept = this.#fieldControls;
    this.#fieldControls = new Map();
    this.#fields.className = "form";
    this.#fields.hidden = wanted.length === 0;
    this.#fields.replaceChildren(...wanted.map((f) => {
      const control = kept.get(f.id ?? "") ?? this.fieldControl(f);
      this.#fieldControls.set(f.id ?? "", control);
      return field(f.name ?? "", control);
    }));
  }

  private fieldControl(f: TicketFormFieldDto): HTMLInputElement | HTMLSelectElement {
    const choose = (items: [string, string][]): HTMLSelectElement => {
      const select = document.createElement("select");
      options(select, [["", t("ticketCreate.choose")], ...items]);
      select.required = true;
      return select;
    };
    switch (f.type) {
      case "Option":
        return choose((f.options ?? []).map((o): [string, string] => [o.id ?? "", o.name ?? ""]));
      case "User":
        return choose((this.#meta.people ?? []).map((p): [string, string] => [p.id ?? "", p.name ?? ""]));
      case "Bool":
        return choose([["true", t("common.yes")], ["false", t("common.no")]]);
      default: {
        const control = input(f.type === "Number" ? "number" : f.type === "Date" ? "date" : "text");
        if (f.type === "Number") control.step = "any";
        control.required = true;
        return control;
      }
    }
  }

  private async create(): Promise<void> {
    this.#error.hidden = true;
    if (!this.#form.reportValidity()) return;
    this.#submit.disabled = true;
    try {
      const made = await createTicket(this.#code, {
        typeId: this.#type.value,
        title: this.#title.value,
        description: this.#description.value || null,
        priorityId: this.#priority.value || null,
        ownerId: this.#ownerField.hidden ? null : this.#owner.value || null,
        parentId: this.#parentField.hidden ? null : this.#parent.value || null,
        sprintId: this.#sprintField.hidden ? null : this.#sprint.value || null,
        fields: Object.fromEntries([...this.#fieldControls].map(([id, control]) => [id, control.value.trim() || null])),
      });
      this.dispatchEvent(new CustomEvent("ticket-created", { bubbles: true, detail: { key: made.key ?? "" } }));
      if (this.#another.checked) {
        this.#note.textContent = t("ticketCreate.created", { key: made.key ?? t("ticketCreate.theTicket") });
        this.#note.hidden = false;
        this.#title.value = "";
        this.#description.value = "";
        for (const control of this.#fieldControls.values()) control.value = "";
        this.#title.focus();
      } else {
        this.#dialog.close();
      }
    } catch (error) {
      this.fail(error);
    } finally {
      this.#submit.disabled = false;
    }
  }

  private fail(error: unknown): void {
    this.#error.textContent = errorText(error);
    this.#error.hidden = false;
  }
}

function input(type: string): HTMLInputElement {
  const el = document.createElement("input");
  el.type = type;
  return el;
}

function field(label: string, control: HTMLElement, el = document.createElement("label")): HTMLLabelElement {
  el.className = "field";
  el.append(label, control);
  return el;
}

// A field whose control is not one input (the rich editor holds a toolbar): no <label> around it - a click in it would
// go to its first button - but a caption beside it; the editor names its text itself.
function textField(label: string, control: HTMLElement): HTMLDivElement {
  const el = document.createElement("div");
  el.className = "field";
  el.append(textElement("span", label), control);
  return el;
}

function row(...fields: HTMLElement[]): HTMLDivElement {
  const el = document.createElement("div");
  el.className = "form-row";
  el.append(...fields);
  return el;
}

function actions(...buttons: HTMLElement[]): HTMLDivElement {
  const el = document.createElement("div");
  el.className = "form-actions";
  el.append(...buttons);
  return el;
}

function options(select: HTMLSelectElement, items: [string, string][]): void {
  select.replaceChildren(...items.map(([value, label]) => new Option(label, value)));
}

customElements.define("bpm-ticket-create", TicketCreate);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-ticket-create": TicketCreate;
  }
}
