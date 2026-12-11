// The contract between a process page and a custom field component (SDK 1.1, README decision 7).
// A component is a standard Web Component written by the process team:
//   App.Processes/<Process>/Components/<element-name>.js   (served at /processes/components/<name>.js)
// and used by a page item: { "type": "field", "field": "<field-guid>", "component": "<element-name>" }.
//
// Rules (so product updates never break it - the contract only grows):
//   - The module defines the element: customElements.define("<element-name>", class ... ).
//   - The page sets `field` first, then `editable`, then `value`.
//   - `value` get: what to send (JSON-able: string, number, boolean, null, or rows for a table);
//     `value` set: the stored value (dates are "yyyy-MM-dd").
//   - When the value changes, dispatch: new Event("change", { bubbles: true }).
//   - It only draws and edits one field's value. It decides nothing (validation, visibility and
//     computed values are the process's C# code) and calls no API itself.
//   - If it fails to load, the field falls back to the standard input; other fields are not affected.
//   - SDK 1.17: a page names it on any field with component="<element-name>" on the <bpm-field>, a Table field too (it
//     gets the table's columns; its value is the rows, each { "<column fieldId>": value }).
//   - SDK 1.17: to offer the process code's choices for a field or a table column ([Lookup] on it: hasLookup), dispatch
//     new CustomEvent("bpm-lookup", { bubbles: true, detail: { fieldId: "<field or column id>", query: "<typed>",
//     show(items) {…} } }): the page asks the process code and calls show with [{ value, text, detail, fills }] -
//     fills by field or column Id (put a row's into that row; the page fills the form's own fields when the component
//     dispatches new CustomEvent("bpm-fill", { bubbles: true, detail: { fills } })).
//   - 2026-12-04 (no SDK change): a Table field's column may be a Dropdown column, dataType "Reference": each row's cell is
//     the chosen record { "id": "<guid>", "text": "<what it reads as>" } (or nothing), in `value` and in what is sent; its
//     choices' `value` and a fill into it are such records too. Send one only as a choice or a fill gave it: text alone is
//     refused by the backend ("must be chosen from the list"). Components written before get no such column unless the
//     process's design adds one.
//   - SDK 1.18: a Table field whose rows are written to a table (its row class has [RowId]) gives each row its Id,
//     { "id": "<guid>", "<column fieldId>": value, ... } - "id" is never a column's key. To keep a row the same row from step
//     to step, keep its "id" on it and send it back with it (also when rows are reordered, edited or others removed); a row
//     the component adds has none, and never copy one to another row (a copy is a new row). A row sent without its "id" is a
//     new row: its table row is taken out and a new one added - so a component that drops "id" still works, but every row it
//     sends is new. An "id" the process's grid never had is replaced by the backend.

export interface BpmFieldInfo {
  fieldId: string;
  label: string;
  /** Text, Number, Decimal, Date, Bool or Table. */
  dataType: string;
  /** ReadOnly, Editable or Required (a field hidden on the step never reaches the page). */
  mode: string;
  /** The process code sets its value; show it read-only. */
  isComputed: boolean;
  /** SDK 1.17, a Table field only: its columns in order. */
  columns?: BpmColumnInfo[];
}

/** A Table field's column (SDK 1.17). */
export interface BpmColumnInfo {
  fieldId: string;
  label: string;
  /** Text, Number, Decimal, Date, DateTime, Bool or Reference (a Dropdown column: its cells are { id, text }). */
  dataType: string;
  /** The process code lists its choices per row (ask with "bpm-lookup" and this column's fieldId). */
  hasLookup: boolean;
  /** The process code sets it in every row: show it read-only (what is sent for it is ignored). */
  isComputed: boolean;
}

export interface BpmFieldComponent extends HTMLElement {
  field: BpmFieldInfo;
  editable: boolean;
  value: unknown;
}
