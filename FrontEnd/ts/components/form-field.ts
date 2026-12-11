// <bpm-field> - one process form field, drawn from its definition (PageFieldDto): a label and an
// input that fits its data type; read-only unless its mode lets the step edit it. It only draws and
// hands its value back keyed by field GUID; checking the value is the backend's job (the required
// mark and the input type are conveniences). Inside a page (<bpm-page>) its place comes from the
// page file.
//
// A field whose choices come from the process code (HasLookup) shows them under the input while
// typing: it announces "bpm-lookup" { fieldId, query, show } and the screen asks the backend, then
// calls show(items). Choosing one sets the value and announces "bpm-fill" { fills } (other fields'
// values that come with the choice) - the screen puts them in. A computed field is read-only and
// says so; its value is the backend's. A Reference field (a record chosen from a table) is such a
// field whose value is { id, text }: the box shows the text, only a choice from the list sets it.
//
// A page item may name a custom component (the process's own Web Component, App.Sdk/web/
// bpm-component.d.ts): this element loads /processes/components/<name>.js once, puts the component
// inside and reads the value from it. If it does not load, the standard input is used and the
// field says the component is unavailable; nothing else on the page is affected.
//
// A Files field takes any file but programs and scripts (user decision 2026-11-20; it took images only before): a row of
// tiles - a picture as its thumbnail, any other file as a card with its kind and size that downloads it. An editable one
// adds files (each uploaded at once; its Id is the value), moves them (the first is the main one) and removes them. Each
// file comes with a short-lived link the backend gave; it is sent back with the value (proof the page was shown it).
//
// A Table field holding a document's lines (SDK 1.17): a column with HasLookup is chosen per row as a lookup field is
// ("bpm-lookup" with the column's Id; a choice fills the row's other cells it names, the rest goes to the form as
// "bpm-fill"); an IsComputed column is read-only in the editable table and comes back with the page the backend draws
// again (its cells keep the focus across that). <bpm-field lines> right-aligns its number columns and their headings.
// A custom component may stand for a Table field too (it gets the columns). A Dropdown column (a Reference column, 2026-12-04)
// is a box per row that lists the column's choices as it is typed in and keeps the chosen record ({ id, text }), as a Dropdown
// field does; text typed or pasted that was not chosen is no record - the cell sends nothing and shows nothing once left.
import { uploadAttachment } from "../api/files.js";
import { apiUrl } from "../api/http.js";
import type { LookupItemDto, PageColumnDto, PageFieldDto } from "../api/types.js";
import { errorText, fileMark, formatDate, fromLocalInput, sizeText, textElement, toLocalInput } from "../dom.js";
import { numberText, referenceOf, type Reference } from "../page-data.js";
import { t } from "../i18n.js";

// Field data types (TemplateWorkflowFields.DataType) -> input types; Text is the default.
// A "Date & time" field (DateTime, 2026-11-28) is a date-and-time box in the person's own clock; it is sent and kept in UTC.
const INPUT_TYPES: Record<string, string> = { Number: "number", Decimal: "number", Date: "date", DateTime: "datetime-local", Bool: "checkbox" };
const LOOKUP_DELAY = 250; // ms of quiet typing before asking for choices
// The key a grid row's Id has in the row (SDK 1.18; the backend's FormValues.RowIdKey): never a column's, whose keys are GUIDs.
const ROW_ID = "id";

export interface LookupEventDetail {
  fieldId: string;
  query: string;
  show: (items: LookupItemDto[]) => void;
}

export class FormField extends HTMLElement {
  #field: PageFieldDto | null = null;
  #input: HTMLInputElement | null = null;
  #choices: HTMLUListElement | null = null;
  #timer = 0;
  #table: TableEditor | null = null;
  #files: FilesEditor | null = null;
  #custom: (HTMLElement & { value: unknown }) | null = null;
  #chosen: Reference | null = null; // a Reference field's record

  /** A custom component's element name (from the page file), set before `field`. */
  component: string | null = null;

  get field(): PageFieldDto | null {
    return this.#field;
  }

  set field(value: PageFieldDto) {
    this.#field = value;
    this.render();
  }

  get fieldId(): string {
    return this.#field?.fieldId ?? "";
  }

  get editable(): boolean {
    return this.#field?.mode === "Editable" || this.#field?.mode === "Required";
  }

  /** The value as JSON: string (text, "yyyy-MM-dd" dates, UTC moments), number, boolean, or null when empty; a table: its rows. */
  get value(): unknown {
    if (this.#custom !== null) {
      return this.#custom.value;
    }
    if (this.#table !== null) {
      return this.#table.rows();
    }
    if (this.#files !== null) {
      return this.#files.value();
    }
    const input = this.#input;
    if (input === null) {
      return null;
    }
    switch (this.#field?.dataType) {
      case "Reference":
        return this.#chosen;
      case "Bool":
        return input.checked;
      case "Number":
      case "Decimal":
        return input.value.trim() === "" ? null : Number(input.value);
      case "DateTime":
        return fromLocalInput(input.value);
      default:
        return input.value.trim() === "" ? null : input.value.trim();
    }
  }

  /** Puts a value the backend sent (a lookup's fill) into the input. */
  set value(value: unknown) {
    if (this.#custom !== null) {
      this.#custom.value = value;
      return;
    }
    if (this.#table !== null) {
      this.#table.load(Array.isArray(value) ? value : []);
      return;
    }
    if (this.#files !== null) {
      this.#files.load(value);
      return;
    }
    const input = this.#input;
    if (input === null) {
      return;
    }
    if (this.#field?.dataType === "Reference") {
      this.#chosen = referenceOf(value);
      input.value = this.#chosen?.text ?? "";
    } else if (this.#field?.dataType === "Bool") {
      input.checked = value === true;
    } else if (this.#field?.dataType === "DateTime") {
      input.value = toLocalInput(value);
    } else {
      input.value = value === null || value === undefined ? "" : String(value);
    }
  }

  /** The input inside (the page keeps the focus on it across a redraw). */
  get input(): HTMLInputElement | null {
    return this.#input;
  }

  private render(): void {
    const field = this.#field;
    if (field === null) {
      return;
    }
    const label = document.createElement("label");
    label.className = `field${field.dataType === "Bool" ? " is-check" : ""}${field.isComputed ? " is-computed" : ""}`;
    const caption = textElement("span", field.label ?? "");
    if (field.mode === "Required") {
      caption.append(textElement("span", " *", "field-required"));
    }
    if (field.isComputed) {
      caption.append(textElement("span", t("formField.calculated"), "field-computed"));
    }

    this.#table = null;
    this.#files = null;
    if (field.dataType === "Files") {
      const block = document.createElement("div");
      block.className = "field is-files";
      block.append(caption);
      this.#files = new FilesEditor(this.editable, field.label ?? "", () => this.dispatchEvent(new Event("change", { bubbles: true })));
      this.#files.load(field.value);
      block.append(this.#files.element);
      this.#input = null;
      this.replaceChildren(block);
      return;
    }
    if (field.dataType === "Table") {
      const block = document.createElement("div");
      block.className = "field is-table";
      block.append(caption);
      this.#table = new TableEditor(field.columns ?? [], this.editable, field.label ?? "", field.fieldId ?? "", this.hasAttribute("lines"));
      block.append(this.#table.element);
      if (this.#table.choices !== null) block.append(this.#table.choices);
      this.#table.load(Array.isArray(field.value) ? field.value : []);
      this.#input = null;
      this.replaceChildren(block);
      if (this.component) {
        void this.useComponent(this.component, block);
      }
      return;
    }

    const input = document.createElement("input");
    input.name = field.fieldId ?? "";
    input.type = INPUT_TYPES[field.dataType ?? ""] ?? "text";
    if (field.dataType === "Number") {
      input.step = "1";
    } else if (field.dataType === "Decimal") {
      input.step = "any";
    }
    this.#input = input;
    this.value = field.value;
    input.required = field.mode === "Required";
    input.readOnly = !this.editable;
    input.disabled = !this.editable && field.dataType === "Bool";
    if (field.dataType === "Reference") {
      // Typing searches; the record is the one chosen from the list (changed text drops it).
      input.addEventListener("input", () => {
        if (this.#chosen !== null && input.value !== this.#chosen.text) this.#chosen = null;
      });
    }
    label.append(caption, input);

    this.#choices = null;
    if (field.hasLookup && this.editable) {
      input.autocomplete = "off";
      const choices = document.createElement("ul");
      choices.className = "field-choices";
      choices.hidden = true;
      choices.addEventListener("pointerdown", (event) => event.preventDefault()); // keep the focus in the input
      this.#choices = choices;
      input.addEventListener("input", () => this.askChoices());
      input.addEventListener("focus", () => this.askChoices());
      input.addEventListener("blur", () => (choices.hidden = true));
      input.addEventListener("keydown", (event) => {
        if (event.key === "Escape") choices.hidden = true;
        if (event.key === "Enter" && !choices.hidden) {
          event.preventDefault();
          choices.querySelector<HTMLElement>("li[data-index]")?.click();
        }
      });
      label.append(choices);
    }
    this.replaceChildren(label);
    if (this.component) {
      void this.useComponent(this.component, label);
    }
  }

  // Loads the process's component and swaps it in for the standard input.
  private async useComponent(name: string, label: HTMLElement): Promise<void> {
    const field = this.#field!;
    try {
      if (!customElements.get(name)) {
        await import(apiUrl(`/processes/components/${encodeURIComponent(name)}.js`));
        await customElements.whenDefined(name);
      }
      const custom = document.createElement(name) as HTMLElement & { field: unknown; editable: boolean; value: unknown };
      custom.field = {
        fieldId: field.fieldId,
        label: field.label,
        dataType: field.dataType,
        mode: field.mode,
        isComputed: Boolean(field.isComputed),
        // A Table field's columns (SDK 1.17, bpm-component.d.ts): a row's value is keyed by their fieldId.
        ...(field.dataType === "Table"
          ? { columns: (field.columns ?? []).map((c) => ({ fieldId: c.fieldId, label: c.label, dataType: c.dataType, hasLookup: Boolean(c.hasLookup), isComputed: Boolean(c.isComputed) })) }
          : {}),
      };
      custom.editable = this.editable;
      custom.value = this.value;
      this.#custom = custom;
      this.#input = null;
      this.replaceChildren(custom);
    } catch {
      label.append(textElement("span", t("formField.componentUnavailable"), "field-component-problem"));
    }
  }

  private askChoices(): void {
    window.clearTimeout(this.#timer);
    this.#timer = window.setTimeout(() => {
      const detail: LookupEventDetail = {
        fieldId: this.fieldId,
        query: this.#input?.value ?? "",
        show: (items) => this.showChoices(items),
      };
      this.dispatchEvent(new CustomEvent<LookupEventDetail>("bpm-lookup", { detail, bubbles: true }));
    }, LOOKUP_DELAY);
  }

  private showChoices(items: LookupItemDto[]): void {
    const choices = this.#choices;
    if (choices === null || document.activeElement !== this.#input) {
      return;
    }
    drawChoices(choices, items, (item) => this.choose(item));
  }

  private choose(item: LookupItemDto): void {
    this.value = item.value;
    if (this.#choices) this.#choices.hidden = true;
    this.dispatchEvent(new CustomEvent("bpm-fill", { detail: { fills: item.fills ?? {} }, bubbles: true }));
    this.#input?.dispatchEvent(new Event("change", { bubbles: true }));
  }
}

// A lookup's choices in its list (a field's, or a table column's under the cell typed in): each its text and detail; a
// click chooses it.
function drawChoices(choices: HTMLUListElement, items: LookupItemDto[], choose: (item: LookupItemDto) => void): void {
  choices.replaceChildren(
    ...items.map((item, index) => {
      const row = textElement("li", item.text ?? "");
      row.dataset["index"] = String(index);
      if (item.detail) {
        row.append(textElement("span", item.detail, "field-choice-detail"));
      }
      row.addEventListener("click", () => choose(item));
      return row;
    }),
  );
  if (items.length === 0) {
    choices.append(textElement("li", t("formField.noMatch"), "field-choice-none"));
  }
  choices.hidden = false;
}

// A table field: a grid of the columns' inputs, one row per entry. Rows can be added and removed;
// arrow keys and Enter move between rows; pasting several lines (from Excel: tab-separated cells)
// fills rows from the cell pasted into. Read-only: a plain table. The value is the rows, each column
// GUID -> value (empty rows are left out; the backend checks the types and names row and column).
// SDK 1.17: a column the process code computes is a read-only cell (the computed field's look); a column with a lookup
// lists its choices under the cell typed in (`choices`, placed by the field outside the table's sideways scroll); lines:
// number columns right-aligned (CSS .table-field.is-lines .is-number). A Dropdown column's cell (Reference, 2026-12-04) keeps
// the record chosen for it (`#chosen`): its value is that record, its box shows the record's text. A row's Id (SDK 1.18: a grid
// whose rows are written to a table): a row that came with one keeps it on its `<tr data-id>` and sends it back under ROW_ID,
// never shown; a row added here has none (the backend gives it one), and a paste never copies one.
class TableEditor {
  readonly element = document.createElement("div");
  #body = document.createElement("tbody");
  /** A lookup column's choices, under the cell being typed in (null: no column has a lookup). */
  readonly choices: HTMLUListElement | null = null;
  #timer = 0;
  /** Each Dropdown cell's chosen record (none: nothing chosen). */
  readonly #chosen = new WeakMap<HTMLInputElement, Reference>();
  // The page is drawn again from the backend's answer when a value changes (computed cells): its cells are named so the
  // focus comes back to the same one (task.ts keeps the focus by an input's name).
  readonly #named: boolean;

  constructor(
    private readonly columns: PageColumnDto[],
    private readonly editable: boolean,
    private readonly label: string,
    private readonly fieldId = "",
    lines = false,
  ) {
    this.element.className = lines ? "table-field is-lines" : "table-field";
    this.#named = editable && columns.some((c) => c.hasLookup || c.isComputed);
    if (editable && columns.some((c) => c.hasLookup && !c.isComputed)) {
      const choices = document.createElement("ul");
      choices.className = "field-choices is-cell";
      choices.hidden = true;
      choices.addEventListener("pointerdown", (event) => event.preventDefault()); // keep the focus in the cell
      this.choices = choices;
    }
    const table = document.createElement("table");
    table.className = "table table-editor";
    const head = document.createElement("tr");
    head.append(...columns.map((c) => textElement("th", c.label ?? "", isNumber(c) ? "is-number" : "")));
    if (editable) head.append(textElement("th", "", "table-editor-actions"));
    const thead = document.createElement("thead");
    thead.append(head);
    table.append(thead, this.#body);
    this.element.append(table);
    if (editable) {
      const add = textElement("button", t("formField.addRow"), "btn-link");
      add.type = "button";
      add.addEventListener("click", () => {
        this.addRow({});
        this.#body.lastElementChild?.querySelector<HTMLInputElement>("input:not([readonly])")?.focus();
      });
      this.element.append(add);
      this.#body.addEventListener("paste", (event) => this.paste(event));
      this.#body.addEventListener("keydown", (event) => this.move(event));
    }
  }

  load(rows: unknown[]): void {
    this.#body.replaceChildren();
    for (const row of rows) this.addRow((row ?? {}) as Record<string, unknown>);
    if (this.editable && rows.length === 0) this.addRow({});
    if (!this.editable && rows.length === 0) {
      const empty = document.createElement("tr");
      const cell = textElement("td", t("formField.noRows"), "empty");
      cell.colSpan = Math.max(1, this.columns.length);
      empty.append(cell);
      this.#body.append(empty);
    }
  }

  rows(): Record<string, unknown>[] {
    const result: Record<string, unknown>[] = [];
    for (const tr of this.#body.querySelectorAll<HTMLTableRowElement>("tr[data-row]")) {
      const inputs = tr.querySelectorAll<HTMLInputElement>("input");
      const row: Record<string, unknown> = {};
      this.columns.forEach((column, i) => {
        const input = inputs[i];
        const value = input === undefined ? null : column.dataType === "Reference" ? (this.#chosen.get(input) ?? null) : cellValue(column, input);
        if (value !== null && value !== "") row[column.fieldId ?? ""] = value;
      });
      // An empty row is no row (its Id goes with it: the backend takes its table row out).
      if (Object.keys(row).length > 0) result.push(tr.dataset["id"] ? { [ROW_ID]: tr.dataset["id"], ...row } : row);
    }
    return result;
  }

  private addRow(values: Record<string, unknown>): void {
    const tr = document.createElement("tr");
    tr.dataset["row"] = "";
    const id = values[ROW_ID];
    if (typeof id === "string" && id !== "") tr.dataset["id"] = id;
    for (const column of this.columns) {
      const td = document.createElement("td");
      if (isNumber(column)) td.className = "is-number";
      const value = values[column.fieldId ?? ""];
      if (!this.editable) {
        td.textContent = value === null || value === undefined ? ""
          : column.dataType === "Bool" ? (value ? t("common.yes") : t("common.no"))
          : column.dataType === "DateTime" ? formatDate(String(value))
          : column.dataType === "Reference" ? (referenceOf(value)?.text ?? "")
          : typeof value === "number" && this.element.classList.contains("is-lines") ? numberText(value)
          : String(value);
      } else {
        const input = document.createElement("input");
        input.type = INPUT_TYPES[column.dataType ?? ""] ?? "text";
        input.setAttribute("aria-label", `${this.label}: ${column.label ?? ""}`);
        if (column.dataType === "Bool") input.checked = value === true;
        else if (column.dataType === "DateTime") input.value = toLocalInput(value);
        else if (column.dataType === "Reference") this.setRecord(input, value);
        else if (value !== null && value !== undefined) input.value = String(value);
        if (column.isComputed) {
          // The process code's: shown, never typed (what is sent for it is ignored); Tab passes it by.
          td.classList.add("is-computed");
          input.readOnly = true;
          input.disabled = column.dataType === "Bool";
          input.tabIndex = -1;
        } else {
          if (column.dataType === "Reference") this.dropdown(input);
          if (column.hasLookup) this.lookup(input, column);
        }
        td.append(input);
      }
      tr.append(td);
    }
    if (this.editable) {
      const td = document.createElement("td");
      const remove = textElement("button", "×", "table-editor-remove");
      remove.type = "button";
      remove.title = t("formField.removeRow");
      remove.addEventListener("click", () => {
        tr.remove();
        this.name();
        this.element.dispatchEvent(new Event("change", { bubbles: true }));
      });
      td.append(remove);
      tr.append(td);
    }
    this.#body.append(tr);
    this.name();
  }

  // Each cell named by its row and column (only a table the backend fills while it is typed in; see #named).
  private name(): void {
    if (!this.#named) return;
    [...this.#body.querySelectorAll("tr[data-row]")].forEach((tr, row) =>
      tr.querySelectorAll("input").forEach((input, i) => (input.name = `${this.fieldId}/${row}/${this.columns[i]?.fieldId ?? i}`)));
  }

  // A column whose cell is chosen from the process code's list ([Lookup] on the column): typing asks for the choices as a
  // lookup field does ("bpm-lookup", by the column's Id); a choice sets the cell.
  private lookup(input: HTMLInputElement, column: PageColumnDto): void {
    input.autocomplete = "off";
    const ask = (): void => {
      window.clearTimeout(this.#timer);
      this.#timer = window.setTimeout(() => {
        const detail: LookupEventDetail = { fieldId: column.fieldId ?? "", query: input.value, show: (items) => this.showChoices(input, column, items) };
        this.element.dispatchEvent(new CustomEvent<LookupEventDetail>("bpm-lookup", { detail, bubbles: true }));
      }, LOOKUP_DELAY);
    };
    input.addEventListener("input", ask);
    input.addEventListener("focus", ask);
    input.addEventListener("blur", () => {
      if (this.choices) this.choices.hidden = true;
    });
    input.addEventListener("keydown", (event) => {
      const open = this.choices !== null && !this.choices.hidden;
      if (event.key === "Escape" && open) this.choices!.hidden = true;
      if (event.key === "Enter" && open) {
        event.preventDefault();
        event.stopPropagation(); // the choice, not the next row
        this.choices!.querySelector<HTMLElement>("li[data-index]")?.click();
      }
    });
  }

  // A Dropdown cell: typing searches, and only a choice sets the record - text that is not the chosen record's drops it; leaving
  // the cell shows what it holds (nothing when nothing was chosen), so text typed and not chosen is visibly no value.
  private dropdown(input: HTMLInputElement): void {
    input.autocomplete = "off";
    input.addEventListener("input", () => {
      if (this.#chosen.get(input)?.text !== input.value) this.#chosen.delete(input);
    });
    input.addEventListener("blur", () => (input.value = this.#chosen.get(input)?.text ?? ""));
  }

  // A Dropdown cell's record: a { id, text } value (a choice, a fill, the stored value) is kept and its text shown; anything else
  // (text, nothing) empties the cell.
  private setRecord(input: HTMLInputElement, value: unknown): void {
    const record = referenceOf(value);
    if (record === null) this.#chosen.delete(input);
    else this.#chosen.set(input, record);
    input.value = record?.text ?? "";
  }

  private showChoices(input: HTMLInputElement, column: PageColumnDto, items: LookupItemDto[]): void {
    const choices = this.choices;
    const field = choices?.parentElement;
    if (!choices || !field || document.activeElement !== input) return;
    drawChoices(choices, items, (item) => this.choose(input, column, item));
    const box = field.getBoundingClientRect();
    const cell = input.getBoundingClientRect();
    choices.style.top = `${cell.bottom - box.top}px`;
    choices.style.left = `${cell.left - box.left}px`;
    choices.style.minWidth = `${cell.width}px`;
  }

  // A choice: its value in the cell (a Dropdown cell's: the record), what it fills in the same row (keys that are this table's
  // columns), the rest is the form's (a top-level field's Id: "bpm-fill", as a lookup field's choice); then "change", so the
  // backend works the page out.
  private choose(input: HTMLInputElement, chosen: PageColumnDto, item: LookupItemDto): void {
    if (chosen.dataType === "Reference") this.setRecord(input, item.value);
    else input.value = input.type === "datetime-local" ? toLocalInput(item.value) : item.value === null || item.value === undefined ? "" : String(item.value);
    if (this.choices) this.choices.hidden = true;
    const fills: Record<string, unknown> = { ...(item.fills ?? {}) };
    const cells = input.closest("tr")?.querySelectorAll("input");
    this.columns.forEach((column, i) => {
      const id = column.fieldId ?? "";
      const cell = cells?.[i];
      if (!(id in fills) || cell === undefined) return;
      if (column.dataType === "Reference") this.setRecord(cell, fills[id]);
      else if (cell.type === "checkbox") cell.checked = fills[id] === true;
      else if (cell.type === "datetime-local") cell.value = toLocalInput(fills[id]);
      else cell.value = fills[id] === null || fills[id] === undefined ? "" : String(fills[id]);
      delete fills[id];
    });
    if (Object.keys(fills).length > 0) this.element.dispatchEvent(new CustomEvent("bpm-fill", { detail: { fills }, bubbles: true }));
    input.dispatchEvent(new Event("change", { bubbles: true }));
  }

  // Excel / Sheets copy: lines of tab-separated cells. They fill from the cell pasted into, adding rows. Pasted text is no
  // record: a Dropdown cell it lands on is emptied (its choice is made in the cell).
  private paste(event: ClipboardEvent): void {
    const text = event.clipboardData?.getData("text/plain") ?? "";
    if (!text.includes("\t") && !text.includes("\n")) return; // a single value: the normal paste
    const target = event.target instanceof HTMLInputElement ? event.target : null;
    const tr = target?.closest("tr");
    if (!target || !tr) return;
    event.preventDefault();
    const firstRow = [...this.#body.children].indexOf(tr);
    const firstCol = [...tr.querySelectorAll("input")].indexOf(target);
    const lines = text.replace(/\r/g, "").split("\n");
    if (lines[lines.length - 1] === "") lines.pop(); // Excel ends the copy with a line break
    lines.forEach((line, r) => {
      while (this.#body.children.length <= firstRow + r) this.addRow({});
      const inputs = this.#body.children[firstRow + r]!.querySelectorAll<HTMLInputElement>("input");
      line.split("\t").forEach((cell, c) => {
        const input = inputs[firstCol + c];
        if (input === undefined || input.readOnly) return; // a computed column takes nothing pasted
        if (this.columns[firstCol + c]?.dataType === "Reference") this.setRecord(input, null);
        else if (input.type === "checkbox") input.checked = /^(1|true|yes|evet|x)$/i.test(cell.trim());
        else input.value = cell.trim();
      });
    });
    this.element.dispatchEvent(new Event("change", { bubbles: true }));
  }

  // Arrow keys move between rows; Enter moves down (on the last row it adds one).
  private move(event: KeyboardEvent): void {
    const input = event.target instanceof HTMLInputElement ? event.target : null;
    const tr = input?.closest("tr");
    if (!input || !tr) return;
    const col = [...tr.querySelectorAll("input")].indexOf(input);
    const go = (row: Element | null): void => row?.querySelectorAll<HTMLInputElement>("input")[col]?.focus();
    if (event.key === "ArrowDown" || (event.key === "Enter" && !event.shiftKey)) {
      event.preventDefault();
      if (tr.nextElementSibling === null && event.key === "Enter") this.addRow({});
      go(tr.nextElementSibling);
    } else if (event.key === "ArrowUp") {
      event.preventDefault();
      go(tr.previousElementSibling);
    }
  }
}

function isNumber(column: PageColumnDto): boolean {
  return column.dataType === "Number" || column.dataType === "Decimal";
}

function cellValue(column: PageColumnDto, input: HTMLInputElement): unknown {
  switch (column.dataType) {
    case "Bool":
      return input.checked ? true : null;
    case "Number":
    case "Decimal":
      return input.value.trim() === "" ? null : Number(input.value);
    case "DateTime":
      return fromLocalInput(input.value);
    default:
      return input.value.trim() === "" ? null : input.value.trim();
  }
}

customElements.define("bpm-field", FormField);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-field": FormField;
  }
}

// A Files field: its files in order (the first is the main one). Editable: "+ Add files" uploads each chosen file at once
// (the backend checks its type, its size and how many a field holds), ← → move one, × removes it from the field - only its
// reference: the file itself stays (user decision 2026-11-20). A picture opens in a new tab, any other file downloads. The
// backend says which is which (isImage, size: from the file's own record); a file without them is shown as a picture, as
// every Files field held only pictures before.
interface FileValue {
  id: string;
  name: string;
  url: string;
  isImage?: boolean;
  size?: number;
}

class FilesEditor {
  readonly element = document.createElement("div");
  #files: FileValue[] = [];
  readonly #list = document.createElement("ul");
  readonly #error = textElement("p", "", "form-error");

  constructor(
    private readonly editable: boolean,
    private readonly label: string,
    private readonly changed: () => void,
  ) {
    this.element.className = "files-field";
    this.#list.className = "files-list";
    this.#error.hidden = true;
    this.element.append(this.#list);
    if (editable) {
      const picker = document.createElement("input");
      picker.type = "file";
      picker.multiple = true;
      picker.hidden = true;
      const add = textElement("button", t("formField.addFiles"), "btn-link");
      add.type = "button";
      add.addEventListener("click", () => picker.click());
      picker.addEventListener("change", () => void this.upload([...(picker.files ?? [])]).finally(() => (picker.value = "")));
      this.element.append(add, picker, this.#error);
    }
  }

  load(value: unknown): void {
    this.#files = (Array.isArray(value) ? value : []).filter((f): f is FileValue => typeof f === "object" && f !== null && typeof (f as FileValue).id === "string");
    this.draw();
  }

  value(): FileValue[] | null {
    return this.#files.length === 0 ? null : this.#files.map((f) => ({ id: f.id, name: f.name, url: f.url }));
  }

  private async upload(chosen: File[]): Promise<void> {
    this.#error.hidden = true;
    for (const file of chosen) {
      try {
        const uploaded = await uploadAttachment(file);
        this.#files.push({ id: uploaded.id ?? "", name: uploaded.name ?? file.name, url: uploaded.url ?? "", isImage: uploaded.isImage, size: uploaded.size });
        this.draw();
        this.changed();
      } catch (error) {
        this.#error.textContent = `${file.name}: ${errorText(error)}`;
        this.#error.hidden = false;
      }
    }
  }

  private draw(): void {
    if (this.#files.length === 0) {
      this.#list.replaceChildren(textElement("li", this.editable ? t("formField.noFileYet") : t("formField.noFile"), "files-empty"));
      return;
    }
    this.#list.replaceChildren(...this.#files.map((file, index) => {
      const li = document.createElement("li");
      li.className = `files-item${index === 0 ? " is-main" : ""}`;
      // No link (the screen did not give one): the file's name, never a broken image.
      if (!file.url) {
        li.append(textElement("span", file.name, "files-name"));
      } else if (file.isImage === false) {
        // Not a picture: a card with its kind and size that downloads it under its own name.
        const card = document.createElement("a");
        card.className = "files-card";
        card.href = apiUrl(file.url);
        card.download = file.name;
        card.title = file.name;
        card.append(textElement("span", fileMark(file.name), "files-mark"), textElement("span", file.name, "files-card-name"));
        if (typeof file.size === "number") card.append(textElement("span", sizeText(file.size), "files-size"));
        li.append(card);
      } else {
        const link = document.createElement("a");
        link.href = apiUrl(file.url);
        link.target = "_blank";
        link.rel = "noopener";
        link.title = file.name;
        const image = document.createElement("img");
        image.src = apiUrl(file.url);
        image.alt = `${this.label}: ${file.name}`;
        image.loading = "lazy";
        link.append(image);
        li.append(link);
      }
      if (index === 0 && this.#files.length > 1) li.append(textElement("span", t("formField.main"), "files-main"));
      if (this.editable) {
        const tools = document.createElement("div");
        tools.className = "files-tools";
        const button = (text: string, title: string, run: () => void, disabled = false): HTMLButtonElement => {
          const b = textElement("button", text, "files-tool");
          b.type = "button";
          b.title = title;
          b.disabled = disabled;
          b.addEventListener("click", () => {
            run();
            this.draw();
            this.changed();
          });
          return b;
        };
        const move = (to: number): void => {
          const [moved] = this.#files.splice(index, 1);
          this.#files.splice(to, 0, moved!);
        };
        tools.append(
          button("←", t("formField.moveLeft"), () => move(index - 1), index === 0),
          button("→", t("formField.moveRight"), () => move(index + 1), index === this.#files.length - 1),
          button("×", t("formField.removeFromField"), () => this.#files.splice(index, 1)),
        );
        li.append(tools);
      }
      return li;
    }));
  }
}
