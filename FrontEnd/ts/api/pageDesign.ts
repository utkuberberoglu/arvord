import { del, get, post, put } from "./http.js";
import type {
  AddButtonRequest,
  AddListRequest,
  AddInputRequest,
  ButtonChoicesDto,
  AddPickerRequest,
  AddTableRequest,
  EditTableRequest,
  FieldCodeDto,
  FieldModeChange,
  ListSettingsDto,
  PageDesignDto,
  SaveFieldRequest,
  TableEditDto,
  WriteGridRequest,
  WriteToRequest,
  WriteValueRequest,
} from "./types.js";

// The page designer. `step` is the page being edited (null: the process's default page); every
// change answers with that page. Fields and step modes are saved at once; the page's HTML on Save.

type PageDesign = Promise<PageDesignDto>;
const BASE = "PageDesign";

function query(step: string | null): string {
  return step ? `?step=${encodeURIComponent(step)}` : "";
}

export function getPageDesign(templateId: string, step: string | null): PageDesign {
  return get<PageDesignDto>(`${BASE}/${templateId}${query(step)}`);
}

export function addField(templateId: string, step: string | null, body: SaveFieldRequest): PageDesign {
  return post<PageDesignDto>(`${BASE}/${templateId}/Fields${query(step)}`, body);
}

export function updateField(fieldId: string, step: string | null, body: SaveFieldRequest): PageDesign {
  return put<PageDesignDto>(`${BASE}/Fields/${fieldId}${query(step)}`, body);
}

export function deleteField(fieldId: string, step: string | null): PageDesign {
  return del<PageDesignDto>(`${BASE}/Fields/${fieldId}${query(step)}`);
}

/** How the step `modeStep` shows the given fields (mode null: hidden there). */
/** How steps show fields: any steps and fields at once (mode null: hidden there). */
export function setModes(templateId: string, step: string | null, changes: FieldModeChange[]): PageDesign {
  return put<PageDesignDto>(`${BASE}/${templateId}/Modes${query(step)}`, { changes });
}

/** Writes the page's page.html (a step without its own page gets one). */
export function savePage(templateId: string, step: string | null, html: string, css: string | null = null): PageDesign {
  return put<PageDesignDto>(`${BASE}/${templateId}/Page${query(step)}`, { html, css });
}

/** The step goes back to the default page. */
export function deletePage(templateId: string, step: string): PageDesign {
  return del<PageDesignDto>(`${BASE}/${templateId}/Page${query(step)}`);
}

/** The files of a page folder that can be opened in an editor. */
export type PageFile = "page.html" | "page.css" | "page.js";

/** Development only: opens one of the page's files in an editor on this machine (one of design.editors); a missing one is written first. */
export function openPage(templateId: string, step: string | null, editor: string, file: PageFile): Promise<void> {
  return post<void>(`${BASE}/${templateId}/Page/Open${query(step)}`, { editor, file });
}

/** The pieces of a process's code (ProcessCodeItemDto.Kind). */
export type CodeKind = "FormData" | "Process" | "Command" | "Lookup" | "FieldDefault";

/** Development only: a record-picking field's read-only value code ([FieldDefault], FirstOrDefault). */
export function addFieldDefault(fieldId: string, step: string | null): PageDesign {
  return post<PageDesignDto>(`${BASE}/Fields/${fieldId}/DefaultCode${query(step)}`, {});
}

/** Development only: a table dropped as "pick one record" - a Reference field (+ the fields it fills) and its [Lookup] code. */
export function addPicker(templateId: string, step: string | null, body: AddPickerRequest): PageDesign {
  return post<PageDesignDto>(`${BASE}/${templateId}/Pickers${query(step)}`, body);
}

/**
 * Development only: a grid's Dropdown column (2026-12-04) - a record chosen in each row, its Id kept - and its [Lookup] code,
 * Fields/<Grid><Column>.cs (no fills, no write).
 */
export function addColumnPicker(gridId: string, step: string | null, body: AddPickerRequest): PageDesign {
  return post<PageDesignDto>(`${BASE}/Fields/${gridId}/Pickers${query(step)}`, body);
}

/**
 * Development only: an existing field written to a column of one of the process's tables - this process's row, in the
 * Post-work of the steps given (`steps`; Saves/<Table>Record.cs opens and saves it). A step left out loses its line.
 */
export function writeField(fieldId: string, step: string | null, body: WriteToRequest): PageDesign {
  return post<PageDesignDto>(`${BASE}/Fields/${fieldId}/Write${query(step)}`, body);
}

/**
 * Development only (SDK 1.18): a grid's rows written to one of the process's tables - one table row per grid row, its Id the grid
 * row's - each grid column into the table column given (`columns`), in the Post-work of the steps given (Saves/<Table>Rows.cs opens,
 * saves and takes out the rows). A step left out loses its loop, a column left out its lines.
 */
export function writeGrid(gridId: string, step: string | null, body: WriteGridRequest): PageDesign {
  return post<PageDesignDto>(`${BASE}/Fields/${gridId}/Rows${query(step)}`, body);
}

/**
 * Development only: a ready value - the person who started (`Initiator`) or now (`Now`) - written into a column of this
 * process's row of the table, in the Post-work of the steps given, without any field (2026-12-01). The steps it is written on
 * become these; none takes it off the column.
 */
export function writeValue(templateId: string, step: string | null, table: string, body: WriteValueRequest): PageDesign {
  return post<PageDesignDto>(`${BASE}/${templateId}/Tables/${encodeURIComponent(table)}/Values${query(step)}`, body);
}

/** An input dropped on the page: its field; with Read, its value comes from a table or a person (code written once). */
export function addInput(templateId: string, step: string | null, body: AddInputRequest): PageDesign {
  return post<PageDesignDto>(`${BASE}/${templateId}/Inputs${query(step)}`, body);
}

/** Development only: a table dropped as a list - its [Command] code; the page places <bpm-list>. */
export function addList(templateId: string, step: string | null, body: AddListRequest): PageDesign {
  return post<PageDesignDto>(`${BASE}/${templateId}/Lists${query(step)}`, body);
}

/** Development only (2026-12-06): "Edit list…" - what the list's command shows now (refused when its code was changed by hand). */
export function getListSettings(templateId: string, command: string): Promise<ListSettingsDto> {
  return get<ListSettingsDto>(`${BASE}/${templateId}/Lists/${encodeURIComponent(command)}`);
}

/**
 * Development only (2026-12-06): "Add New / Edit / Delete…" - a process that adds, changes and removes from use the list's records,
 * with the list's "Edit" and the page's "New …" buttons (name: the process's; empty, "<Table> record").
 */
export function makeRecordProcess(templateId: string, step: string | null, command: string, name: string): PageDesign {
  return post<PageDesignDto>(`${BASE}/${templateId}/Lists/${encodeURIComponent(command)}/RecordProcess${query(step)}`, { name });
}

/** Development only: "Edit list…" - the list's command written again with the columns, order and filter given. */
export function editList(templateId: string, step: string | null, command: string, body: AddListRequest): PageDesign {
  return put<PageDesignDto>(`${BASE}/${templateId}/Lists/${encodeURIComponent(command)}${query(step)}`, body);
}

/**
 * Development only (2026-12-05): what a button may start - the processes the caller may design whose code runs, with the fields their
 * start form can be filled in - and, `command` given (a list's), the table its rows come from.
 */
export function getButtonChoices(templateId: string, command: string | null): Promise<ButtonChoicesDto> {
  return get<ButtonChoicesDto>(`${BASE}/${templateId}/Buttons${command ? `?command=${encodeURIComponent(command)}` : ""}`);
}

/** Development only: "Add a row button…" - [RowAction] on the list's command, the started form filled from the row. */
export function addRowButton(templateId: string, step: string | null, command: string, body: AddButtonRequest): PageDesign {
  return post<PageDesignDto>(`${BASE}/${templateId}/Lists/${encodeURIComponent(command)}/Buttons${query(step)}`, body);
}

/** Development only: "Add a start button…" - [StartButton] on the process class, the started form filled from this page's fields. */
export function addStartButton(templateId: string, step: string | null, body: AddButtonRequest): PageDesign {
  return post<PageDesignDto>(`${BASE}/${templateId}/StartButtons${query(step)}`, body);
}

/** Development only: a button taken out by its label - a list's row button (`command`) or, command null, a start button. */
export function removeButton(templateId: string, step: string | null, command: string | null, label: string): PageDesign {
  const where = command === null ? "StartButtons" : `Lists/${encodeURIComponent(command)}/Buttons`;
  const params = new URLSearchParams({ label });
  if (step) params.set("step", step);
  return del<PageDesignDto>(`${BASE}/${templateId}/${where}?${params}`);
}

/** Development only: a new table of the process - its [DataModel] class, written once and opened in the editor. */
export function addTable(templateId: string, step: string | null, body: AddTableRequest): PageDesign {
  return post<PageDesignDto>(`${BASE}/${templateId}/Tables${query(step)}`, body);
}

/**
 * Development only: what "Edit table…" would do with a table of the process (2026-12-02) - a sentence per change, the values it
 * would delete (confirmed first), the other lines of code that use a renamed or removed column, the files it writes. Nothing is
 * written.
 */
export function checkTableEdit(templateId: string, table: string, body: EditTableRequest): Promise<TableEditDto> {
  return post<TableEditDto>(`${BASE}/${templateId}/Tables/${encodeURIComponent(table)}/Edit/Check`, body);
}

/**
 * Development only: "Edit table…" - the table's columns added, renamed, changed and removed: its class, the lines the designer
 * wrote that use them and a migration (one file per database) that changes the table on every database. `confirmed`: what it
 * deletes was shown and accepted.
 */
export function editTable(templateId: string, step: string | null, table: string, body: EditTableRequest): PageDesign {
  return post<PageDesignDto>(`${BASE}/${templateId}/Tables/${encodeURIComponent(table)}/Edit${query(step)}`, body);
}

/** Development only: where a field shows up in the process's files ("Go to code"). */
export function getFieldCode(fieldId: string, step: string | null): Promise<FieldCodeDto[]> {
  return get<FieldCodeDto[]>(`${BASE}/Fields/${fieldId}/Code${query(step)}`);
}

/** Development only: opens a file of the process code at a line, in the editor. */
export function openCodeAt(templateId: string, editor: string, path: string, line: number | null): Promise<void> {
  return post<void>(`${BASE}/${templateId}/Code/Open`, { editor, path, line });
}

/** Development only: opens the form / process class (written first if missing) or a command by name. */
export function openCode(templateId: string, editor: string, kind: CodeKind, name: string | null): Promise<void> {
  return post<void>(`${BASE}/${templateId}/Code/Open`, { editor, kind, name });
}
