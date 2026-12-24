// How a process page reads what its process code sends (SDK 1.17): a state in a list cell, a row that opens onto a table
// of its own, the address of a button that starts another process, a chosen record. Pure - no DOM, nothing at load - so the pages'
// components draw with it and FrontEnd/tests checks it. Deciding stays the backend's: this only reads shapes.
import type { DataListActionDto } from "./api/types.js";
import { locale, t } from "./i18n.js";

/** A chosen record (the SDK's Reference): a Dropdown's value - a field's, or a grid's Dropdown column's cell (2026-12-04). */
export interface Reference {
  id: string;
  text: string;
}

/** A chosen record as the backend sends it ({ id, text }); anything else - text typed or pasted, a number - is no choice (null). */
export function referenceOf(value: unknown): Reference | null {
  if (typeof value !== "object" || value === null || Array.isArray(value)) return null;
  const record = value as Record<string, unknown>;
  return typeof record["id"] === "string" ? { id: record["id"], text: typeof record["text"] === "string" ? record["text"] : "" } : null;
}

/** A state in a list cell (the SDK's CellState): its word, its tone, an optional second line. */
export interface CellState {
  text: string;
  tone: string;
  detail: string | null;
}

/**
 * The tones a state may have (the SDK's StateTone, DESIGN.md's states) and the product's pill each is drawn as
 * (<bpm-status data-status>): its colour is that pill's, in components.css. "draft" (a quote) is the one tone no
 * process status had.
 */
const TONES: Readonly<Record<string, string>> = {
  draft: "draft",
  waiting: "pending",
  open: "running",
  part: "running",
  done: "completed",
  stopped: "cancelled",
  problem: "overdue",
  warning: "pending",
};

/** The pill a tone is drawn as (an unknown tone: the plain pill, slate). */
export function toneStatus(tone: string | null | undefined): string {
  return TONES[(tone ?? "").toLowerCase()] ?? "";
}

/** A cell value that is a state ({ text, tone, detail }), or null: any other value is drawn as before. */
export function cellState(value: unknown): CellState | null {
  if (typeof value !== "object" || value === null || Array.isArray(value)) return null;
  const record = value as Record<string, unknown>;
  if (typeof record["text"] !== "string" || typeof record["tone"] !== "string") return null;
  const detail = record["detail"];
  return { text: record["text"], tone: record["tone"], detail: typeof detail === "string" && detail !== "" ? detail : null };
}

/**
 * The rows under a list row when they are another kind of thing (a warehouse's counts under the warehouse): the command
 * answers { columns, labels, rows, empty } instead of rows - its own columns (row properties), their headings, and the
 * words when there is none. Null: plain rows (or nothing), drawn as before.
 */
export interface TreeTable {
  columns: string[];
  labels: string[];
  rows: Record<string, unknown>[];
  empty: string | null;
}

export function treeTable(answer: unknown): TreeTable | null {
  if (typeof answer !== "object" || answer === null || Array.isArray(answer)) return null;
  const record = answer as Record<string, unknown>;
  const columns = record["columns"];
  const rows = record["rows"];
  if (!Array.isArray(columns) || !Array.isArray(rows)) return null;
  const labels = Array.isArray(record["labels"]) ? record["labels"] : [];
  const empty = record["empty"];
  return {
    columns: columns.map(String),
    labels: labels.map(String),
    rows: rows.filter((r): r is Record<string, unknown> => typeof r === "object" && r !== null),
    empty: typeof empty === "string" && empty !== "" ? empty : null,
  };
}

/**
 * The address of a button that starts another process with its form filled (a list row's [RowAction], a page's
 * [StartButton]): task.html?template=<process>&fill=<json>&back=1. read gives a fill's value by its From - a row's
 * property, or the Id of this page's field; an empty one is left out. A table's column fills one row. back=1: a form
 * that ends at its start goes back to the page the button was on (task.ts).
 */
export function startHref(action: DataListActionDto, read: (from: string) => unknown): string {
  const fill: Record<string, unknown> = {};
  for (const f of action.fills ?? []) {
    const value = read(f.from ?? "");
    if (value === null || value === undefined) continue;
    if (f.columnId) {
      const rows = (fill[f.fieldId ?? ""] as Record<string, unknown>[] | undefined) ?? [{}];
      rows[0]![f.columnId] = value;
      fill[f.fieldId ?? ""] = rows;
    } else {
      fill[f.fieldId ?? ""] = value;
    }
  }
  const query = new URLSearchParams({ template: action.processId ?? "", fill: JSON.stringify(fill), back: "1" });
  return `task.html?${query}`;
}

/** The sentence a list shows in its place when its command failed (the command's own message). */
export function listFailure(message: string): string {
  const reason = message.trim();
  return t("pageData.listFailed", { reason: `${reason}${/[.!?]$/.test(reason) ? "" : "."}` });
}

const numberFormat = new Intl.NumberFormat(locale(), { maximumFractionDigits: 4 });

/** A number as lists show it: thousands with a comma, a point, up to four decimals ("5,200", "1,622.4"). */
export function numberText(value: number): string {
  return numberFormat.format(value);
}
