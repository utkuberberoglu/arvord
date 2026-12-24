import { apiUrl } from "../api/http.js";
import type { DataListActionDto } from "../api/types.js";
import { errorText, fileMark, showMenu, textElement } from "../dom.js";
import { cellState, listFailure, numberText, startHref, type CellState, type TreeTable } from "../page-data.js";
import { t } from "../i18n.js";

// <bpm-tree> - a read-only table whose rows open in place (a tree): a row with hasChildren shows ▸, and a click on it or
// anywhere else on the row (but its links: a picture, a process, the row's buttons) opens it (user, 2026-11-05); opening
// asks the loader for the rows under it, drawn indented below it; closing it removes them. The rows come from the backend
// (a list page's or a process command's answer); here only drawing. Each row is a record: its "id", "hasChildren"
// and the columns' values (a column "OnHand" reads the property "onHand"); each cell carries its column (td[data-col]).
// Numbers are right-aligned. A row that is a process (its "processNo") has its first cell as a link to that process's page.
// SDK 1.17: a cell value { text, tone, detail } is a state - the product's pill (<bpm-status tone>) with its second line
// under it; a row whose rows are another kind of thing opens onto one row across the columns holding a table of its own
// (the loader answers a TreeTable, page-data.ts); a tree that says its own empty sentence (empty="…") also says it is
// loading (after LOADING_AFTER_MS; loading="…" its words) and, when its rows cannot be read, why, with Try again; and
// buttons-shown="N" keeps a row's first N buttons in sight and puts the others behind "⋯" (the product's menu).

export type TreeRow = Record<string, unknown>;
/** The rows under a row (parent null: the top rows); under a row, a table of its own instead (page-data.ts → treeTable). */
export type TreeLoader = (parent: string | null) => Promise<TreeRow[] | TreeTable>;
/** A row's buttons: links to start a process from it (the list decides which; the tree only draws them). */
export type TreeLinks = (row: TreeRow) => { label: string; href: string }[];

/** How long a list waits before it says it is loading (a quick answer shows no flicker). */
export const LOADING_AFTER_MS = 300;

/** The row buttons the backend gave this viewer (a list's or a report command's [RowAction]s), as the tree draws them. */
export function rowLinks(actions: DataListActionDto[] | null | undefined): TreeLinks | undefined {
  return actions && actions.length > 0 ? (row) => links(actions, row) : undefined;
}

// A row property as the columns read it ("IsForSale" -> isForSale).
function read(row: TreeRow, name: string): unknown {
  return row[name.charAt(0).toLowerCase() + name.slice(1)] ?? row[name];
}

// The row's buttons: each action whose When holds, as a link to the start page with the form's values from the row
// (a field: the value; a table's columns: one row). Which values go where is the backend's (the action's Fills).
function links(actions: DataListActionDto[], row: TreeRow): { label: string; href: string }[] {
  return actions
    .filter((a) => !a.when || read(row, a.when) === true)
    .map((a) => ({ label: a.label ?? "", href: startHref(a, (from) => read(row, from)) }));
}

/** A state in a list cell: the product's pill with its word, its second line under it (the product's history-note). */
export function stateParts(state: CellState): HTMLElement[] {
  const pill = document.createElement("bpm-status");
  pill.setAttribute("tone", state.tone);
  pill.textContent = state.text;
  return state.detail ? [pill, textElement("span", state.detail, "history-note")] : [pill];
}

/** A list's one row across its columns: its empty sentence, or that it is loading. */
export function noteRow(text: string, span: number): HTMLTableRowElement {
  const cell = textElement("td", text, "empty");
  cell.colSpan = Math.max(1, span);
  const tr = document.createElement("tr");
  tr.append(cell);
  return tr;
}

/** In a list's place when its rows could not be read: why (the command's message) and Try again. */
export function failureNote(error: unknown, retry: () => void): HTMLElement {
  const note = textElement("div", `${listFailure(errorText(error))} `, "bpm-note is-error");
  note.setAttribute("role", "alert");
  const again = textElement("button", t("tree.tryAgain"), "btn-link");
  again.type = "button";
  again.addEventListener("click", retry);
  note.append(again);
  return note;
}

export class TreeView extends HTMLElement {
  #columns: string[] = [];
  #labels: string[] = [];
  #loader: TreeLoader | null = null;
  #links: TreeLinks | null = null;

  /** Draws the top rows: columns (row properties), their headings, and how to read the rows under a row. */
  async show(columns: string[], labels: string[], loader: TreeLoader, links?: TreeLinks): Promise<void> {
    this.#columns = columns;
    this.#labels = labels;
    this.#loader = loader;
    this.#links = links ?? null;
    const table = document.createElement("table");
    table.className = "table tree-table";
    const head = document.createElement("tr");
    head.append(...columns.map((c, i) => textElement("th", labels[i] ?? c)));
    if (this.#links) head.append(textElement("th", "", "tree-links-head"));
    const thead = document.createElement("thead");
    thead.append(head);
    const body = document.createElement("tbody");
    table.append(thead, body);
    this.replaceChildren(table);
    const span = columns.length + (this.#links ? 1 : 0);
    // A tree that says its own empty sentence also says it is loading, and why it could not read its rows (opt-in, N5).
    const states = this.hasAttribute("empty");
    let answer: TreeRow[] | TreeTable;
    if (!states) {
      answer = await loader(null);
    } else {
      const loading = window.setTimeout(() => body.replaceChildren(noteRow(this.getAttribute("loading") || t("common.loading"), span)), LOADING_AFTER_MS);
      try {
        answer = await loader(null);
      } catch (error) {
        // In the list's place (unless a newer show() drew it meanwhile).
        if (table.parentNode === this) this.replaceChildren(failureNote(error, () => void this.show(columns, labels, loader, links)));
        return;
      } finally {
        window.clearTimeout(loading);
      }
      body.replaceChildren();
    }
    const rows = Array.isArray(answer) ? answer : [];
    if (rows.length === 0) {
      body.append(noteRow(this.getAttribute("empty") || t("tree.nothing"), span));
      return;
    }
    body.append(...rows.map((r) => this.row(r, 0, "")));
  }

  // path: the ids above this row, so the same item under two parents opens on its own.
  private row(record: TreeRow, depth: number, path: string): HTMLTableRowElement {
    const tr = document.createElement("tr");
    const id = String(record["id"] ?? "");
    const key = `${path}/${id}`;
    tr.dataset["key"] = key;
    tr.dataset["depth"] = String(depth);
    this.#columns.forEach((column, i) => {
      const value = read(record, column);
      const td = cellOf(value, column);
      if (i === 0) {
        td.classList.add("tree-first");
        td.style.setProperty("--tree-depth", String(depth));
        processLink(td, record, value);
        if (record["hasChildren"] === true) {
          const toggle = textElement("button", "▸", "tree-toggle");
          toggle.type = "button";
          toggle.setAttribute("aria-expanded", "false");
          toggle.setAttribute("aria-label", t("tree.openRow", { name: cellState(value)?.text ?? cellText(value) }));
          toggle.addEventListener("click", () => void this.toggle(tr, toggle, record, depth, key));
          td.prepend(toggle);
          // The whole row opens it too; its links keep their own click, and selecting text does not open it
          tr.classList.add("tree-openable");
          tr.addEventListener("click", (event) => {
            if ((event.target as Element).closest("a, button, input, select, textarea")) return;
            if (getSelection()?.toString()) return;
            toggle.click();
          });
        } else {
          td.prepend(textElement("span", "", "tree-leaf"));
        }
      }
      tr.append(td);
    });
    if (this.#links) {
      const td = document.createElement("td");
      td.className = "tree-links";
      // buttons-shown="N": the row's first N buttons stay in sight, the others are behind "⋯" (as hidden links it clicks).
      const shown = Number.parseInt(this.getAttribute("buttons-shown") ?? "", 10);
      const behind: HTMLAnchorElement[] = [];
      for (const link of this.#links(record)) {
        const a = textElement("a", link.label, "tree-link") as HTMLAnchorElement;
        a.href = link.href;
        // The page's CSS (its design) may colour each button: .tree-link[data-action="Sell"] { --row-action: … }.
        a.dataset["action"] = link.label;
        if (shown >= 0 && td.childElementCount >= shown) {
          a.hidden = true;
          behind.push(a);
        }
        td.append(a);
      }
      if (behind.length > 0) {
        const first = read(record, this.#columns[0] ?? "");
        td.append(moreButton(behind, cellState(first)?.text ?? cellText(first)));
      }
      tr.append(td);
    }
    return tr;
  }

  private async toggle(tr: HTMLTableRowElement, toggle: HTMLButtonElement, record: TreeRow, depth: number, key: string): Promise<void> {
    const open = toggle.getAttribute("aria-expanded") === "true";
    if (open) {
      // Removes every row drawn under this one (deeper rows right after it).
      let next = tr.nextElementSibling as HTMLTableRowElement | null;
      while (next && Number(next.dataset["depth"]) > depth) {
        const after = next.nextElementSibling as HTMLTableRowElement | null;
        next.remove();
        next = after;
      }
      toggle.setAttribute("aria-expanded", "false");
      toggle.textContent = "▸";
      return;
    }
    if (!this.#loader) return;
    toggle.disabled = true;
    try {
      const rows = await this.#loader(String(record["id"] ?? ""));
      tr.after(...(Array.isArray(rows) ? rows.map((r) => this.row(r, depth + 1, key)) : [this.ownTable(rows, depth + 1)]));
      toggle.setAttribute("aria-expanded", "true");
      toggle.textContent = "▾";
    } finally {
      toggle.disabled = false;
    }
  }

  // The rows under a row that are another kind of thing (a warehouse's counts under the warehouse; N14): one row across
  // the columns, after an empty first cell, holding a table with its own headings - or its words when it has no row.
  private ownTable(own: TreeTable, depth: number): HTMLTableRowElement {
    const tr = document.createElement("tr");
    tr.className = "tree-own";
    tr.dataset["depth"] = String(depth);
    const span = this.#columns.length + (this.#links ? 1 : 0);
    const holder = document.createElement("td");
    if (span > 1) {
      tr.append(document.createElement("td"));
      holder.colSpan = span - 1;
    }
    if (own.rows.length === 0) {
      holder.append(textElement("span", own.empty ?? t("tree.nothing"), "bpm-text"));
    } else {
      const table = document.createElement("table");
      table.className = "table";
      const head = document.createElement("tr");
      head.append(...own.columns.map((c, i) => textElement("th", own.labels[i] ?? c)));
      table.createTHead().append(head);
      const body = table.createTBody();
      for (const record of own.rows) {
        const line = document.createElement("tr");
        own.columns.forEach((column, i) => {
          const value = read(record, column);
          const td = cellOf(value, column);
          if (i === 0) processLink(td, record, value);
          line.append(td);
        });
        body.append(line);
      }
      holder.append(table);
    }
    tr.append(holder);
    return tr;
  }
}

// A cell: a state as the product's pill, a file as its thumbnail, a number right-aligned, anything else as its text.
function cellOf(value: unknown, column: string): HTMLTableCellElement {
  const state = cellState(value);
  let td: HTMLTableCellElement;
  if (state !== null) {
    td = document.createElement("td");
    td.append(...stateParts(state));
  } else {
    td = textElement("td", isFile(value) ? "" : cellText(value), typeof value === "number" ? "num tree-num" : "");
    if (isFile(value)) td.append(thumbnail(value));
  }
  td.dataset["col"] = column;
  return td;
}

// The page's one menu for the row buttons behind "⋯" (the product's .context-menu, as the backlog's and the chat's).
let rowMenu: HTMLElement | null = null;

// "⋯" at a row's end: its buttons that are not in sight, in the product's menu (dom.ts → showMenu); choosing one follows
// its link as a click on the button would (inside the mobile app too).
function moreButton(behind: HTMLAnchorElement[], rowName: string): HTMLButtonElement {
  const more = textElement("button", "⋯", "btn-link tree-more");
  more.type = "button";
  more.setAttribute("aria-label", t("tree.moreFor", { name: rowName }).trim());
  more.setAttribute("aria-haspopup", "menu");
  more.addEventListener("click", () => {
    if (rowMenu === null) {
      rowMenu = document.createElement("div");
      rowMenu.className = "context-menu";
      rowMenu.setAttribute("role", "menu");
      rowMenu.hidden = true;
      document.body.append(rowMenu);
    }
    const box = more.getBoundingClientRect();
    showMenu(rowMenu, box.left, box.bottom + 4, behind.map((a) => ({ label: a.textContent ?? "", run: () => a.click() })));
  });
  return more;
}

// A row that is a process (its "processNo"): its first cell is a link to the process's page.
function processLink(td: HTMLTableCellElement, record: TreeRow, value: unknown): void {
  const processNo = record["processNo"];
  if (typeof processNo !== "number" || isFile(value) || cellState(value) !== null) return;
  const link = textElement("a", td.textContent ?? "", "tree-process") as HTMLAnchorElement;
  link.href = `task.html?no=${encodeURIComponent(String(processNo))}`;
  link.title = t("tree.openProcess");
  td.replaceChildren(link);
}

interface FileCell {
  id: string;
  name: string;
  url: string;
  isImage?: boolean;
}

// A file the backend sent (a FileRef): { id, name, url, isImage, size } - a picture as a thumbnail, any other file as its
// kind that downloads it (one without isImage is a picture: lists showed only pictures before).
function isFile(value: unknown): value is FileCell {
  return typeof value === "object" && value !== null && typeof (value as FileCell).url === "string" && typeof (value as FileCell).id === "string";
}

function thumbnail(file: FileCell): HTMLAnchorElement {
  const link = document.createElement("a");
  link.href = apiUrl(file.url);
  if (file.isImage === false) {
    link.className = "tree-file";
    link.download = file.name;
    link.title = file.name;
    link.textContent = fileMark(file.name);
    return link;
  }
  link.target = "_blank";
  link.rel = "noopener";
  link.className = "tree-thumb";
  const image = document.createElement("img");
  image.src = apiUrl(file.url);
  image.alt = file.name;
  image.loading = "lazy";
  link.append(image);
  return link;
}

function cellText(value: unknown): string {
  if (value === null || value === undefined) return "";
  if (typeof value === "number") return numberText(value);
  if (typeof value === "boolean") return value ? t("common.yes") : t("common.no");
  if (typeof value === "string" && /^\d{4}-\d{2}-\d{2}T/.test(value)) return value.slice(0, 10);
  return String(value);
}

customElements.define("bpm-tree", TreeView);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-tree": TreeView;
  }
}
