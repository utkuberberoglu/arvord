// <bpm-page> - a step's page: the page folder's HTML as the backend filtered it (hidden fields are
// not in it; each <bpm-field> carries its GUID), its page.css and page.js. It fills every
// <bpm-field> with its field data, then runs the page script (App.Sdk/web/bpm-page.d.ts). It
// decides nothing: which fields there are and in which mode is the backend's; values are still read
// from the <bpm-field> elements inside, by field GUID. The HTML comes from the process's own files
// (written by its developers), so it is inserted as markup; <script> tags in it never run.
// A <bpm-list command="name" columns="A,B" labels="..."> (the page designer writes it when a table
// is dropped as a list) is filled with the rows the process's command answers: a read-only table,
// each row carrying its record's Id (data-id). A <bpm-tree command="name" columns labels> is the same with rows that
// open in place: the command is asked again with { parent: <row id> } for the rows under a row. A <bpm-diagram command>
// draws the command's tree (one node with its children) top-down; it is drawn again when a value on the page changes
// (the command reads the values typed now, e.g. the item chosen).
// SDK 1.17: a list's or a tree's cell may be a state (the product's pill); a list or tree with empty="…" says its own
// empty sentence, that it is loading (after a moment; loading="…") and why it failed, with Try again; a tree's row may
// open onto a table of its own (the command answers { columns, labels, rows, empty } for it); a section with
// data-collapsible="closed" starts folded, and what the person opened stays open when the page is drawn again; page.js
// reads whether the viewer can act (canAct).
import { apiUrl } from "../api/http.js";
import type { DataListActionDto, PageDto, PageFieldDto } from "../api/types.js";
import { failureNote, LOADING_AFTER_MS, noteRow, rowLinks, stateParts } from "./tree.js";
import type { DiagramNode } from "./diagram.js";
import { formatDate, textElement } from "../dom.js";
import { cellState, treeTable } from "../page-data.js";
import { t } from "../i18n.js";

/** Named commands of the process (its C# code); the screen sends them to the backend. */
export interface PageApi {
  command: (name: string, args: Record<string, unknown>) => Promise<unknown>;
}

export interface PageModel {
  page: PageDto;
  fields: PageFieldDto[];
  /** False: every field read-only (the person cannot act on this step). page.js reads it as canAct. */
  canEdit: boolean;
  api?: PageApi;
  /** The page's CSS as text, instead of its file (the page designer's preview of unsaved styles). */
  css?: string;
  /** A report's page: each list can be downloaded in these formats (run asks the backend for the file). */
  downloads?: { formats: string[]; run: (command: string, columns: string[], labels: string[], format: string) => Promise<void> };
  /** The buttons on the rows of a <bpm-tree>, by its command (the viewer's; the backend decides). */
  rowActions?: Record<string, DataListActionDto[]>;
}

type PageScript = (page: unknown) => void;
const scripts = new Map<string, Promise<PageScript | null>>(); // a page's module is loaded once
// The closed sections (data-collapsible="closed") the person opened, by sectionKey: open again when the page is drawn again.
const opened = new Set<string>();

export class PageView extends HTMLElement {
  #root: HTMLElement | null = null;
  #api: PageApi | undefined;
  #rowActions: Record<string, DataListActionDto[]> | undefined;

  /** Fills every list and tree again (a report's Refresh: the commands get the values typed now). */
  refreshLists(): void {
    if (this.#root === null) return;
    for (const list of this.#root.querySelectorAll<HTMLElement>("bpm-list")) void fillList(list, this.#api);
    for (const tree of this.#root.querySelectorAll("bpm-tree")) void fillTree(tree, this.#api, this.#rowActions);
    for (const diagram of this.#root.querySelectorAll("bpm-diagram")) void fillDiagram(diagram, this.#api, this.#rowActions);
  }

  set model(model: PageModel) {
    const root = document.createElement("div");
    this.#root = root;
    this.#api = model.api;
    this.#rowActions = model.rowActions;
    root.className = "bpm-page-root";
    if (model.css !== undefined) {
      const style = document.createElement("style");
      style.textContent = model.css;
      root.append(style);
    } else if (model.page.styleUrl) {
      const style = document.createElement("link");
      style.rel = "stylesheet";
      style.href = apiUrl(model.page.styleUrl);
      root.append(style);
    }
    const template = document.createElement("template");
    template.innerHTML = model.page.html ?? "";
    // A piece the backend marked hidden on this step (data-bpm-hide in page.html) is left out.
    template.content.querySelectorAll("[data-bpm-hidden]").forEach((piece) => piece.remove());
    root.append(template.content);
    customElements.upgrade(root); // the <bpm-field>s get their class before their data is set

    const fields = new Map(model.fields.map((f) => [f.fieldId ?? "", f]));
    for (const control of root.querySelectorAll("bpm-field")) {
      const field = fields.get(control.getAttribute("field") ?? "");
      if (field === undefined) {
        control.remove();
        continue;
      }
      control.component = control.getAttribute("component");
      control.field = model.canEdit ? field : { ...field, mode: "ReadOnly" };
    }
    pruneEmpty(root);
    for (const section of root.querySelectorAll<HTMLElement>("[data-bpm-section][data-collapsible]")) {
      if (section.dataset["collapsible"] === "closed") {
        const key = sectionKey(section); // read before page.js writes into its title
        section.dataset["foldKey"] = key;
        setFolded(section, !opened.has(key));
      }
      collapsible(section, true);
    }
    // The commands read the values typed on the page, and the screen puts this page on the screen right after its model is
    // set: the lists are filled once that is done (a microtask later), or they would be asked with no values at all.
    const diagrams = [...root.querySelectorAll("bpm-diagram")];
    queueMicrotask(() => {
      for (const list of root.querySelectorAll<HTMLElement>("bpm-list")) void fillList(list, model.api);
      for (const tree of root.querySelectorAll("bpm-tree")) void fillTree(tree, model.api, model.rowActions);
      for (const diagram of diagrams) void fillDiagram(diagram, model.api, model.rowActions);
    });
    if (diagrams.length > 0) {
      let timer = 0;
      root.addEventListener("change", () => {
        window.clearTimeout(timer);
        timer = window.setTimeout(() => diagrams.forEach((d) => void fillDiagram(d, model.api, model.rowActions)), 200);
      });
    }
    if (model.downloads && model.downloads.formats.length > 0) {
      for (const list of root.querySelectorAll<HTMLElement>("bpm-list, bpm-tree")) list.before(downloadBar(list, model.downloads));
    }
    for (const tabs of root.querySelectorAll<HTMLElement>(".bpm-tabs")) {
      makeTabs(tabs);
    }
    this.replaceChildren(root);
    if (model.page.scriptUrl) {
      void runScript(apiUrl(model.page.scriptUrl), pageApi(root, model.api, model.canEdit));
    }
  }
}

async function runScript(url: string, page: unknown): Promise<void> {
  if (!scripts.has(url)) {
    scripts.set(
      url,
      import(url)
        .then((module: { default?: PageScript }) => module.default ?? null)
        .catch((error: unknown) => {
          console.warn(`Page script ${url} could not be loaded`, error);
          return null;
        }),
    );
  }
  const script = await scripts.get(url)!;
  try {
    script?.(page);
  } catch (error) {
    console.warn(`Page script ${url} failed`, error); // the page and the form still work
  }
}

// The rows of a <bpm-list>: its command's answer, one table row per record (data-id = its Id).
async function fillList(list: HTMLElement, api: PageApi | undefined): Promise<void> {
  const split = (name: string): string[] =>
    (list.getAttribute(name) ?? "")
      .split(",")
      .map((part) => part.trim())
      .filter(Boolean);
  const columns = split("columns");
  const labels = split("labels");
  const newTable = (): HTMLTableElement => {
    const table = document.createElement("table");
    table.className = "table bpm-list-table";
    const head = document.createElement("tr");
    head.append(...columns.map((column, index) => textElement("th", labels[index] ?? column)));
    table.createTHead().append(head);
    return table;
  };
  // A list that says its own empty sentence also says it is loading, and why it could not be read (opt-in, N5).
  const states = api !== undefined && list.hasAttribute("empty");
  const loading = states
    ? window.setTimeout(() => {
        const waiting = newTable();
        waiting.createTBody().append(noteRow(list.getAttribute("loading") || t("common.loading"), columns.length));
        list.replaceChildren(waiting);
      }, LOADING_AFTER_MS)
    : 0;
  let rows: unknown;
  try {
    if (!api) throw new Error("no commands here");
    rows = await api.command(list.getAttribute("command") ?? "", {});
  } catch (error) {
    list.replaceChildren(states
      ? failureNote(error, () => void fillList(list, api))
      : textElement("p", t("pageView.listUnavailable"), "bpm-list-note"));
    return;
  } finally {
    window.clearTimeout(loading);
  }
  const filled = newTable();
  const body = document.createElement("tbody");
  for (const row of Array.isArray(rows) ? rows : []) {
    const record = (typeof row === "object" && row !== null ? row : {}) as Record<string, unknown>;
    const line = document.createElement("tr");
    if (typeof record["id"] === "string") line.dataset["id"] = record["id"];
    line.append(...columns.map((column) => listCell(record[column[0]!.toLowerCase() + column.slice(1)] ?? record[column])));
    body.append(line);
  }
  if (body.childElementCount === 0) {
    if (states) {
      body.append(noteRow(list.getAttribute("empty") || t("pageView.noRecords"), columns.length));
    } else {
      const empty = textElement("td", t("pageView.noRecords"), "bpm-list-note");
      empty.colSpan = Math.max(columns.length, 1);
      body.append(document.createElement("tr"));
      body.lastElementChild!.append(empty);
    }
  }
  filled.append(body);
  list.replaceChildren(filled);
}

// A <bpm-list>'s cell: a state as the product's pill (SDK 1.17), anything else as its text.
function listCell(value: unknown): HTMLTableCellElement {
  const state = cellState(value);
  if (state === null) return textElement("td", cellText(value));
  const td = document.createElement("td");
  td.append(...stateParts(state));
  return td;
}

// A <bpm-diagram> in a page: its command answers one node with its children (or null: nothing to draw).
async function fillDiagram(diagram: HTMLElementTagNameMap["bpm-diagram"], api: PageApi | undefined,
  rowActions: Record<string, DataListActionDto[]> | undefined): Promise<void> {
  const command = diagram.getAttribute("command") ?? "";
  try {
    if (!api) throw new Error("no commands here");
    const root = await api.command(command, {});
    diagram.show(root !== null && typeof root === "object" && !Array.isArray(root) ? (root as DiagramNode) : null, rowLinks(rowActions?.[command]));
  } catch {
    diagram.replaceChildren(textElement("p", t("pageView.diagramUnavailable"), "bpm-list-note"));
  }
}

// A <bpm-tree> in a page: its command answers the top rows ({}) and the rows under one ({ parent }).
async function fillTree(tree: HTMLElementTagNameMap["bpm-tree"], api: PageApi | undefined,
  rowActions: Record<string, DataListActionDto[]> | undefined): Promise<void> {
  const split = (name: string): string[] =>
    (tree.getAttribute(name) ?? "").split(",").map((part) => part.trim()).filter(Boolean);
  const command = tree.getAttribute("command") ?? "";
  try {
    if (!api) throw new Error("no commands here");
    await tree.show(split("columns"), split("labels"), async (parent) => {
      const rows = await api.command(command, parent === null ? {} : { parent });
      // Under a row, the command may answer a table of its own ({ columns, labels, rows, empty }) instead of rows.
      return Array.isArray(rows) ? (rows as Record<string, unknown>[]) : (parent !== null ? treeTable(rows) : null) ?? [];
    }, rowLinks(rowActions?.[command]));
  } catch {
    tree.replaceChildren(textElement("p", t("pageView.listUnavailable"), "bpm-list-note"));
  }
}

function cellText(value: unknown): string {
  if (value === null || value === undefined) return "";
  if (typeof value === "boolean") return value ? t("common.yes") : t("common.no");
  if (typeof value === "string" && /^\d{4}-\d{2}-\d{2}T/.test(value)) return formatDate(value);
  return String(value);
}

// What page.js gets (App.Sdk/web/bpm-page.d.ts).
function pageApi(root: HTMLElement, api: PageApi | undefined, canAct: boolean): unknown {
  const nothing = (): Promise<never> => Promise.reject(new Error(t("pageView.noQueries")));
  return {
    root,
    canAct,
    field(name: string) {
      const element = [...root.querySelectorAll("bpm-field")].find((f) => f.getAttribute("name")?.toLowerCase() === name.toLowerCase());
      if (!element) return null;
      return {
        name,
        element,
        get value() {
          return element.value;
        },
        set value(value: unknown) {
          element.value = value;
          element.dispatchEvent(new Event("change", { bubbles: true }));
        },
      };
    },
    section(id: string) {
      const element = root.querySelector<HTMLElement>(`#${CSS.escape(id)}`);
      if (!element) return null;
      return {
        element,
        show: (visible: boolean) => (element.hidden = !visible),
        collapsible: (on: boolean) => collapsible(element, on),
        collapse: (folded: boolean) => setFolded(element, folded),
      };
    },
    command: (name: string, args: Record<string, unknown> = {}) => (api ? api.command(name, args) : nothing()),
    on(event: string, listener: () => void) {
      if (event === "change") root.addEventListener("change", listener);
    },
    // Fills the page's lists and trees again (after a command changed what they show).
    refreshLists: () => root.closest("bpm-page")?.refreshLists(),
  };
}

/**
 * Rows and sections a step shows nothing of are left out: after the backend took out the step's
 * hidden fields and marked its hidden pieces, a row with nothing left goes, then a section with
 * nothing but its title. The one rule; the page designer asks it too (its canvas and preview).
 */
export function pruneEmpty(root: ParentNode): void {
  root.querySelectorAll(".bpm-row").forEach((row) => {
    if (row.childElementCount === 0) row.remove();
  });
  root.querySelectorAll("[data-bpm-section]").forEach((section) => {
    const content = [...section.children].filter((c) => !c.matches(".bpm-section-title"));
    if (content.every((c) => c.matches(".bpm-grid") && c.childElementCount === 0)) section.remove();
  });
}

// <div class="bpm-tabs"> holding sections: a strip of their names (data-tab, else their title), one
// section shown at a time. Only the view: the hidden sections' fields are still sent. The page designer's canvas draws its
// tabs with it too (first: the tab it shows; shown: told which tab a click showed); a page shows the first.
export function makeTabs(tabs: HTMLElement, first = 0, shown?: (index: number) => void): void {
  const sections = [...tabs.children].filter((c): c is HTMLElement => c instanceof HTMLElement && c.matches("[data-bpm-section]"));
  if (sections.length === 0) return;
  const strip = document.createElement("div");
  strip.className = "bpm-tabs-strip";
  strip.setAttribute("role", "tablist");
  const show = (index: number): void =>
    sections.forEach((section, i) => {
      section.hidden = i !== index;
      strip.children[i]?.setAttribute("aria-selected", String(i === index));
    });
  sections.forEach((section, i) => {
    const name = section.getAttribute("data-tab") ?? section.querySelector(".bpm-section-title")?.textContent?.trim() ?? t("pageView.tab", { number: i + 1 });
    const button = textElement("button", name);
    button.type = "button";
    button.setAttribute("role", "tab");
    button.addEventListener("click", () => {
      show(i);
      shown?.(i);
    });
    strip.append(button);
  });
  tabs.prepend(strip);
  show(first < sections.length ? first : 0);
}

/**
 * A list, tree or diagram drawn as the page draws it when its command answers no rows: its headings and its empty sentence.
 * The page designer's canvas shows it so (it runs no command). A tree's row buttons given (their labels, 2026-12-05): one row
 * with no values carries them, as every row will.
 */
export function drawWithoutRows(list: Element, buttons: readonly string[] = []): void {
  const none: PageApi = { command: () => Promise.resolve([]) };
  if (list.matches("bpm-tree") && buttons.length > 0) {
    const one: PageApi = { command: () => Promise.resolve([{}]) };
    void fillTree(list as HTMLElementTagNameMap["bpm-tree"], one, { [list.getAttribute("command") ?? ""]: buttons.map((label) => ({ label, fills: [] })) });
  } else if (list.matches("bpm-tree")) void fillTree(list as HTMLElementTagNameMap["bpm-tree"], none, undefined);
  else if (list.matches("bpm-diagram")) void fillDiagram(list as HTMLElementTagNameMap["bpm-diagram"], none, undefined);
  else if (list instanceof HTMLElement) void fillList(list, none);
}

// A section whose title folds it (only the view: its fields stay on the page and are sent). Its title says whether it is
// open (aria-expanded).
function collapsible(section: HTMLElement, on: boolean): void {
  section.classList.toggle("is-collapsible", on);
  const title = section.querySelector<HTMLElement>(".bpm-section-title");
  if (title === null) return;
  if (on) title.setAttribute("aria-expanded", String(!section.classList.contains("is-folded")));
  else title.removeAttribute("aria-expanded");
  if (title.dataset["foldWired"]) return;
  title.dataset["foldWired"] = "true";
  title.tabIndex = 0;
  const fold = (): void => {
    if (!section.classList.contains("is-collapsible")) return;
    const folded = !section.classList.contains("is-folded");
    setFolded(section, folded);
    // A closed section the person opened stays open when the page is drawn again (and closed when they close it).
    const key = section.dataset["foldKey"];
    if (key !== undefined) {
      if (folded) opened.delete(key);
      else opened.add(key);
    }
  };
  title.addEventListener("click", fold);
  title.addEventListener("keydown", (event) => {
    if (event.key === "Enter" || event.key === " ") {
      event.preventDefault();
      fold();
    }
  });
}

// Folds or opens a section; its title says which while it folds.
function setFolded(section: HTMLElement, folded: boolean): void {
  section.classList.toggle("is-folded", folded);
  const title = section.querySelector<HTMLElement>(".bpm-section-title");
  if (title !== null && section.classList.contains("is-collapsible")) title.setAttribute("aria-expanded", String(!folded));
}

// Which closed section this is across the page's drawings: its id, its designer id, else its title as page.html wrote it.
function sectionKey(section: HTMLElement): string {
  return section.id || section.dataset["bpmId"] || section.querySelector(".bpm-section-title")?.textContent?.trim() || "";
}

customElements.define("bpm-page", PageView);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-page": PageView;
  }
}

// A list's download buttons (one per format): its command, columns and headings go to the backend, which runs the command
// as the page does (the same gate) and sends the file.
function downloadBar(list: HTMLElement, downloads: NonNullable<PageModel["downloads"]>): HTMLElement {
  const split = (name: string): string[] => (list.getAttribute(name) ?? "").split(",").map((part) => part.trim()).filter(Boolean);
  const bar = document.createElement("div");
  bar.className = "bpm-downloads";
  const problem = textElement("span", "", "form-error");
  problem.hidden = true;
  for (const format of downloads.formats) {
    const button = textElement("button", t("pageView.download", { format }), "btn-link");
    button.type = "button";
    button.addEventListener("click", async () => {
      problem.hidden = true;
      button.disabled = true;
      try {
        await downloads.run(list.getAttribute("command") ?? "", split("columns"), split("labels"), format);
      } catch (error) {
        problem.textContent = error instanceof Error ? error.message : String(error);
        problem.hidden = false;
      } finally {
        button.disabled = false;
      }
    });
    bar.append(button);
  }
  bar.append(problem);
  return bar;
}
