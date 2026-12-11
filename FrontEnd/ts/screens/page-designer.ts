import {
  addColumnPicker,
  addField,
  addInput,
  addFieldDefault,
  addList,
  addPicker,
  addRowButton,
  addStartButton,
  addTable,
  checkTableEdit,
  deleteField,
  editTable,
  deletePage,
  editList,
  getButtonChoices,
  getFieldCode,
  getListSettings,
  makeRecordProcess,
  getPageDesign,
  openCode,
  openCodeAt,
  openPage,
  removeButton,
  savePage,
  setModes,
  updateField,
  writeField,
  writeGrid,
  writeValue,
  type CodeKind,
  type PageFile,
} from "../api/pageDesign.js";
import type {
  ButtonChoicesDto,
  DataColumnDto,
  DataTableDto,
  EditColumnRequest,
  FieldCodeDto,
  InstanceFlowDto,
  ListSettingsDto,
  WriteToRequest,
  PageButtonDto,
  PageDesignDto,
  PageDesignFieldDto,
  PageDesignStepDto,
  PageFieldDto,
  ProcessCodeItemDto,
  ProcessTableDto,
  TableEditDto,
} from "../api/types.js";
import type { SaveVersion, VersionSaved } from "../components/save-version.js";
import { designState, element, errorText, hideError, showError, textElement } from "../dom.js";
import { locale, t, translate, type TextKey } from "../i18n.js";
import { drawWithoutRows, makeTabs, pruneEmpty, type PageModel, type PageView } from "../components/page-view.js";
import type { FormField } from "../components/form-field.js";
import type { FlowDiagram } from "../components/flow-diagram.js";
import {
  ALIGNS,
  PALETTE,
  PageStyles,
  SCALES,
  SHADOWS,
  SIDES,
  amountOf,
  newStyleId,
  scaled,
  sideKeys,
  type SidePrefix,
  type Choice,
  type StyleKey,
} from "./page-style.js";

// The page designer. The page is its folder's page.html; the designer edits that HTML itself as a
// draft (a parsed, inert DOM) and writes it back with one request on "Save page". It knows only the
// standard structure - sections (<section data-bpm-section>, a .bpm-section-title and a .bpm-grid),
// fields (<bpm-field name="Code">), text (p.bpm-text) and dividers (hr.bpm-divider) - and moves
// those nodes; any other HTML written in an editor is shown as it is and kept as it is. The canvas
// draws the page as people get it (WYSIWYG, 2026-12-02: the real <bpm-field>s, the page's grid and
// page.css), with the designer's marks over it. The
// same file (and the page's page.css / page.js) opens in Visual Studio / VS Code. Fields and how
// each step shows them are saved at once (their own requests). The tabs above the page choose the
// scope: All steps (the page every step shares; right click sets a mode on every step) or one step (the
// page as that step shows it; hidden items faded, what differs from the step's default marked amber).
// Right-click a field or a section header: how the step shows it (layer 1 of page visibility; the
// backend never sends a hidden field to the browser); a piece (heading, note...) can be hidden on a
// step too (data-bpm-hide). A layout change on a step that shares the page asks first: for every
// step, or a copy of the page for this step only. The process's C# code opens in the same editor: the form and process
// classes from the toolbar's Open file menu, with the page's files; the named commands from the Code panel; a field's code is made from
// its label once and never changes. The Data panel lists the product's tables: one dropped on the page
// becomes a record-picking field (+ the fields it fills) or a <bpm-list>; the backend writes the C#
// (once) and the fields, the designer places them where the table was dropped. No rule logic here:
// the backend validates and saves. Every element can be selected: its settings (content, text, box,
// layout) show on the right; styles go into the designer's own block of page.css (page-style.ts) and
// show on the canvas at once. Preview draws the page with <bpm-page> itself, as people on the chosen
// step get it (what the step hides left out, no designer's marks).

type NewPiece = "section" | "tabs" | "row" | "heading" | "text" | "note" | "image" | "link" | "spacer" | "divider";
type Drag =
  | { kind: "field"; name: string }
  | { kind: "new"; type: NewPiece }
  | { kind: "node"; node: Element }
  | { kind: "data"; mode: "pick" | "list" }
  | { kind: "input"; type: string }
  | { kind: "person"; who: string };
type Place = (made: Element[]) => void;

interface MenuEntry {
  label: string;
  run: () => void;
  /** A line above it: the next group of the menu. */
  divider?: boolean;
  /** Shown on hover (a file's path). */
  title?: string;
}

const MODE_LABELS: Record<string, TextKey> = {
  Hidden: "pageDesigner.modeHidden", ReadOnly: "pageDesigner.modeReadOnly", Editable: "pageDesigner.modeEditable", Required: "common.required",
  Shown: "pageDesigner.modeShown",
};

// A mode in the screens' words ("Read-only"); a mode the list does not know shows as otherwise (itself, unless given).
function modeLabel(mode: string, otherwise = mode): string {
  const key = MODE_LABELS[mode];
  return key === undefined ? otherwise : t(key);
}
const EDITOR_KEY = "bpm.designer.editor";
const FILES: { file: PageFile; label: string }[] = [
  { file: "page.html", label: "HTML" },
  { file: "page.css", label: "CSS" },
  { file: "page.js", label: "JS" },
];
const CODE_FILES: { kind: CodeKind; label: TextKey }[] = [
  { kind: "FormData", label: "pageDesigner.formData" },
  { kind: "Process", label: "pageDesigner.processClass" },
];

let templateId = "";
let scope: string | null = null; // the tab: null = All steps (the shared page), else a step's id
let layoutTarget: "shared" | "own" | null = null; // a step sharing the page: where its layout changes go (asked once)
let showHidden = true; // on a step, its hidden items shown faded (or left out)
let pickerOpen = false; // the step picker (the process's flow) is open above the page
let design: PageDesignDto | null = null;
const draft = document.createElement("template"); // the page.html being edited (inert: nothing runs or upgrades)
let dirty = false;
let drag: Drag | null = null;
let selectedNode: Element | null = null; // the selected element of the draft (null: the page itself)
let styles = new PageStyles(null); // page.css as the designer edits it (its own block; the rest kept)
let previewing = false;
let editor = ""; // the editor files open in: chosen in the toolbar's "Open file ▾", remembered for the next visit
let menuReturn: HTMLElement | null = null; // what had the focus when the menu opened: Escape gives it back
// After a field was deleted: the lines of process code that still name it (PageDesignDto.codeToFix) - its C# lines shown
// until the code runs again, a page's (page.js, the author's page.css) until another field is deleted. After a field was
// taken off a step's Post-work (kind "unbound"): the lines
// of it changed by hand there, shown until the next field is deleted or written. After "Edit table…" (kind "edited", label
// the table): the lines that still use a column it renamed or removed, shown until the code runs again.
let codeToFix: { label: string; lines: string[]; kind: "deleted" | "unbound" | "edited" } | null = null;

export async function renderPageDesigner(): Promise<void> {
  const params = new URLSearchParams(location.search);
  templateId = params.get("id") ?? "";
  // The page designer always opens on All steps (the shared page); a step is chosen with "Select step".
  scope = null;
  if (!templateId) {
    showError(new Error(t("designer.noProcess")));
    return;
  }
  wire();
  try {
    render(await getPageDesign(templateId, scope), true);
  } catch (error) {
    showError(error);
  }
}

// ---- Drawing -------------------------------------------------------------------------------

// fresh: take the server's HTML (after load / save / page switch); otherwise keep an unsaved draft.
// Either way every field ends up on the page: one not placed yet goes to the end (as the backend
// shows it at run time), so saving writes it into the file. That is the designer showing what runs
// anyway, not a change: only a field the person just made marks the page unsaved (placeMissingFields).
// made: this is the answer to the person making a field (New field, the Add box, a Dropdown).
function render(next: PageDesignDto, fresh: boolean, made = false): void {
  // The fields known before that answer: one it has that is not among them is the person's new field.
  const known = made ? new Set(topFields().map((f) => f.id ?? "")) : null;
  document.querySelector("bpm-code-state")!.show(next.processId ?? "", next.pendingCode, next.codeErrors);
  design = next;
  if (fresh || !dirty) {
    draft.innerHTML = next.html ?? "";
    styles = new PageStyles(next.css);
    dirty = false;
    // A page always opens with a section to drop things into (it can be removed like any other).
    if (![...draft.content.children].some((c) => isSection(c) || isTabs(c))) draft.content.prepend(newSection());
  }
  placeMissingFields(known);
  // A step no longer in the design falls back to All steps.
  if (scope !== null && !pageSteps().some((s) => s.stepId === scope)) scope = null;

  document.title = t("title.pageOf", { name: next.processName ?? "" });
  element("process-name").textContent = next.processName ?? "";
  element("process-name").title = next.processName ?? ""; // a long name is cut ("…"): the whole name on hover
  const state = designState(next.state);
  element("process-state").textContent = state.text;
  element("process-state").title = state.hint;
  element("process-state").className = `design-state is-${state.tone}`;
  // The Flow tab selects the step whose page this is.
  if (scope) element("design-tabs").setAttribute("step", scope);
  else element("design-tabs").removeAttribute("step");
  element("dev-only").hidden = Boolean(next.canWrite);

  renderFiles();
  renderData();
  renderCode();
  renderPalette();
  renderScope();
  renderCanvas();
  renderSaveButton();
  renderInspector();
  renderPreview();
}

// ---- Scope: All steps, or one step ------------------------------------------------------------

/** The steps, in flow order: each shows a page (the start and every task). */
function pageSteps(): PageDesignStepDto[] {
  return design?.steps ?? [];
}

/** The step tab chosen (undefined: All steps). */
function currentStep(): PageDesignStepDto | undefined {
  return scope === null ? undefined : pageSteps().find((s) => s.stepId === scope);
}

function stepName(stepId: string | null | undefined): string {
  return (design?.steps ?? []).find((s) => s.stepId === stepId)?.name ?? "";
}

// What differs on a step from its default: its changed fields (the backend says which) and the
// pieces hidden on it - counted from the draft only when the draft is that step's page.
function changesOn(step: PageDesignStepDto): number {
  const sameDraft = step.stepId === scope || (!step.hasOwnPage && (scope === null || !design?.isOwnPage));
  const pieces = sameDraft ? [...draft.content.querySelectorAll("[data-bpm-hide]")].filter((n) => hiddenOn(n).includes(step.stepId ?? "")).length : 0;
  return (step.changedFields ?? []).length + pieces;
}

// "All steps" / "Select step", the step picker and the strip under them: which scope the page is
// edited for, and where changes go.
function renderScope(): void {
  const step = currentStep();
  element("scope-all").setAttribute("aria-pressed", String(step === undefined));
  const pick = element<HTMLButtonElement>("scope-pick");
  pick.setAttribute("aria-pressed", String(step !== undefined));
  pick.setAttribute("aria-expanded", String(pickerOpen));
  pick.replaceChildren(textElement("span", step === undefined ? t("pageDesigner.selectStep") : (step.name ?? ""), "scope-choice-label"));
  if (step !== undefined) pick.append(...stepMarks(step));
  pick.append(textElement("span", pickerOpen ? "▴" : "▾", "scope-choice-caret"));
  pick.title = step === undefined ? t("pageDesigner.selectStepHint") : t("pageDesigner.stepPageHint", { step: step.name ?? "" });
  renderPicker();
  element("stage").classList.toggle("is-step", step !== undefined);
  element("canvas").classList.toggle("hide-hidden", step !== undefined && !showHidden);
  // One line: the message is cut with "…" when the step's name is long (whole text on hover).
  const message = (strong: string, rest: string): HTMLElement => {
    const text = textElement("span", "", "scope-text");
    text.append(textElement("strong", strong), rest);
    text.title = `${strong}${rest}`;
    return text;
  };
  // All steps needs no strip (the frame says it); a step says where its changes go.
  const note = element("scope-note");
  note.hidden = step === undefined;
  if (step === undefined) return;
  const layout = design?.isOwnPage
    ? t("pageDesigner.ownLayout")
    : layoutTarget === "own"
      ? t("pageDesigner.layoutBecomesOwn")
      : layoutTarget === "shared"
        ? t("pageDesigner.layoutGoesShared")
        : t("pageDesigner.layoutShared");
  const parts: Node[] = [message(t("pageDesigner.editingOnly", { step: step.name ?? "" }), ` — ${t("pageDesigner.visibilityHere")} ${layout}`)];
  if (design?.isOwnPage && design.canWrite) {
    parts.push(linkButton(t("pageDesigner.useSharedAgain"), () => void run(() => deletePage(templateId, scope!), t("pageDesigner.usesSharedAgain", { step: step.name ?? "" }), true)));
  }
  const toggle = document.createElement("label");
  toggle.className = "scope-toggle";
  const box = document.createElement("input");
  box.type = "checkbox";
  box.checked = showHidden;
  box.addEventListener("change", () => {
    showHidden = box.checked;
    element("canvas").classList.toggle("hide-hidden", !showHidden);
  });
  toggle.append(box, ` ${t("pageDesigner.showHidden")}`);
  parts.push(toggle);
  note.replaceChildren(...parts);
}

// A step's marks: "•N" - N things changed for it only, "◆" - it has its own layout.
function stepMarks(step: PageDesignStepDto): HTMLElement[] {
  const marks: HTMLElement[] = [];
  const changes = changesOn(step);
  if (changes > 0) {
    const mark = textElement("span", `•${changes}`, "scope-mark");
    mark.title = t("pageDesigner.changedOnly", { count: changes, step: step.name ?? "" });
    marks.push(mark);
  }
  if (step.hasOwnPage) {
    const mark = textElement("span", "◆", "scope-mark");
    mark.title = t("pageDesigner.hasOwnLayout", { step: step.name ?? "" });
    marks.push(mark);
  }
  return marks;
}

// The step picker: the process's flow (as in the flow designer); a click on a step chooses it. Its
// hint names the steps that have changes of their own, so they are found without opening each one.
function renderPicker(): void {
  const picker = element("step-picker");
  picker.hidden = !pickerOpen;
  if (!pickerOpen) return;
  const changed = pageSteps().filter((s) => changesOn(s) > 0 || s.hasOwnPage);
  const hint = element("step-picker-hint");
  hint.replaceChildren(t("pageDesigner.pickerHint"));
  if (changed.length > 0) {
    hint.append(
      ` ${t("pageDesigner.changedThemselves")} `,
      ...changed.flatMap((s, i) => [i > 0 ? ", " : "", textElement("strong", s.name ?? ""), " ", ...stepMarks(s)]),
    );
  }
  const flow = element<FlowDiagram>("step-flow");
  flow.data = { nodes: design?.flowNodes ?? [], edges: design?.flowEdges ?? [] } as InstanceFlowDto;
  flow.selected = scope;
}

function linkButton(label: string, act: () => void): HTMLButtonElement {
  const button = textElement("button", label, "btn-link");
  button.type = "button";
  button.addEventListener("click", act);
  return button;
}

// Another scope: the page as that step shows it (or the shared page). Unsaved changes are saved or
// dropped first - the page asks which.
function chooseScope(next: string | null): void {
  if (next === scope) return;
  if (dirty) {
    askUnsaved(next === null ? t("pageDesigner.allSteps") : `"${stepName(next)}"`, () => chooseScope(next));
    return;
  }
  scope = next;
  layoutTarget = null;
  pickerOpen = false;
  history.replaceState(null, "", `?id=${encodeURIComponent(templateId)}${scope ? `&step=${encodeURIComponent(scope)}` : ""}`);
  void run(() => getPageDesign(templateId, scope), "", true);
}

// Save and switch / Discard and switch / Cancel; then (unless cancelled) the switch is made.
function askUnsaved(where: string, then: () => void): void {
  const dialog = element<HTMLDialogElement>("unsaved-dialog");
  dialog.querySelector("[data-text]")!.textContent = t("pageDesigner.unsavedText", { where });
  for (const button of dialog.querySelectorAll<HTMLButtonElement>("[data-choice]")) {
    button.onclick = async () => {
      dialog.close();
      if (button.dataset["choice"] === "save") {
        await run(writePage, t("pageDesigner.pageSaved"), true);
        if (!dirty) then();
      } else if (button.dataset["choice"] === "discard") {
        dirty = false;
        then();
      } else renderScope();
    };
  }
  dialog.showModal();
}

/** The page the layout is written to: the step's own page, or the shared page (null). */
function layoutStep(): string | null {
  return scope !== null && (design?.isOwnPage || layoutTarget === "own") ? scope : null;
}

// A step sharing the page, nothing chosen yet: a layout change asks where it goes.
function needsLayoutChoice(): boolean {
  return scope !== null && Boolean(design?.canWrite) && !design?.isOwnPage && layoutTarget === null;
}

// "All steps" or "Only this step"; then the change is made. Cancel: nothing changes.
function askLayout(then: () => void): void {
  const dialog = element<HTMLDialogElement>("layout-dialog");
  const name = currentStep()?.name ?? "";
  dialog.querySelector("[data-text]")!.textContent = t("pageDesigner.layoutText", { step: name });
  dialog.querySelector("[data-own-title]")!.textContent = t("pageDesigner.onlyStep", { step: name });
  for (const button of dialog.querySelectorAll<HTMLButtonElement>("[data-choice]")) {
    button.onclick = () => {
      layoutTarget = button.dataset["choice"] === "own" ? "own" : "shared";
      dialog.close();
      renderScope();
      then();
    };
  }
  dialog.querySelector<HTMLButtonElement>("[data-close]")!.onclick = () => dialog.close();
  dialog.onclose = () => {
    if (layoutTarget !== null) return;
    renderCanvas(); // typed text that was not applied goes back
    renderInspector();
  };
  dialog.showModal();
}

// Writes the draft where its layout belongs; after writing the shared page the chosen step is shown again.
async function writePage(): Promise<PageDesignDto> {
  const target = layoutStep();
  const saved = await savePage(templateId, target, html(), styles.toString());
  return target === scope ? saved : getPageDesign(templateId, scope);
}

// ---- Pieces hidden on steps (data-bpm-hide="<step id>,…") ---------------------------------------

// The section as the chosen step gets it (its hidden fields and pieces out), asked to <bpm-page>'s rule.
function showsNothing(section: Element): boolean {
  const copy = section.cloneNode(true) as Element;
  forStep(copy);
  const holder = draft.content.ownerDocument.createElement("div");
  holder.append(copy);
  pruneEmpty(holder);
  return holder.childElementCount === 0;
}

// What the backend takes out for the chosen step: hidden (or unknown) fields; hidden pieces marked.
function forStep(root: ParentNode): void {
  for (const control of root.querySelectorAll("bpm-field")) {
    const field = fieldNamed(control.getAttribute("name"));
    if (field === undefined || (scope !== null && modeOf(field.id ?? "") === "Hidden")) control.remove();
  }
  for (const piece of root.querySelectorAll("[data-bpm-hide]")) {
    if (scope !== null && hiddenOn(piece).includes(scope)) piece.remove();
    else piece.removeAttribute("data-bpm-hide");
  }
}

function hiddenOn(node: Element): string[] {
  return (node.getAttribute("data-bpm-hide") ?? "").split(",").map((s) => s.trim()).filter(Boolean);
}

function setHiddenOn(node: Element, stepIds: string[], hidden: boolean): void {
  const list = hiddenOn(node).filter((s) => !stepIds.includes(s));
  if (hidden) list.push(...stepIds);
  if (list.length > 0) node.setAttribute("data-bpm-hide", list.join(","));
  else node.removeAttribute("data-bpm-hide");
}

// A piece can be hidden on a step; a field is hidden by its mode, a section when all its fields
// are, and anything holding a field is not hidden by the page (the field's data would still come).
function canHide(node: Element): boolean {
  return !node.matches("bpm-field") && !isSection(node) && !isTabs(node) && node.querySelector("bpm-field") === null;
}

// A piece's visibility marks on its box, on a step where it is hidden: "Hidden here" and the amber ↺, the box faded. All
// steps shows none (owner's decision 2026-12-02: the per-step dots went; right click shows or hides it on every step).
function pieceMarks(box: HTMLElement, node: Element): HTMLElement[] {
  const step = currentStep();
  if (step === undefined || !canHide(node) || !hiddenOn(node).includes(step.stepId ?? "")) return [];
  box.classList.add("mode-hidden");
  return [
    textElement("span", t("pageDesigner.hiddenHere"), "page-mode is-hidden"),
    revertButton(t("pageDesigner.hiddenOnlyUndo", { step: step.name ?? "" }), () =>
      change(() => setHiddenOn(node, [step.stepId ?? ""], false), true, true),
    ),
  ];
}

// Right click on a piece: show or hide it, add to a row, remove it. A row's menu opens on its handle (and from the keyboard
// on the row); a right click in its gaps is the grid's "Add here", as before. A row holding fields is not hidden per step:
// its menu adds to it and removes it.
function wirePieceMenu(box: HTMLElement, node: Element): void {
  const holdsFields = !canHide(node);
  const isRow = node.matches(".bpm-row");
  if (holdsFields && !isRow) return; // HTML written around fields: the grid's menu, as before
  box.addEventListener("contextmenu", (event) => {
    if (event.defaultPrevented || !design?.canWrite || !(event.target instanceof Element)) return;
    if (isRow && event.button === 2 && event.target.closest(".page-handle") === null) return; // a gap: "Add here"
    event.preventDefault();
    select(node, false);
    const { x, y } = menuPoint(event, box);
    if (holdsFields) showMenu(x, y, kindLabel("row"), [...addEntries(node, `${t("pageDesigner.addToRow")} `), ...removeEntry(node)]);
    else showPieceMenu(x, y, node);
  });
}

// Where a menu opens: at the pointer, or under the box when the keyboard opened it (no pointer).
function menuPoint(event: MouseEvent, box: HTMLElement): { x: number; y: number } {
  if (event.clientX !== 0 || event.clientY !== 0) return { x: event.clientX, y: event.clientY };
  const rect = box.getBoundingClientRect();
  return { x: rect.left, y: rect.bottom + 4 };
}

function showPieceMenu(x: number, y: number, node: Element): void {
  const step = currentStep();
  const ids = step === undefined ? pageSteps().map((s) => s.stepId ?? "") : [step.stepId ?? ""];
  const set = (hidden: boolean): void => change(() => setHiddenOn(node, ids, hidden), true, true);
  const where = step === undefined ? t("pageDesigner.everyStep") : `"${step.name ?? ""}"`;
  // What the piece itself offers first: a list opens its command's code (a click on it selects it since the canvas draws
  // the page, 2026-12-02); a text, heading or note can become a field.
  const own: MenuEntry[] = [
    ...(node.matches("bpm-list, bpm-tree, bpm-diagram") ? [{ label: t("pageDesigner.openItsCode"), run: () => openListCode(node) }] : []),
    ...(node.matches("bpm-list, bpm-tree") && design?.canWrite
      ? [{ label: t("pageDesigner.editList"), run: () => void openListEdit(node) }, { label: t("pageDesigner.recordsMenu"), run: () => void openRecordDialog(node) }]
      : []),
    ...(node.matches("bpm-list, bpm-tree") && design?.canWrite ? rowButtonEntries(node) : []),
    ...(node.matches("p.bpm-text, .bpm-heading, .bpm-note") && design?.canWrite
      ? [{
          label: t("pageDesigner.makeField"),
          run: () => {
            const ask = (): void => openAddDialog("field", (made) => node.replaceWith(...made), "Text", (node.textContent ?? "").trim().slice(0, 200), node);
            if (needsLayoutChoice()) askLayout(ask); // a step sharing the page: where the change goes, first
            else ask();
          },
        }]
      : []),
  ];
  showMenu(x, y, step === undefined ? t("pageDesigner.allSteps") : t("pageDesigner.onStep", { step: step.name ?? "" }), [
    ...own,
    { label: t("pageDesigner.shownOn", { where }), run: () => set(false), divider: own.length > 0 },
    { label: t("pageDesigner.hiddenOn", { where }), run: () => set(true) },
    ...(node.matches(".bpm-row") ? addEntries(node, `${t("pageDesigner.addToRow")} `) : []),
    ...removeEntry(node),
  ]);
}

// "Remove <kind>" (with a line above it) for an element that may go (removable).
function removeEntry(node: Element): MenuEntry[] {
  if (!removable(node)) return [];
  return [{ label: t("pageDesigner.removeKind", { kind: kindLabel(kindOf(node)).toLocaleLowerCase(locale()) }), run: () => change(() => removeNode(node)), divider: true }];
}

// What can be taken off the page: anything but a field - deleted from the form instead (its own menu), a <bpm-field> no
// field has excepted - and HTML written around fields (fields are hidden per step, not taken off the page). Removing a
// section, a row or tabs keeps their fields on the page (removeNode).
function removable(node: Element): boolean {
  if (node.matches("bpm-field")) return fieldNamed(node.getAttribute("name")) === undefined;
  return kindOf(node) !== "html" || node.querySelector("bpm-field") === null;
}

// Removes an element. The fields in it stay on the page (a field is hidden per step, never dropped
// from the page): a row's go into its section where the row was; a section's or tabs' go to the
// section above (else the next one), or into a new section when it was the only one. The designer's
// style of what goes (the element and the pieces in it) goes with it: page.css keeps no rule for an
// element that is not on the page.
function removeNode(node: Element): void {
  const fields = [...node.querySelectorAll("bpm-field")];
  if (fields.length > 0 && node.matches(".bpm-row")) {
    for (const field of fields) node.parentNode?.insertBefore(field, node);
  } else if (fields.length > 0) {
    const others = [...draft.content.querySelectorAll("[data-bpm-section]")].filter((s) => s !== node && !node.contains(s));
    const above = others.filter((s) => s.compareDocumentPosition(node) & Node.DOCUMENT_POSITION_FOLLOWING);
    let target = above[above.length - 1] ?? others[0];
    if (target === undefined) {
      target = newSection();
      let top: Node = node;
      while (top.parentNode !== draft.content && top.parentNode !== null) top = top.parentNode;
      draft.content.insertBefore(target, top);
    }
    for (const field of fields) gridOf(target).append(field);
  }
  dropStyles(node);
  node.remove();
}

// The designer's rules of an element and of the elements in it (by their data-bpm-id) out of page.css.
function dropStyles(node: Element): void {
  for (const styled of [node, ...node.querySelectorAll("[data-bpm-id]")]) {
    const id = styled.getAttribute("data-bpm-id");
    if (id) styles.drop(id);
  }
}

// The layout pieces as menu entries: each is added at the end of the container (a section's grid or a row).
function addEntries(container: Element, prefix: string): MenuEntry[] {
  const types: NewPiece[] = container.closest(".bpm-row") === null ? ["heading", "text", "note", "image", "link", "spacer", "divider", "row"] : ["heading", "text", "note", "image", "link", "divider"];
  return types.map((type, i) => ({
    label: `${i === 0 ? prefix : ""}${PIECES[type]!.icon} ${t(PIECES[type]!.label)}`,
    run: () => change(() => container.append(newPiece(type))),
    divider: i === 0,
  }));
}

// The amber ↺ next to what was changed for this step only: a click undoes that change (the item is
// shown here again as the step's default / as on the other steps).
function revertButton(title: string, undo: () => void): HTMLButtonElement {
  const button = textElement("button", "↺", "scope-revert");
  button.type = "button";
  button.title = title;
  button.setAttribute("aria-label", title);
  button.addEventListener("click", (event) => {
    event.stopPropagation();
    undo();
  });
  return button;
}

// A field's visibility marks, on a step: its mode there and, when it differs from the step's default, the amber ↺. All
// steps shows none (owner's decision 2026-12-02: the per-step dots went - right click sets a mode on every step, and the
// step picker shows the page as one step does).
function fieldMarks(fieldId: string): HTMLElement[] {
  const step = currentStep();
  if (step === undefined) return [];
  const mode = modeOf(fieldId);
  const marks = [textElement("span", mode === "Hidden" ? t("pageDesigner.hiddenHere") : modeLabel(mode), `page-mode is-${mode.toLowerCase()}`)];
  if ((step.changedFields ?? []).includes(fieldId)) {
    marks.push(
      revertButton(t("pageDesigner.changedOnlyUndo", { step: step.name ?? "", mode: modeLabel(step.defaultMode ?? "Hidden", "") }), () =>
        resetModes([fieldId]),
      ),
    );
  }
  return marks;
}

function renderSaveButton(): void {
  // A version takes the saved page (page.html): a layout not saved yet would not be in it.
  const changed = Boolean(design?.state?.hasUnversionedChanges);
  element<SaveVersion>("save-version").state = {
    process: templateId,
    canSave: Boolean(design?.canWrite) && !dirty && changed,
    why: dirty ? t("pageDesigner.savePageFirst") : changed ? t("designer.saveAsVersion") : t("designer.latestIsThis"),
  };
  const save = element<HTMLButtonElement>("save-page");
  // A page without its file yet gets one on its first save; a step sharing the page has nothing of its own to save.
  save.disabled = !design?.canWrite || (!dirty && (hasPageFile() || (scope !== null && !design?.isOwnPage)));
  save.textContent = dirty ? `${t("pageDesigner.savePage")} *` : t("pageDesigner.savePage");
  element("unsaved-mark").hidden = !dirty;
}

// The toolbar's "Open file ▾": on a development machine with an editor; its menu is made when it opens (openFileMenu).
function renderFiles(): void {
  const editors = design?.editors ?? [];
  element("open-file").hidden = editors.length === 0 || !design?.canWrite;
  if (!editors.includes(editor)) {
    const remembered = readRemembered();
    editor = remembered !== null && editors.includes(remembered) ? remembered : (editors[0] ?? "");
  }
  element("open-file").title = t("pageDesigner.openFileHint", { editor });
  const unknown = design?.unknownFields ?? [];
  const note = element("unknown-fields");
  note.hidden = unknown.length === 0;
  note.textContent = unknown.length > 0 ? t("pageDesigner.unknownFields", { fields: unknown.join(", ") }) : "";
  // A deleted field still named by process code: the designer took out the lines it wrote; these are the developer's. A
  // page's lines (page.js, the author's page.css) do not stop the code compiling: a field added later with the same code
  // would take them over.
  const left = element("code-to-fix");
  left.hidden = codeToFix === null;
  left.textContent = codeToFix === null
    ? ""
    : codeToFix.kind === "deleted"
      ? `${t("pageDesigner.stillUses", { label: codeToFix.label, lines: codeToFix.lines.join(", ") })} ` +
        (codeToFix.lines.some(isCSharpLine) ? t("pageDesigner.changeLinesCompile") : t("pageDesigner.changeLinesTakeOver"))
      : codeToFix.kind === "edited"
        ? t("pageDesigner.columnStillUsed", { table: codeToFix.label, lines: codeToFix.lines.join(", ") })
        : t("pageDesigner.unboundLines", { label: codeToFix.label, lines: codeToFix.lines.join(", ") });
}

// The tables a page can read, in four groups: the process's own (a click opens their menu), the other processes' (2026-12-06:
// "<Process> › <Table>"), the shared modules' and the product's (each row says how many columns it has and lists them on hover;
// a page reads them through the Add list).
function renderData(): void {
  const panel = element("tables-panel");
  panel.hidden = !design?.canWrite;
  // Dropdown and List write code: development machine only.
  for (const item of document.querySelectorAll<HTMLElement>("#add-list [data-data]")) item.hidden = !design?.canWrite;
  if (panel.hidden) return;
  const own = design?.processTables ?? [];
  const other = (design?.dataTables ?? []).filter((t) => t.process);
  const shared = (design?.dataTables ?? []).filter((t) => t.isShared);
  const product = (design?.dataTables ?? []).filter(isProductTable);
  element("data-count").textContent = String(own.length + other.length + shared.length + product.length);
  element("own-tables-count").textContent = String(own.length);
  element("other-tables-group").hidden = other.length === 0;
  element("other-tables-count").textContent = String(other.length);
  element("shared-tables-group").hidden = shared.length === 0;
  element("shared-tables-count").textContent = String(shared.length);
  element("product-tables-count").textContent = String(product.length);
  element("other-tables").replaceChildren(...other.map(readTableItem));
  element("shared-tables").replaceChildren(...shared.map(readTableItem));
  element("product-tables").replaceChildren(...product.map(readTableItem));
  // What the process's own data could not do at the last start or compile (a migration that failed): above its tables.
  const dataWarnings = design?.dataWarnings ?? [];
  const warningList = element("data-warnings");
  warningList.hidden = dataWarnings.length === 0;
  warningList.replaceChildren(...dataWarnings.map((text) => textElement("li", text, "page-note table-warning")));
  // The process's own tables: a click or a right click opens their menu (open the class, edit the table, write a ready value);
  // one not made yet (its code not compiled yet) is dashed; what its table could not take as the class says (2026-11-27)
  // is under its row, each saying what to do.
  element("process-tables").replaceChildren(
    ...(own.length > 0
      ? own.flatMap((table) => {
          const warnings = table.warnings ?? [];
          const item = document.createElement("li");
          item.className = `palette-item${table.isCreated ? "" : " is-pending"}${warnings.length > 0 ? " has-warning" : ""}`;
          item.dataset.table = table.name ?? "";
          const writers = table.writtenBy ?? [];
          const ready = table.readyValues ?? [];
          const users = table.usedBy ?? [];
          const counted = table.isCreated ? t("pageDesigner.columnCount", { count: table.columnCount ?? 0 }) : t("pageDesigner.madeWhenCompiles");
          const facts = [
            counted,
            ...(writers.length > 0 ? [writers.length === 1 ? t("pageDesigner.fieldWritesOne") : t("pageDesigner.fieldWritesMany", { count: writers.length })] : []),
            ...(ready.length > 0 ? [ready.length === 1 ? t("pageDesigner.readyValueOne") : t("pageDesigner.readyValueMany", { count: ready.length })] : []),
            // The other processes whose code uses it (2026-12-06; ProcessTableDto.usedBy, read from the code).
            ...(users.length > 0 ? [t("pageDesigner.usedBy", { names: users.join(", ") })] : []),
          ].join(" · ");
          item.append(
            textElement("span", `▦ ${table.name ?? ""}`, "palette-label"),
            textElement("span", warnings.length > 0 ? `${facts} · ${t("pageDesigner.toFix", { count: warnings.length })}` : facts, "palette-type"),
          );
          const written = writers.length > 0 ? `\n${t("pageDesigner.writtenFrom", { fields: writers.join(", "), table: table.name ?? "" })}` : "";
          const values = ready.length > 0 ? `\n${t("pageDesigner.readyValues", { values: readyText(table) })}` : "";
          item.title = `${table.path ?? ""}${written}${values}\n${t("pageDesigner.tableClickHint")}`;
          // One menu for a click, a right click and Enter / Space (owner's request 2026-12-01: a click opened the class in
          // the editor at once); nothing opens until an item is chosen. A ready value needs the table's columns (its code
          // compiled); "Go to code…" lists the lines that write its ready values.
          const menu = (x: number, y: number): void =>
            showMenu(x, y, table.name ?? "", [
              { label: t("pageDesigner.openClass"), run: () => openTableClass(table.path ?? null) },
              ...(table.path
                ? [{ label: t("pageDesigner.editTable"), title: t("pageDesigner.editTableHint"), run: () => openTableDialog(table.name ?? "") }]
                : []),
              ...(table.isCreated
                ? [{ label: t("pageDesigner.writeReadyValueMenu"), title: t("pageDesigner.writeReadyValueHint"), run: () => openValueDialog(table) }]
                : []),
              ...(ready.length > 0 && (design?.editors ?? []).length > 0 ? [{ label: t("pageDesigner.goToCode"), run: () => showReadyCode(x, y, table) }] : []),
            ]);
          item.tabIndex = 0;
          item.setAttribute("role", "button");
          item.setAttribute("aria-haspopup", "menu");
          item.addEventListener("click", (event) => menu(event.clientX, event.clientY));
          item.addEventListener("contextmenu", (event) => {
            event.preventDefault();
            menu(event.clientX, event.clientY);
          });
          item.addEventListener("keydown", (event) => {
            if (event.key !== "Enter" && event.key !== " ") return;
            event.preventDefault();
            const box = item.getBoundingClientRect();
            menu(box.left, box.bottom + 4);
          });
          return [item, ...warnings.map((text) => textElement("li", text, "page-note table-warning"))];
        })
      : [textElement("li", t("pageDesigner.noTables"), "page-hint")]),
  );
}

// A table the page reads but does not own: its name, how many columns, the columns on hover.
function readTableItem(table: DataTableDto): HTMLLIElement {
  const item = document.createElement("li");
  item.className = "palette-item";
  const columns = table.columns ?? [];
  item.append(textElement("span", `▦ ${tableLabel(table)}`, "palette-label"), textElement("span", t("pageDesigner.columnCount", { count: columns.length }), "palette-type"));
  item.title = [tableLabel(table), ...columns.map((c) => `${c.name ?? ""}: ${c.type ?? ""}`)].join("\n");
  return item;
}

// A table as the lists name it: another process's with that process's name first, "Leave request › LeaveTypes" (2026-12-06).
function tableLabel(table: DataTableDto): string {
  return table.process ? `${table.process} › ${table.name ?? ""}` : (table.name ?? "");
}

// A product table: none of the process's own, another process's or a shared module's.
function isProductTable(table: DataTableDto): boolean {
  return !table.isOwn && !table.process && !table.isShared;
}

// The process's C# code, each opening in the editor chosen at the top: its form and process classes in the toolbar's
// "Open file ▾" with the page's files (owner's request 2026-12-01), its named commands in the Code panel. One not running
// yet is marked (it runs as soon as it compiles).
function renderCode(): void {
  const code = design?.code ?? [];
  // Only the commands page.js calls; a field's own code (its choices, its read-only value) opens from
  // the field (right-click → Go to code). No commands: no Code section at all.
  const commands = code.filter((c) => c.kind === "Command");
  element("code-panel").hidden = !design?.canWrite || (design?.editors ?? []).length === 0 || commands.length === 0;
  element("code-commands").replaceChildren(...commands.map(codeItem));
}

// Where a piece of code is, on hover: its class name and its file.
function codeLocation(item: ProcessCodeItemDto): string {
  return `${item.name ?? ""}\n${item.path ?? t("pageDesigner.outsideFolder")}`;
}

// "Open file ▾" (the product's menu under the button): the page's files, then the process's code - each says only what
// it is, and when it is not written yet (opening it writes a starting file) or not running yet; its file on hover - then,
// with more than one editor, the others to choose (the editor is chosen once, so it is the menu's last group).
function openFileMenu(): void {
  const button = element("open-file");
  const code = design?.code ?? [];
  const done = (action: () => void) => (): void => {
    button.focus();
    action();
  };
  const pageFiles: MenuEntry[] = FILES.map(({ file, label }) => {
    const path = (design?.files ?? []).find((f) => fileName(f) === file);
    return {
      label: file === "page.html" && dirty ? `${label} · ${t("pageDesigner.savePageFirstShort")}` : path ? label : `${label} · ${t("pageDesigner.notWrittenYet")}`,
      title: path ?? t("pageDesigner.fileMissing", { file }),
      run: done(() => void openFile(file)),
    };
  });
  const codeFiles: MenuEntry[] = CODE_FILES.map(({ kind, label }, index) => {
    const item = code.find((c) => c.kind === kind);
    const name = t(label);
    return {
      label: item === undefined ? `${name} · ${t("pageDesigner.notWrittenYet")}` : item.isCompiled ? name : `${name} · ${t("pageDesigner.notRunningYet")}`,
      title: item === undefined ? t("pageDesigner.notWrittenHint") : codeLocation(item),
      run: done(() => void openCodeItem(kind, item)),
      divider: index === 0,
    };
  });
  const editors: MenuEntry[] = (design?.editors ?? [])
    .filter((e) => e !== editor)
    .map((e, index) => ({ label: t("pageDesigner.useEditor", { editor: e }), run: done(() => chooseEditor(e)), divider: index === 0 }));
  const box = button.getBoundingClientRect();
  showMenu(box.left, box.bottom + 4, t("pageDesigner.openInEditor", { editor }), [...pageFiles, ...codeFiles, ...editors]);
}

// A command in the Code panel: its name (and if it is not running yet); the class name and the file on hover.
function codeItem(item: ProcessCodeItemDto): HTMLLIElement {
  const entry = document.createElement("li");
  entry.className = "palette-item code-item";
  entry.tabIndex = 0;
  entry.setAttribute("role", "button");
  entry.classList.toggle("is-pending", !item.isCompiled);
  entry.append(textElement("span", item.name ?? "", "palette-label"), textElement("span", item.isCompiled ? "" : t("pageDesigner.notRunningYet"), "palette-type"));
  entry.title = codeLocation(item);
  const open = (): void => void openCodeItem("Command", item);
  entry.addEventListener("click", open);
  entry.addEventListener("keydown", (event) => {
    if (event.key !== "Enter" && event.key !== " ") return;
    event.preventDefault();
    open();
  });
  return entry;
}

function renderPalette(): void {
  element("field-count").textContent = String(topFields().length);
  element("field-list").replaceChildren(
    ...topFields().map((field) => {
      const item = document.createElement("li");
      item.className = "palette-item palette-field";
      item.draggable = true;
      item.dataset["field"] = field.code ?? "";
      const written = writesText(field);
      item.title = [`${field.label ?? ""} (${field.dataType ?? ""})`, `<bpm-field name="${field.code ?? ""}">`, written ? t("pageDesigner.writtenTo", { where: written }) : null, t("pageDesigner.fieldListHint")].filter(Boolean).join(" — ");
      item.classList.toggle("is-selected", selectedNode?.matches("bpm-field") === true && same(selectedNode.getAttribute("name"), field.code));
      item.append(textElement("span", field.label ?? "", "palette-label"), textElement("span", field.dataType ?? "", "palette-type"));
      item.addEventListener("click", () => select(placed(field.code ?? "") ?? null, true));
      item.addEventListener("dblclick", () => void editField(field));
      item.addEventListener("contextmenu", (event) => {
        event.preventDefault();
        showModeMenu(event.clientX, event.clientY, [field.id ?? ""], field);
      });
      return item;
    }),
  );
}

// ---- The canvas: the page as people get it ---------------------------------------------------------
//
// The canvas draws the page itself (owner's request 2026-12-02: "the design screen must look like the preview"): live
// copies of the draft's sections, rows and tabs - their own tags, classes and attributes, so components.css and page.css
// (PageStyles.within) lay them out as on the page -, every field the real <bpm-field> in the mode the scope shows, every
// piece a copy of its element, lists drawn by <bpm-page>'s own code with no rows (drawWithoutRows), tabs with its strip
// (makeTabs). A field or a piece sits in a box of the designer's (.page-item: dragged, selected, given its menu) that takes
// the piece's place in the grid (takePlace); the piece inside is inert - nothing to type into, no focus. The designer's
// marks (a step's mode, ↺, ✎, handles, guides, drop marks) lie over the page and move nothing. The draft
// (page.html) never gets any of it: it is only read here.

/** A box of the canvas that stands for an element of the draft (nodes): selected, dragged, given its menu. */
const SELECTABLE = "[data-item], [data-block], .page-block";
/** Pieces typed in place (double-click or Enter), as the page shows them. */
const TYPED = new Set<Kind>(["text", "heading", "note", "link"]);
/** The tab each tabs block shows on the canvas (a page shows the first); the one holding the selection is shown. */
const shownTab = new WeakMap<Element, number>();

function renderCanvas(): void {
  const canvas = element("canvas");
  const root = document.createElement("div");
  root.className = "bpm-page-root";
  root.append(...[...draft.content.children].map((node) => (isSection(node) ? drawSection(node) : isTabs(node) ? drawTabs(node) : drawLeaf(node, true))));
  // The page on its sheet, as the task page shows it in its card - its start buttons above it; under it, where a section dropped
  // goes at the end.
  const sheet = document.createElement("div");
  sheet.className = "page-sheet";
  sheet.append(...startButtonsBar(), root, textElement("div", t("pageDesigner.dropSectionEnd"), "page-canvas-end"));
  element("canvas-styles").textContent = styles.within(".page-canvas");
  canvas.replaceChildren(sheet);
  for (const box of canvas.querySelectorAll<HTMLElement>(".page-item")) takePlace(box);
  placeMarks();
  markSelection();
}

// A field's (or a piece's) marks sit in its top-right corner, on its label line; where its own words run under them (a
// narrow column, a long label) they go above its top edge instead, so they never hide the label. Read again when the
// canvas changes size (wire: a side panel folded, Preview closed, the window).
function placeMarks(): void {
  for (const marks of element("canvas").querySelectorAll<HTMLElement>(".page-item > .page-marks")) {
    marks.classList.remove("is-above");
    const look = marks.parentElement?.firstElementChild;
    if (look === null || look === undefined || marks.offsetWidth === 0) continue;
    const corner = marks.getBoundingClientRect();
    const under = (r: DOMRect): boolean => r.width > 0 && r.right > corner.left && r.left < corner.right && r.bottom > corner.top && r.top < corner.bottom;
    // Its words line by line (the text's own boxes: an element's box would always be under its corner).
    const texts = document.createTreeWalker(look, NodeFilter.SHOW_TEXT);
    const words = document.createRange();
    let covered = false;
    for (let text = texts.nextNode(); text !== null && !covered; text = texts.nextNode()) {
      if ((text.textContent ?? "").trim() === "") continue;
      words.selectNodeContents(text);
      covered = [...words.getClientRects()].some(under);
    }
    marks.classList.toggle("is-above", covered);
  }
}

// A copy of a draft element in the page: its tag and attributes (deep: and what it holds).
function copyOf(node: Element, deep = false): HTMLElement {
  return document.importNode(node, deep) as HTMLElement;
}

// A section as the page shows it: its title, its grid of columns (data-columns) and anything else written in it. A click
// on its title or its gaps selects it, it is dragged from there or its handle, its title is typed in place (double-click).
function drawSection(section: Element): HTMLElement {
  gridOf(section); // a section written without a grid gets one
  const kind = kindOf(section);
  const box = copyOf(section);
  box.classList.add("page-block");
  // Its ▾, or the ▸ of one that starts folded on the page (data-collapsible="closed"); the canvas never folds it.
  if (section.hasAttribute("data-collapsible")) box.classList.add("is-collapsible");
  if (section.getAttribute("data-collapsible") === "closed") box.classList.add("is-folded");
  box.draggable = true;
  box.tabIndex = 0;
  const title = section.querySelector(":scope > .bpm-section-title")?.textContent?.trim() ?? "";
  box.setAttribute("aria-label", title ? `${kindLabel(kind)} ${title}` : kindLabel(kind));
  nodes.set(box, section);
  for (const child of section.children) {
    if (child.matches(".bpm-section-title")) box.append(drawTitle(child, section, box));
    else if (child.matches(".bpm-grid")) box.append(drawGrid(child));
    else box.append(drawItem(child)); // written in an editor: shown and kept
  }
  const marks: HTMLElement[] = [];
  // On a step, a section that shows nothing there is left out of the page (as <bpm-page> does it).
  if (scope !== null && gridOf(section).childElementCount > 0 && showsNothing(section)) {
    box.classList.add("mode-hidden");
    marks.push(textElement("span", t("pageDesigner.hiddenNothingShows"), "page-mode is-hidden"));
  }
  box.append(handle(kindLabel(kind)), marksOf(marks, true));
  selectable(box, section);
  // Its title, its handle, its own gaps (and the keyboard's menu key): the section's menu; a gap of its grid: "Add here".
  box.addEventListener("contextmenu", (event) => {
    if (event.defaultPrevented || !design?.canWrite || !(event.target instanceof Element)) return;
    if (event.button === 2 && event.target.closest("[data-grid]") !== null) return;
    event.preventDefault();
    select(section, false);
    const { x, y } = menuPoint(event, box);
    sectionMenu(x, y, section);
  });
  box.addEventListener("keydown", (event) => {
    if (event.target !== box) return;
    const shown = box.querySelector<HTMLElement>(":scope > .bpm-section-title");
    if (event.key === "Enter" && shown !== null) editInPlace(shown, box, (text) => setTitle(section, text));
    else if (!keyOnBox(event, section)) return;
    event.preventDefault();
  });
  return box;
}

// With fields: how the step shows them all; then what can be added to it (and removing it).
function sectionMenu(x: number, y: number, section: Element): void {
  const ids = [...section.querySelectorAll("bpm-field")].map((f) => fieldNamed(f.getAttribute("name"))?.id ?? "").filter(Boolean);
  const entries = [...addEntries(gridOf(section), `${t("pageDesigner.addToSection")} `), ...removeEntry(section)];
  if (ids.length > 0) showModeMenu(x, y, ids, undefined, entries);
  else showMenu(x, y, kindLabel("section"), entries);
}

// A section's title as the page shows it; double-click (or Enter on the section) types it in place. An untitled section
// has no title line, as on the page: its title is given in Settings.
function drawTitle(title: Element, section: Element, box: HTMLElement): HTMLElement {
  const look = copyOf(title, true);
  look.addEventListener("dblclick", () => editInPlace(look, box, (text) => setTitle(section, text)));
  return look;
}

// A section's grid: its items in the page's columns; an empty one says what to drop there (the page leaves it out).
function drawGrid(grid: Element): HTMLElement {
  const box = copyOf(grid);
  box.dataset["grid"] = "";
  nodes.set(box, grid);
  const items = [...grid.children];
  box.append(...items.map(drawItem));
  if (items.length === 0) box.append(textElement("p", t("pageDesigner.dropFieldsHere"), "page-empty"));
  return box;
}

function drawItem(node: Element): HTMLElement {
  return node.matches(".bpm-row") ? drawRow(node) : drawLeaf(node);
}

// A row: its own grid of columns inside a section, laid out as the page does; selected and dragged by its gaps or its
// handle, items are dropped into it like into a section.
function drawRow(row: Element): HTMLElement {
  const box = copyOf(row);
  box.classList.add("page-row");
  box.dataset["item"] = "";
  box.dataset["grid"] = "";
  box.draggable = true;
  box.tabIndex = 0;
  box.setAttribute("aria-label", kindLabel("row"));
  nodes.set(box, row);
  const items = [...row.children];
  box.append(...items.map(drawItem));
  if (items.length === 0) box.append(textElement("p", t("pageDesigner.dropPiecesHere"), "page-empty"));
  box.append(handle(kindLabel("row")), marksOf(pieceMarks(box, row), true));
  selectable(box, row);
  wirePieceMenu(box, row);
  box.addEventListener("keydown", (event) => {
    if (event.target === box && keyOnBox(event, row)) event.preventDefault();
  });
  return box;
}

// Tabs as the page shows them (<bpm-page>'s own strip): one tab's section at a time; a click on a tab's name shows it and
// selects its section. A section dropped on the strip becomes the last tab.
function drawTabs(tabs: Element): HTMLElement {
  const box = copyOf(tabs);
  box.classList.add("page-tabs");
  box.dataset["block"] = "";
  box.dataset["sections"] = "";
  box.draggable = true;
  box.tabIndex = 0;
  box.setAttribute("aria-label", kindLabel("tabs"));
  nodes.set(box, tabs);
  const sections = sectionsOf(tabs);
  box.append(...sections.map(drawSection));
  const holding = sections.findIndex((s) => selectedNode !== null && s.contains(selectedNode));
  if (holding >= 0) shownTab.set(tabs, holding);
  makeTabs(box, shownTab.get(tabs) ?? 0, (index) => {
    shownTab.set(tabs, index);
    select(sections[index] ?? tabs, false);
  });
  if (sections.length === 0) box.append(textElement("p", t("pageDesigner.dropSectionsHere"), "page-empty"));
  box.append(handle(kindLabel("tabs")));
  selectable(box, tabs);
  box.addEventListener("contextmenu", (event) => {
    if (event.defaultPrevented || !design?.canWrite || !(event.target instanceof Element)) return;
    if (event.target.closest(".page-block") !== null) return; // in a tab's section: its own menus
    event.preventDefault();
    select(tabs, false);
    const { x, y } = menuPoint(event, box);
    showMenu(x, y, kindLabel("tabs"), [{ label: t("pageDesigner.addTab"), run: () => addTab(tabs) }, ...removeEntry(tabs)]);
  });
  box.addEventListener("keydown", (event) => {
    if (event.target === box && keyOnBox(event, tabs)) event.preventDefault();
  });
  return box;
}

// A new empty tab at the end, shown.
function addTab(tabs: Element): void {
  change(() => {
    tabs.append(newTab(sectionsOf(tabs).length + 1));
    shownTab.set(tabs, sectionsOf(tabs).length - 1);
  });
}

// A field or a piece: its look as the page draws it, inert, in the designer's box - which takes the piece's place in the
// grid (data-span, takePlace) and carries the marks, the selection, the drag and the menu.
function drawLeaf(node: Element, topLevel = false): HTMLElement {
  const kind = kindOf(node);
  const box = document.createElement("div");
  box.className = `page-item is-${kind}`;
  box.dataset[topLevel ? "block" : "item"] = "";
  box.draggable = true;
  box.tabIndex = 0;
  nodes.set(box, node);
  const span = node.getAttribute("data-span");
  if (span !== null) box.setAttribute("data-span", span);
  selectable(box, node);
  if (node.matches("bpm-field")) {
    const field = fieldNamed(node.getAttribute("name"));
    if (field === undefined) drawUnknown(box, node);
    else drawField(box, node, field);
    return box;
  }
  const look = pieceLook(node, kind);
  look.inert = true;
  box.append(look, marksOf(pieceMarks(box, node)));
  box.setAttribute("aria-label", kindLabel(kind));
  box.title =
    kind === "html" ? node.outerHTML.slice(0, 400)
    : kind === "list" ? `<${node.localName} command="${node.getAttribute("command") ?? ""}"> - ${t("pageDesigner.listBoxHint")}`
    : `${kindLabel(kind)} - ${TYPED.has(kind) ? t("pageDesigner.pieceTypedHint") : t("pageDesigner.pieceHint")}`;
  wirePieceMenu(box, node);
  const open = (): void => {
    if (TYPED.has(kind)) editInPlace(look, box, (text) => (node.textContent = text));
    else if (kind === "list") openListCode(node);
  };
  box.addEventListener("dblclick", open);
  box.addEventListener("keydown", (event) => {
    if (event.target !== box) return;
    if (event.key === "Enter") open();
    else if (!keyOnBox(event, node)) return;
    event.preventDefault();
  });
  return box;
}

// A piece as the page draws it: a copy of its element - a list with its headings and no rows, the fields inside HTML
// written in an editor as the page fills them (one no field has left out, as the backend does). An image without an
// address yet shows where it will be (the page shows nothing).
function pieceLook(node: Element, kind: Kind): HTMLElement {
  if (kind === "image" && !node.getAttribute("src")) return textElement("div", t("pageDesigner.imageNoAddress"), "page-placeholder");
  const look = copyOf(node, true);
  customElements.upgrade(look);
  if (kind === "list") drawWithoutRows(look, rowButtons(look));
  for (const list of look.querySelectorAll("bpm-list, bpm-tree, bpm-diagram")) drawWithoutRows(list, rowButtons(list));
  for (const control of look.querySelectorAll("bpm-field")) {
    const field = fieldNamed(control.getAttribute("name"));
    if (field === undefined) control.remove();
    else fillField(control, field);
  }
  return look;
}

// A field: the real <bpm-field> as the scope shows it (All steps: editable, as Preview; a step: its mode there), its marks
// in its corner - on a step its mode there and ↺ -, ✎ on hover. Click selects, double-click / Enter / ✎ edits it,
// Delete deletes it (asked first), right click: its menu.
function drawField(box: HTMLElement, node: Element, field: PageDesignFieldDto): void {
  const look = copyOf(node) as FormField;
  fillField(look, field);
  look.inert = true;
  if (scope !== null) box.classList.add(`mode-${modeOf(field.id ?? "").toLowerCase()}`);
  const name = node.getAttribute("name") ?? "";
  const written = writesText(field);
  const type = node.getAttribute("component") ?? typeName(field.dataType ?? "") ?? field.dataType ?? "";
  box.title = [`${field.label ?? ""} (${type})`, `<bpm-field name="${name}">`, written ? t("pageDesigner.writtenTo", { where: written }) : null, t("pageDesigner.fieldBoxHint")].filter(Boolean).join(" — ");
  box.setAttribute("aria-label", field.label ?? name);
  const edit = textElement("button", "✎", "page-edit");
  edit.type = "button";
  edit.title = t("pageDesigner.editFieldTitle");
  edit.setAttribute("aria-label", t("pageDesigner.editNamed", { name: field.label ?? t("pageDesigner.fieldWord") }));
  edit.addEventListener("click", (event) => {
    event.stopPropagation();
    void editField(field);
  });
  box.append(look, marksOf([...fieldMarks(field.id ?? ""), edit]));
  box.addEventListener("dblclick", (event) => {
    if (event.target instanceof Element && event.target.closest("button")) return;
    void editField(field);
  });
  box.addEventListener("keydown", (event) => {
    if (event.target !== box) return;
    if (event.key === "Enter") void editField(field);
    else if (!keyOnBox(event, node)) return;
    event.preventDefault();
  });
  box.addEventListener("contextmenu", (event) => {
    if (event.defaultPrevented) return;
    event.preventDefault();
    select(node, false);
    const { x, y } = menuPoint(event, box);
    showModeMenu(x, y, [field.id ?? ""], field);
  });
}

// A <bpm-field> of the canvas filled as <bpm-page> fills it (its custom component too), in the mode the scope shows.
function fillField(control: Element, field: PageDesignFieldDto): void {
  customElements.upgrade(control);
  const view = control as FormField;
  view.component = control.getAttribute("component");
  view.field = pageField(field, shownMode(field));
  personPlaceholder(view, field);
}

// The mode the canvas and Preview draw a field in: on a step its mode there; on All steps editable, as Preview - but a person
// piece (Started by, Acting person) read-only, as it is on every step: nobody types it.
function shownMode(field: PageDesignFieldDto): string {
  return scope === null ? (field.person ? "ReadOnly" : "Editable") : modeOf(field.id ?? "");
}

// A person piece's box in the designer: there is no real person while designing, so it says whose name it will show (the
// input's own placeholder, muted); the page fills it with the name.
function personPlaceholder(view: FormField, field: PageDesignFieldDto): void {
  const piece = PERSON_PIECES[field.person ?? ""];
  if (piece !== undefined && view.input !== null) view.input.placeholder = t(piece.shown);
}

// A field as a page gets it, to draw it: the canvas and Preview draw it alike (a grid with its columns), with no value.
function pageField(field: PageDesignFieldDto, mode: string): PageFieldDto {
  const columns = (design?.fields ?? []).filter((c) => c.parentFieldId === field.id).map((c) => ({ fieldId: c.id, label: c.label, dataType: c.dataType }));
  return { fieldId: field.id, label: field.label, dataType: field.dataType, mode, value: null, isComputed: false, hasLookup: false, columns };
}

// A <bpm-field> whose name no field has: not on the page (the backend leaves it out) - shown here, to fix or remove.
function drawUnknown(box: HTMLElement, node: Element): void {
  const name = node.getAttribute("name") ?? "";
  box.classList.add("is-unknown");
  box.append(textElement("div", t("pageDesigner.unknownField", { name }), "page-unknown"));
  box.title = t("pageDesigner.unknownFieldHint");
  box.addEventListener("contextmenu", (event) => {
    if (event.defaultPrevented || !design?.canWrite) return;
    event.preventDefault();
    select(node, false);
    const { x, y } = menuPoint(event, box);
    showMenu(x, y, t("pageDesigner.unknownField", { name }), removeEntry(node));
  });
  box.addEventListener("keydown", (event) => {
    if (event.target === box && keyOnBox(event, node)) event.preventDefault();
  });
}

// A click on a box selects its element - not one on a box inside it, on a button of its own or in a text being typed.
function selectable(box: HTMLElement, node: Element): void {
  box.addEventListener("click", (event) => {
    if (!(event.target instanceof Element) || event.target.closest(SELECTABLE) !== box) return;
    if (event.target.closest("button, [contenteditable]") !== null) return;
    select(node, false);
  });
}

// The keys every box answers: Space selects it, Delete removes it (a field is deleted from the form: asked first).
function keyOnBox(event: KeyboardEvent, node: Element): boolean {
  if (event.key === " ") select(node, false);
  else if (event.key === "Delete" && design?.canWrite) {
    const field = node.matches("bpm-field") ? fieldNamed(node.getAttribute("name")) : undefined;
    if (field !== undefined) confirmDeleteField(field);
    else if (removable(node)) change(() => removeNode(node));
    else return false;
  } else return false;
  return true;
}

// A section's, a row's or tabs' handle: on hover, selection or focus, a tab above its top edge - it is dragged, clicked
// (selects) and right-clicked (its menu) as the box itself.
function handle(label: string): HTMLElement {
  const tab = document.createElement("div");
  tab.className = "page-handle";
  tab.setAttribute("aria-hidden", "true");
  tab.title = `${label} - ${t("pageDesigner.handleHint")}`;
  tab.append(textElement("span", "⋮⋮", "drag-grip"), textElement("span", label));
  return tab;
}

// The marks a box carries over the page (a step's mode, ↺, ✎): in its top-right corner - above the top edge
// for a section or a row, where they do not sit on a field's own corner.
function marksOf(marks: HTMLElement[], above = false): HTMLElement {
  const box = document.createElement("div");
  box.className = above ? "page-marks is-above" : "page-marks";
  box.append(...marks);
  return box;
}

// A box takes the place in the grid its piece takes on the page: what a class or page.css gives the piece itself (a divider
// spans the row) is read from it; its width in columns is the page's own rule on the box's data-span.
function takePlace(box: HTMLElement): void {
  const look = box.firstElementChild;
  if (look === null) return;
  const style = getComputedStyle(look);
  for (const property of ["grid-column-start", "grid-column-end", "grid-row-start", "grid-row-end"]) {
    const value = style.getPropertyValue(property);
    if (value !== "" && value !== "auto") box.style.setProperty(property, value);
  }
}

// Typing a text, a heading, a note, a link or a section's title in place, as the page shows it (double-click or Enter):
// what is typed goes into the draft at once; Enter or leaving it ends, Escape puts the text back. A step sharing the page
// asks first where the change goes.
function editInPlace(look: HTMLElement, holder: HTMLElement, apply: (text: string) => void): void {
  if (!design?.canWrite || look.isContentEditable) return; // a double-click in the words being typed selects a word
  if (needsLayoutChoice()) {
    askLayout(() => editInPlace(look, holder, apply));
    return;
  }
  const before = look.textContent ?? "";
  const wasInert = look.inert;
  look.inert = false;
  look.setAttribute("contenteditable", "plaintext-only");
  holder.draggable = false; // a drag would take the box, not the words
  look.focus();
  getSelection()?.selectAllChildren(look);
  const typed = (): void => change(() => apply(look.textContent ?? ""), false);
  const keys = (event: KeyboardEvent): void => {
    if (event.key === "Enter") {
      event.preventDefault();
      look.blur();
    } else if (event.key === "Escape") {
      event.preventDefault();
      event.stopPropagation(); // the page's Escape would also drop the selection
      if ((look.textContent ?? "") !== before) {
        look.textContent = before;
        typed();
      }
      look.blur();
    }
  };
  look.addEventListener("input", typed);
  look.addEventListener("keydown", keys);
  look.addEventListener(
    "blur",
    () => {
      look.removeEventListener("input", typed);
      look.removeEventListener("keydown", keys);
      look.removeAttribute("contenteditable");
      look.inert = wasInert;
      holder.draggable = true;
      if ((look.textContent ?? "").trim() === "") renderCanvas(); // an emptied title leaves the page
      renderInspector();
    },
    { once: true },
  );
}

// A list's command, opened in the editor chosen at the top (double-click, Enter, its menu or Settings).
function openListCode(node: Element): void {
  const command = node.getAttribute("command") ?? "";
  const item = (design?.code ?? []).find((c) => c.kind === "Command" && same(c.name, command));
  void openCodeItem("Command", item ?? { kind: "Command", name: command, isCompiled: false });
}

// "Edit list…" (2026-12-06): the list dialog filled with what the list's command shows now (its menu or Settings).
async function openListEdit(node: Element): Promise<void> {
  const command = node.getAttribute("command") ?? "";
  try {
    const shown = (node.getAttribute("columns") ?? "").split(",").map((c) => c.trim()).filter(Boolean);
    await addData("list", null, { command, settings: await getListSettings(templateId, command), shown });
  } catch (error) {
    showError(error);
  }
}

// "Add New / Edit / Delete…" (2026-12-06): the designer makes a process for the list's records - its Dropdown opens the record, a
// field per column, "Removed from use" - and puts "Edit" on the list's rows and "New …" on the page. A list given a row button
// becomes a <bpm-tree> (as "Add a row button…" does; then the page is saved).
async function openRecordDialog(node: Element): Promise<void> {
  const command = node.getAttribute("command") ?? "";
  let table: string;
  try {
    table = (await getListSettings(templateId, command)).table ?? "";
  } catch (error) {
    showError(error);
    return;
  }
  const dialog = element<HTMLDialogElement>("record-dialog");
  const form = dialog.querySelector("form")!;
  const errorBox = dialog.querySelector<HTMLElement>("[data-error]")!;
  const name = form.elements.namedItem("name") as HTMLInputElement;
  dialog.querySelector("[data-text]")!.textContent = t("pageDesigner.recordText", { table, thing: words(table).toLowerCase() });
  name.value = `${table} record`;
  errorBox.hidden = true;
  dialog.querySelector<HTMLButtonElement>("[data-close]")!.onclick = () => dialog.close();
  form.onsubmit = async (event) => {
    event.preventDefault();
    errorBox.hidden = true;
    setStatus(t("pageDesigner.makingProcess"));
    try {
      const next = await makeRecordProcess(templateId, scope, command, name.value.trim());
      dialog.close();
      render(next, false);
      const lists = [...draft.content.querySelectorAll("bpm-list")].filter((l) => same(l.getAttribute("command"), command));
      if (lists.length > 0) change(() => (selectedNode = lists.map((l) => retag(l, "bpm-tree"))[0] ?? selectedNode));
      setStatus([t("pageDesigner.processMade", { name: name.value.trim() }), lists.length > 0 ? t("pageDesigner.savePageShort") : null].filter(Boolean).join(" · "));
    } catch (error) {
      setStatus("");
      errorBox.textContent = errorText(error);
      errorBox.hidden = false;
    }
  };
  dialog.showModal();
  name.focus();
}

// A related column's name in a list's rows (2026-12-06): the Id column without "Id", then the column read - LeaveTypesId's LeaveType
// is "LeaveTypesLeaveType", EmployeeId's FirstName "EmployeeFirstName". Once written it is the code's (Edit list… reads it back).
function relatedName(column: string, shows: string): string {
  return (column.length > 2 && column.endsWith("Id") ? column.slice(0, -2) : column) + shows;
}

// A list's columns after "Edit list…": the ones it keeps in their place with their labels, the new ones after them.
function showColumns(list: Element, columns: string[]): void {
  const was = (list.getAttribute("columns") ?? "").split(",").map((c) => c.trim()).filter(Boolean);
  const labels = (list.getAttribute("labels") ?? "").split(",").map((l) => l.trim());
  const kept = was.flatMap((w) => columns.filter((c) => same(c, w)));
  const shown = [...kept, ...columns.filter((c) => !was.some((w) => same(w, c)))];
  list.setAttribute("columns", shown.join(","));
  list.setAttribute("labels", shown.map((c) => labels[was.findIndex((w) => same(w, c))] || words(c)).join(","));
}

// The canvas box that stands for a draft element (null: not drawn).
function boxOf(node: Element): HTMLElement | null {
  return [...element("canvas").querySelectorAll<HTMLElement>(SELECTABLE)].find((box) => nodes.get(box) === node) ?? null;
}

// A section's columns: a wider item than the columns becomes as wide as the section.
function setColumns(target: Element, columns: number): void {
  target.setAttribute("data-columns", String(columns));
  const items = target.matches(".bpm-row") ? [...target.children] : [...gridOf(target).children];
  for (const item of items) {
    if (Number(item.getAttribute("data-span") ?? "1") > columns) setSpan(item, columns);
  }
}

// ---- The draft (page.html) ------------------------------------------------------------------

// The draft node behind each drawn block (the drawing is rebuilt; the map is weak).
const nodes = new WeakMap<Element, Element>();

// Every layout edit goes through here: it marks the draft unsaved and (unless typing) redraws. On a
// step sharing the page it first asks where the change goes; stepOnly: the edit is for this step
// alone (a piece hidden on it), so it never asks.
function change(edit: () => void, redraw = true, stepOnly = false): void {
  if (!stepOnly && needsLayoutChoice()) {
    askLayout(() => change(edit, redraw));
    return;
  }
  edit();
  dirty = true;
  if (redraw) {
    renderScope();
    renderCanvas();
    renderInspector();
    renderPreview();
  }
  renderSaveButton();
}

function isSection(node: Element): boolean {
  return node.matches("[data-bpm-section]");
}

function isTabs(node: Element): boolean {
  return node.matches(".bpm-tabs");
}

function sectionsOf(tabs: Element): Element[] {
  return [...tabs.children].filter(isSection);
}

function tabName(section: Element, index: number): string {
  return section.getAttribute("data-tab") || section.querySelector(":scope > .bpm-section-title")?.textContent?.trim() || t("pageDesigner.tabNumber", { number: index + 1 });
}

function columnsOf(section: Element): number {
  return Math.min(Math.max(Number(section.getAttribute("data-columns") ?? "1") || 1, 1), 4);
}

/** The section's grid (made when it has none, e.g. a section written without one). */
function gridOf(section: Element): Element {
  let grid = section.querySelector(":scope > .bpm-grid");
  if (grid === null) {
    grid = markup('<div class="bpm-grid"></div>');
    section.append(grid);
  }
  return grid;
}

function setTitle(section: Element, text: string): void {
  let title = section.querySelector(":scope > .bpm-section-title");
  if (text.trim() === "") {
    title?.remove();
    return;
  }
  if (title === null) {
    title = markup('<h3 class="bpm-section-title"></h3>');
    section.prepend(title);
  }
  title.textContent = text;
}

function setSpan(node: Element, span: number): void {
  if (span > 1) node.setAttribute("data-span", String(span));
  else node.removeAttribute("data-span");
}

function newSection(): Element {
  const section = markup('<section class="bpm-section" data-bpm-section data-columns="1"></section>');
  section.append(markup('<div class="bpm-grid"></div>'));
  return section;
}

// The palette's pieces: what each is called on the page (a text key), its icon, its HTML when it is new (the page's content: as
// written, in the page's own words).
const PIECES: Record<string, { label: TextKey; icon: string; html: string }> = {
  heading: { label: "pageDesigner.heading", icon: "H", html: '<h3 class="bpm-heading">Heading</h3>' },
  text: { label: "pageDesigner.text", icon: "¶", html: '<p class="bpm-text">Text</p>' },
  note: { label: "pageDesigner.note", icon: "ⓘ", html: '<div class="bpm-note is-info">A note for the person filling the form.</div>' },
  image: { label: "pageDesigner.image", icon: "▣", html: '<img class="bpm-image" src="" alt="">' },
  link: { label: "pageDesigner.link", icon: "↗", html: '<a class="bpm-link" href="https://" target="_blank" rel="noopener">Link</a>' },
  spacer: { label: "pageDesigner.spacer", icon: "␣", html: '<div class="bpm-spacer is-m"></div>' },
  divider: { label: "pageDesigner.divider", icon: "—", html: '<hr class="bpm-divider">' },
  row: { label: "pageDesigner.row", icon: "▥", html: '<div class="bpm-row" data-columns="2"></div>' },
};

function newPiece(type: NewPiece): Element {
  if (type === "section") return newSection();
  if (type === "tabs") {
    const tabs = markup('<div class="bpm-tabs"></div>');
    tabs.append(newTab(1), newTab(2));
    return tabs;
  }
  return markup(PIECES[type]!.html);
}

function newTab(index: number): Element {
  const section = newSection();
  section.setAttribute("data-tab", `Tab ${index}`);
  return section;
}

function newField(name: string): Element {
  const field = draft.content.ownerDocument.createElement("bpm-field");
  field.setAttribute("name", name);
  return field;
}

// A new node made in the draft's inert document (a custom element there never upgrades).
function markup(html: string): Element {
  const holder = draft.content.ownerDocument.createElement("template");
  holder.innerHTML = html;
  return draft.content.ownerDocument.importNode(holder.content.firstElementChild!, true);
}

/** The field placed on the page under this name (names compare without case, as the backend does). */
function placed(name: string): Element | undefined {
  return [...draft.content.querySelectorAll("bpm-field")].find((f) => same(f.getAttribute("name"), name));
}

// Fields not on the page go to the end of the last section (a section is made when there is none), where
// the backend shows them at run time; any save writes them into the file. Placing a field the page has
// always lacked (e.g. one only a step's own page has) is no change: opening, switching scope or reading
// again after the code ran leaves the page saved. A field the person just made (known: the fields before
// that answer; null = nobody made one) marks a page that has its file unsaved, as before - the New field
// box, or the Add box while "where does this change go" is still being asked.
function placeMissingFields(known: ReadonlySet<string> | null): void {
  const missing = topFields().filter((f) => placed(f.code ?? "") === undefined);
  if (missing.length === 0) return;
  const sections = [...draft.content.children].filter(isSection);
  let last = sections[sections.length - 1];
  if (last === undefined) {
    last = newSection();
    draft.content.append(last);
  }
  for (const field of missing) gridOf(last).append(newField(field.code ?? ""));
  if (hasPageFile() && known !== null && missing.some((f) => !known.has(f.id ?? ""))) dirty = true; // saving gives it its place
}

// The file stays readable: our structure is re-indented (only whitespace between our elements).
function tidy(): void {
  const walk = (parent: ParentNode & Node, pad: string): void => {
    indent(parent, pad);
    for (const child of parent.children) {
      if (child.matches("[data-bpm-section], .bpm-grid, .bpm-row, .bpm-tabs")) walk(child, `${pad}  `);
    }
  };
  walk(draft.content, "");
}

function indent(parent: ParentNode & Node, pad: string): void {
  for (const child of [...parent.childNodes]) {
    if (child.nodeType === Node.TEXT_NODE && (child.textContent ?? "").trim() === "") child.remove();
  }
  const children = [...parent.childNodes];
  if (children.length === 0) return;
  const doc = draft.content.ownerDocument;
  for (const child of children) parent.insertBefore(doc.createTextNode(`\n${pad}`), child);
  const closing = parent === draft.content ? "\n" : `\n${pad.slice(2)}`;
  parent.appendChild(doc.createTextNode(closing));
}

function html(): string {
  tidy();
  return draft.innerHTML.replace(/^\n/, "");
}

// ---- Dragging --------------------------------------------------------------------------------

function wireDragging(): void {
  document.addEventListener("dragstart", (event) => {
    const target = event.target instanceof HTMLElement ? event.target : null;
    if (target === null || !design?.canWrite) return;
    if (target.dataset["field"] !== undefined) drag = { kind: "field", name: target.dataset["field"] };
    else if (target.dataset["data"]) drag = { kind: "data", mode: target.dataset["data"] === "list" ? "list" : "pick" };
    else if (target.dataset["input"]) drag = { kind: "input", type: target.dataset["input"] };
    else if (target.dataset["person"]) drag = { kind: "person", who: target.dataset["person"] };
    else if (target.dataset["new"]) drag = { kind: "new", type: target.dataset["new"] as NewPiece };
    else {
      if (target.isContentEditable) return; // words being typed in place: the browser's own drag of the text
      // A box of the canvas (a handle or a title drags the section, row or tabs it is on).
      const block = target.closest<HTMLElement>(SELECTABLE);
      const node = block ? nodes.get(block) : undefined;
      if (node === undefined) return;
      drag = { kind: "node", node };
    }
    event.dataTransfer?.setData("text/plain", "bpm-page");
    if (event.dataTransfer) event.dataTransfer.effectAllowed = "move";
    document.body.classList.add("is-page-dragging");
  });
  document.addEventListener("dragend", () => {
    drag = null;
    document.body.classList.remove("is-page-dragging");
    clearMarks();
  });

  const canvas = element("canvas");
  // Right click where no element has its own menu (a grid's gaps, the page around the sections): what can be added there.
  canvas.addEventListener("contextmenu", (event) => {
    if (event.defaultPrevented || !design?.canWrite || !(event.target instanceof Element)) return;
    event.preventDefault();
    const grid = event.target.closest<HTMLElement>("[data-grid]");
    const container = grid ? nodes.get(grid) : undefined;
    if (container !== undefined) {
      showMenu(event.clientX, event.clientY, kindLabel(container.matches(".bpm-row") ? "row" : "section"), addEntries(container, `${t("pageDesigner.addHere")} `));
      return;
    }
    showMenu(event.clientX, event.clientY, kindLabel("page"), [
      { label: t("pageDesigner.addSectionEnd"), run: () => change(() => draft.content.append(newSection())) },
      { label: t("pageDesigner.addTabsEnd"), run: () => change(() => draft.content.append(newPiece("tabs"))) },
      { label: t("pageDesigner.addStartButton"), run: () => void openButtonDialog(null), divider: true },
      ...buttonsOf(null).map((b) => ({ label: t("pageDesigner.removeStartButton", { label: b.label ?? "" }), run: () => takeOutButton(b) })),
    ]);
  });
  canvas.addEventListener("dragover", (event) => {
    const spot = dropSpot(event);
    if (spot === null) return;
    event.preventDefault();
    clearMarks();
    spot.mark.classList.add(spot.before ? "is-drop-before" : "is-drop-into");
  });
  canvas.addEventListener("drop", (event) => {
    const spot = dropSpot(event);
    if (spot === null || drag === null) return;
    event.preventDefault();
    const what = drag;
    const act = (): void => {
      if (what.kind === "data") void addData(what.mode, spot.place);
      else if (what.kind === "input") openAddDialog(what.type === "Table" ? "grid" : "input", spot.place, what.type);
      else if (what.kind === "person") openAddDialog("person", spot.place, "Reference", "", undefined, what.who);
      // Text and Heading ask first (their text, or a value from a table); other pieces go on at once.
      else if (what.kind === "new" && (what.type === "text" || what.type === "heading")) openAddDialog(what.type, spot.place);
      else change(spot.apply);
    };
    if (needsLayoutChoice()) askLayout(act);
    else act();
  });
}

function clearMarks(): void {
  document.querySelectorAll(".is-drop-before, .is-drop-into").forEach((e) => e.classList.remove("is-drop-before", "is-drop-into"));
}

// Where a drop would land; its mark never moves anything (it lies over the page, page-designer.css). Sections, tabs and
// top-level HTML go before the block under the pointer (over a block's handle: before that block, where it stands), else
// at the end of the page; a section over tabs goes into them (before the tab shown, or - over their strip - last). Fields
// and pieces go into a grid (a section's or a row's) before the item under the pointer, or at its end; over a section but
// not its grid (its title, its handle) into that section; anywhere else into a new section at the end of the page.
function dropSpot(event: DragEvent): { mark: HTMLElement; before: boolean; apply: () => void; place: Place } | null {
  if (drag === null || !(event.target instanceof Element)) return null;
  const what = drag;
  const target = event.target;
  const end = element("canvas").querySelector<HTMLElement>(".page-canvas-end")!;
  const blockKind = (what.kind === "new" && (what.type === "section" || what.type === "tabs")) || (what.kind === "node" && (isSection(what.node) || isTabs(what.node) || what.node.parentNode === draft.content));
  if (blockKind) {
    const isSectionDrag = (what.kind === "new" && what.type === "section") || (what.kind === "node" && isSection(what.node));
    const owner = target.closest(".page-handle")?.parentElement ?? null;
    const area = (owner === null ? target : owner.parentElement)?.closest<HTMLElement>("[data-sections]") ?? null;
    const container = isSectionDrag && area ? nodes.get(area)! : draft.content;
    let block = owner ?? target.closest<HTMLElement>(".page-block, [data-block]");
    if (block === area && container !== draft.content) block = null; // the tabs' strip or gaps: their last tab
    let before = block ? (nodes.get(block) ?? null) : null;
    while (before !== null && before.parentNode !== container) before = before.parentNode instanceof Element ? before.parentNode : null;
    if (what.kind === "node" && (before === what.node || what.node.contains(before) || what.node === container || what.node.contains(container as Node))) return null;
    const beforeBox = before === null ? null : boxOf(before);
    return {
      mark: beforeBox ?? (area !== null && container !== draft.content ? area : end),
      before: beforeBox !== null,
      apply: () => {
        const moved = what.kind === "node" ? what.node : newPiece(what.type as NewPiece);
        if (container !== draft.content && !moved.hasAttribute("data-tab")) moved.setAttribute("data-tab", `Tab ${sectionsOf(container as Element).length + 1}`);
        container.insertBefore(moved, before);
      },
      place: () => undefined,
    };
  }
  const grid = target.closest<HTMLElement>("[data-grid]") ?? target.closest<HTMLElement>(".page-block")?.querySelector<HTMLElement>(":scope > [data-grid]") ?? null;
  if (grid === null) {
    // A field, a piece, or what a dropped table or box makes (place): into a new section at the end of the page.
    const atEnd = (made: Element[]): void => {
      const section = newSection();
      for (const node of made) gridOf(section).append(node);
      draft.content.append(section);
    };
    return {
      mark: end,
      before: true,
      apply: () => {
        if (what.kind === "field") atEnd([placed(what.name) ?? newField(what.name)]);
        else if (what.kind === "new") atEnd([newPiece(what.type)]);
        else if (what.kind === "node") atEnd([what.node]);
      },
      place: atEnd,
    };
  }
  const container = nodes.get(grid);
  if (container === undefined) return null;
  // A row does not go inside a row.
  const isRowDrag = (what.kind === "new" && what.type === "row") || (what.kind === "node" && what.node.matches(".bpm-row"));
  if (isRowDrag && container.closest(".bpm-row") !== null) return null;
  // The item under the pointer in this grid (a row's own gaps are the row's grid, not an item before which to drop).
  const over = target.closest<HTMLElement>("[data-item]");
  const overNode = over !== null && over !== grid ? (nodes.get(over) ?? null) : null;
  const before = overNode !== null && overNode.parentNode === container ? overNode : null;
  if (what.kind === "node" && (before === what.node || what.node === container || what.node.contains(container))) return null;
  const place: Place = (made) => {
    const anchor = before?.parentNode === container ? before : null; // a box's answer comes later: still there?
    for (const node of made) container.insertBefore(node, anchor);
  };
  return {
    mark: before !== null && over !== null ? over : grid,
    before: before !== null,
    apply: () => {
      if (what.kind === "field") place([placed(what.name) ?? newField(what.name)]);
      else if (what.kind === "new") place([newPiece(what.type)]);
      else if (what.kind === "node") place([what.node]);
    },
    place,
  };
}

// ---- Step visibility (layer 1) ----------------------------------------------------------------

// How a step shows a field (no row: hidden there); stepId: the chosen step unless given.
function modeOf(fieldId: string, stepId: string | null = scope): string {
  const row = (design?.modes ?? []).find((m) => m.stepId === stepId && m.fieldId === fieldId);
  return row?.mode ?? "Hidden";
}

// Saves how fields show: on the chosen step, or on All steps on every step that has a page.
function saveModes(fieldIds: string[], mode: string | null): void {
  const step = currentStep();
  const stepIds = step === undefined ? pageSteps().map((s) => s.stepId ?? "") : [step.stepId ?? ""];
  const changes = stepIds.flatMap((stepId) => fieldIds.map((fieldId) => ({ stepId, fieldId, mode })));
  void run(() => setModes(templateId, scope, changes), step === undefined ? t("pageDesigner.savedEveryStep") : t("pageDesigner.savedForStep", { step: step.name ?? "" }));
}

// Back to how this kind of step shows fields (its default).
function resetModes(fieldIds: string[]): void {
  saveModes(fieldIds, currentStep()?.defaultMode ?? null);
}

// Right click on fields: how the chosen step (or every step) shows them; for one field also editing and deleting it.
function showModeMenu(x: number, y: number, fieldIds: string[], field?: PageDesignFieldDto, extra: MenuEntry[] = []): void {
  const step = currentStep();
  // A mode, on every step when All steps is shown.
  const where = (mode: string): string => (step === undefined ? t("pageDesigner.modeEveryStep", { mode: modeLabel(mode) }) : modeLabel(mode));
  const entries: MenuEntry[] =
    pageSteps().length === 0
      ? []
      : [
          { label: where("Hidden"), run: () => saveModes(fieldIds, null) },
          { label: where("ReadOnly"), run: () => saveModes(fieldIds, "ReadOnly") },
          { label: where("Editable"), run: () => saveModes(fieldIds, "Editable") },
          { label: where("Required"), run: () => saveModes(fieldIds, "Required") },
        ];
  if (step !== undefined && fieldIds.some((id) => (step.changedFields ?? []).includes(id))) {
    entries.push({ label: t("pageDesigner.resetToDefault", { mode: modeLabel(step.defaultMode ?? "Hidden", "") }), run: () => resetModes(fieldIds), divider: true });
  }
  if (field !== undefined && design?.canWrite) {
    entries.push(
      { label: t("pageDesigner.editFieldMenu"), run: () => void editField(field), divider: entries.length > 0 },
      { label: t("pageDesigner.deleteFieldMenu"), run: () => confirmDeleteField(field) },
    );
    // A value field (not a grid, not files) is written to this process's row of a table in the Post-work of the steps
    // chosen for it (2026-12-01).
    if (!field.parentFieldId && field.dataType !== "Table" && field.dataType !== "Files") {
      const written = writesText(field);
      entries.push({
        label: t("pageDesigner.writeToTableMenu"),
        title: written ? t("pageDesigner.writtenToCap", { where: written }) : t("pageDesigner.writeFieldHint"),
        run: () => openWriteDialog(field),
      });
    }
    // A grid's rows, one table row each (SDK 1.18).
    if (!field.parentFieldId && field.dataType === "Table") {
      const written = writesText(field);
      entries.push({
        label: t("pageDesigner.writeToTableMenu"),
        title: written ? t("pageDesigner.writtenToCap", { where: written }) : t("pageDesigner.writeGridHint"),
        run: () => openGridDialog(field),
      });
    }
    // A record-picking field read-only somewhere gets its value from code (FirstOrDefault).
    const hasValue = (design?.code ?? []).some((c) => c.kind === "FieldDefault" && same(c.name, field.id));
    if (field.dataType === "Reference" && !hasValue) {
      entries.push({
        label: t("pageDesigner.writeValueCode"),
        run: () => void run(() => addFieldDefault(field.id ?? "", scope), t("pageDesigner.valueCodeWritten", { label: field.label ?? "" })),
      });
    }
  }
  // "Go to code" first: the field's code is what a developer looks for most.
  if (field !== undefined && design?.canWrite && (design?.editors ?? []).length > 0) {
    if (entries[0] !== undefined) entries[0].divider = true;
    entries.unshift({ label: t("pageDesigner.goToCode"), run: () => void showFieldCode(x, y, field) });
  }
  entries.push(...extra);
  if (entries.length === 0) return;
  const count = fieldIds.length > 1 ? ` (${t("pageDesigner.fieldCount", { count: fieldIds.length })})` : "";
  const title = step === undefined ? `${t("pageDesigner.allSteps")}${count}` : `${t("pageDesigner.onStep", { step: step.name ?? "" })}${count}`;
  showMenu(x, y, title, entries);
}

// "Go to code": every place the field shows up (its C#, form property, page, script, style); the
// one chosen opens at its line in the editor picked at the top.
async function showFieldCode(x: number, y: number, field: PageDesignFieldDto): Promise<void> {
  hideError();
  try {
    const places = await getFieldCode(field.id ?? "", scope);
    if (places.length === 0) {
      setStatus(t("pageDesigner.noCodeYet", { label: field.label ?? "" }));
      return;
    }
    showMenu(
      x,
      y,
      t("pageDesigner.codeOf", { label: field.label ?? "" }),
      places.map((place) => ({
        label: `${place.kind ?? ""} · ${place.file ?? ""}${place.line ? `:${place.line}` : ""}`,
        run: () => openPlace(place),
      })),
    );
  } catch (error) {
    showError(error);
  }
}

// A place of a "Go to code" list, opened at its line in the editor chosen at the top.
function openPlace(place: FieldCodeDto): void {
  const editor = chosenEditor();
  void openCodeAt(templateId, editor, place.path ?? "", place.line ?? null)
    .then(() => setStatus(t("pageDesigner.openedFileIn", { file: place.file ?? "", editor })))
    .catch(showError);
}

// "Go to code…" on a table's row: each line of the steps' Post-work that writes one of its ready values (read from the code).
function showReadyCode(x: number, y: number, table: ProcessTableDto): void {
  showMenu(
    x,
    y,
    t("pageDesigner.readyValuesOf", { table: table.name ?? "" }),
    (table.readyValues ?? []).flatMap((ready) =>
      (ready.code ?? []).map((place) => ({
        label: `${ready.column ?? ""} · ${place.file ?? ""}${place.line ? `:${place.line}` : ""}`,
        run: () => openPlace(place),
      })),
    ),
  );
}

// Deleting a field asks first. It is soft (stored values stay readable, README decision 8): the
// field leaves the form, every step and every page - the backend takes its place and its style out
// of each page's files (the shared one, each step's own), with the code the designer wrote for it.
// The lines someone wrote that use it (Go to code's "Code" and "Script" places) are named before it
// goes, and what is left of them after (PageDesignDto.codeToFix).
function confirmDeleteField(field: PageDesignFieldDto): void {
  const dialog = element<HTMLDialogElement>("confirm-dialog");
  const form = dialog.querySelector("form")!;
  const errorBox = dialog.querySelector<HTMLElement>("[data-error]")!;
  const text = dialog.querySelector<HTMLElement>("[data-text]")!;
  dialog.querySelector("[data-title]")!.textContent = t("pageDesigner.deleteAsk", { label: field.label ?? "" });
  const written = writesText(field);
  const said = [t("pageDesigner.deleteText"), ...(written ? [t("pageDesigner.deleteWrites", { where: written })] : [])];
  text.textContent = [...said, t("pageDesigner.deleteOtherCode")].join(" ");
  dialog.dataset["field"] = field.id ?? "";
  if (design?.canWrite) {
    void getFieldCode(field.id ?? "", scope)
      .then((places) => {
        const uses = places.filter((p) => p.kind === "Code" || p.kind === "Script").map((p) => `${p.file ?? ""}${p.line ? `:${p.line}` : ""}`);
        if (uses.length > 0 && dialog.open && dialog.dataset["field"] === field.id) {
          text.textContent = [...said, t("pageDesigner.deleteUses", { lines: uses.join(", ") })].join(" ");
        }
      })
      .catch(() => undefined); // the dialog keeps its general sentence
  }
  errorBox.hidden = true;
  dialog.querySelector<HTMLButtonElement>("[data-close]")!.onclick = () => dialog.close();
  form.onsubmit = async (event) => {
    event.preventDefault();
    const wasSaved = !dirty;
    try {
      const next = await deleteField(field.id ?? "", scope);
      const left = next.codeToFix ?? [];
      codeToFix = left.length > 0 ? { label: field.label ?? "", lines: left, kind: "deleted" } : null;
      dialog.close();
      if (wasSaved) {
        render(next, true); // the page as its files are now, the field's place and style out of them
      } else {
        // An unsaved layout stays: the field leaves it here too, with its style, and the next save writes it so.
        const node = placed(field.code ?? "");
        if (node !== undefined) {
          dropStyles(node);
          node.remove();
        }
        render(next, false);
      }
      setStatus(t("pageDesigner.fieldDeleted", { label: field.label ?? "" }));
    } catch (error) {
      errorBox.textContent = errorText(error);
      errorBox.hidden = false;
    }
  };
  dialog.showModal();
}

function showMenu(x: number, y: number, title: string, entries: MenuEntry[]): void {
  const menu = element("page-menu");
  if (menu.hidden) menuReturn = document.activeElement instanceof HTMLElement ? document.activeElement : null;
  menu.replaceChildren(
    textElement("p", title, "context-menu-title"),
    ...entries.flatMap((entry) => {
      const button = textElement("button", entry.label);
      button.type = "button";
      button.setAttribute("role", "menuitem");
      if (entry.title) button.title = entry.title;
      button.addEventListener("click", () => {
        menu.hidden = true;
        entry.run();
      });
      return entry.divider ? [document.createElement("hr"), button] : [button];
    }),
  );
  menu.hidden = false;
  menu.style.left = `${Math.min(x, window.innerWidth - menu.offsetWidth - 8)}px`;
  menu.style.top = `${Math.min(y, window.innerHeight - menu.offsetHeight - 8)}px`;
  menu.querySelector("button")?.focus();
}

// ---- Selection: one field marked on the page and in the list -----------------------------------

// Any element of the page (null: the page itself). Marks in place (no redraw, so a double click lands
// on the same element) and shows its settings. fromList: chosen in the left list, so the page scrolls to it.
function select(node: Element | null, fromList: boolean): void {
  selectedNode = node;
  let box = markSelection();
  // In a tab not shown: its tab is shown first (drawTabs shows the one holding the selection).
  if (box !== null && box.closest("[hidden]") !== null) {
    renderCanvas();
    box = markSelection();
  }
  renderInspector();
  if (box === null) return;
  if (fromList) box.scrollIntoView({ block: "nearest", behavior: "smooth" });
  else if (box.tabIndex >= 0) box.focus({ preventScroll: true });
}

// The selected element's drawn box (and its field in the left list) marked; returns the box.
function markSelection(): HTMLElement | null {
  let found: HTMLElement | null = null;
  for (const box of element("canvas").querySelectorAll<HTMLElement>(SELECTABLE)) {
    const on = selectedNode !== null && nodes.get(box) === selectedNode;
    box.classList.toggle("is-selected", on);
    if (on) found ??= box;
  }
  const code = selectedNode?.matches("bpm-field") ? selectedNode.getAttribute("name") : null;
  for (const item of document.querySelectorAll<HTMLElement>(".palette-field")) item.classList.toggle("is-selected", code !== null && same(item.dataset["field"], code));
  return found;
}

// ---- Settings panel: the selected element's (or the page's) content, text, box, layout ---------

type Kind = "page" | "section" | "tab" | "tabs" | "row" | "field" | "text" | "heading" | "note" | "image" | "link" | "spacer" | "divider" | "list" | "html";

const KIND_LABELS: Record<Kind, TextKey> = {
  page: "pageDesigner.page", section: "pageDesigner.section", tab: "pageDesigner.tab", tabs: "pageDesigner.tabs", row: "pageDesigner.row",
  field: "pageDesigner.field", text: "pageDesigner.text", heading: "pageDesigner.heading", note: "pageDesigner.note", image: "pageDesigner.image",
  link: "pageDesigner.link", spacer: "pageDesigner.spacer", divider: "pageDesigner.divider", list: "pageDesigner.list", html: "pageDesigner.html",
};

// What an element is, in the screens' words ("Section").
function kindLabel(kind: Kind): string {
  return t(KIND_LABELS[kind]);
}
const TEXTUAL = new Set<Kind>(["page", "section", "tab", "row", "field", "text", "heading", "note", "link", "list", "html"]);
const BOXED = new Set<Kind>(["page", "section", "tab", "tabs", "row", "field", "text", "heading", "note", "image", "link", "list", "html"]);

function kindOf(node: Element | null): Kind {
  if (node === null) return "page";
  if (isSection(node)) return node.parentElement?.matches(".bpm-tabs") ? "tab" : "section";
  if (isTabs(node)) return "tabs";
  if (node.matches(".bpm-row")) return "row";
  if (node.matches("bpm-field")) return "field";
  if (node.matches("bpm-list, bpm-tree, bpm-diagram")) return "list";
  if (node.matches("p.bpm-text")) return "text";
  if (node.matches("hr.bpm-divider")) return "divider";
  if (node.matches(".bpm-heading")) return "heading";
  if (node.matches(".bpm-note")) return "note";
  if (node.matches("img.bpm-image")) return "image";
  if (node.matches("a.bpm-link")) return "link";
  if (node.matches(".bpm-spacer")) return "spacer";
  return "html";
}

function renderInspector(): void {
  const panel = element("inspector");
  panel.hidden = !design?.canWrite;
  if (panel.hidden) return;
  if (selectedNode !== null && !draft.content.contains(selectedNode)) selectedNode = null;
  const node = selectedNode;
  const kind = kindOf(node);
  const id = node?.getAttribute("data-bpm-id") ?? null;
  const style = node === null ? styles.get(null) : id ? styles.get(id) : {};
  const set = (key: StyleKey) => (value: string) => setStyle(node, key, value);
  const field = node?.matches("bpm-field") ? fieldNamed(node.getAttribute("name")) : undefined;
  const parts: HTMLElement[] = [textElement("h2", field ? t("pageDesigner.fieldTitle", { label: field.label ?? "" }) : kindLabel(kind), "inspector-title")];

  const content = contentRows(node, kind, field);
  if (content.length > 0) parts.push(group(t("pageDesigner.groupContent"), content));
  if (TEXTUAL.has(kind)) {
    parts.push(
      group(t("pageDesigner.text"), [
        styleRow(node, style, ["color"], t("pageDesigner.colour"), colours(style.color, set("color"))),
        styleRow(node, style, ["size"], t("pageDesigner.size"), slider(node, "size", style.size)),
        styleRow(node, style, ["weight"], t("pageDesigner.weight"), slider(node, "weight", style.weight)),
        styleRow(node, style, ["align"], t("pageDesigner.align"), chips(named(ALIGNS), style.align, set("align"))),
        styleRow(node, style, ["italic"], t("pageDesigner.italic"), chips([{ label: t("pageDesigner.on"), value: "italic" }], style.italic, set("italic"))),
      ]),
    );
  }
  if (BOXED.has(kind)) {
    parts.push(
      group(t("pageDesigner.groupBox"), [
        styleRow(node, style, ["background"], t("pageDesigner.background"), colours(style.background, set("background"))),
        sides(node, "border", t("pageDesigner.borderWidth"), style),
        styleRow(node, style, ["borderColor"], t("pageDesigner.borderColour"), colours(style.borderColor, set("borderColor"))),
        styleRow(node, style, ["radius"], t("pageDesigner.corners"), slider(node, "radius", style.radius)),
        styleRow(node, style, ["shadow"], t("pageDesigner.shadow"), chips(named(SHADOWS), style.shadow, set("shadow"))),
      ]),
    );
  }
  // Spacing: outer (margin) and inner (padding) space, all sides at once or each side.
  const spacing: HTMLElement[] = [];
  if (node !== null) spacing.push(sides(node, "margin", t("pageDesigner.margin"), style));
  spacing.push(sides(node, "padding", t("pageDesigner.padding"), style));
  parts.push(group(t("pageDesigner.groupSpacing"), spacing));

  const layout: HTMLElement[] = [];
  if (node === null) layout.push(styleRow(node, style, ["width"], t("pageDesigner.pageWidth"), slider(node, "width", style.width)));
  else {
    const columns = node.parentElement?.matches(".bpm-grid") ? columnsOf(node.parentElement.parentElement!) : node.parentElement?.matches(".bpm-row") ? columnsOf(node.parentElement) : 1;
    if (columns > 1 && !["spacer", "divider", "row"].includes(kind)) {
      const span = Math.min(Number(node.getAttribute("data-span") ?? "1") || 1, columns);
      const widths = Array.from({ length: columns }, (_, i) => ({ label: t("pageDesigner.columnsWide", { count: i + 1 }), value: String(i + 1) }));
      layout.push(row(t("pageDesigner.width"), chips(widths, String(span), (value) => change(() => setSpan(node, Number(value || "1"))), false)));
    }
  }
  parts.push(group(t("pageDesigner.groupLayout"), layout));

  panel.replaceChildren(...parts);
}

// The element's own settings: what it shows and how it is built.
function contentRows(node: Element | null, kind: Kind, field: PageDesignFieldDto | undefined): HTMLElement[] {
  // The page: its start buttons (2026-12-05).
  if (node === null) return [...buttonsOf(null).map(buttonRow), row(t("pageDesigner.startButtons"), actionButton(t("pageDesigner.addStartButton"), () => void openButtonDialog(null)))];
  const rows = ownContentRows(node, kind, field);
  // A piece: shown or hidden on the chosen step (All steps: right click shows or hides it on every step).
  const step = currentStep();
  if (canHide(node) && step !== undefined) {
    const choices = [{ label: modeLabel("Shown"), value: "Shown" }, { label: modeLabel("Hidden"), value: "Hidden" }];
    const on = hiddenOn(node).includes(step.stepId ?? "") ? "Hidden" : "Shown";
    rows.push(row(t("pageDesigner.onStep", { step: step.name ?? "" }), chips(choices, on, (value) => change(() => setHiddenOn(node, [step.stepId ?? ""], value === "Hidden"), true, true), false)));
  }
  // Taking it off the page (its × on the canvas until 2026-12-02; also its right-click menu and Delete): its fields stay.
  if (design?.canWrite && removable(node)) {
    const remove = actionButton(t("pageDesigner.removeKind", { kind: kindLabel(kind).toLocaleLowerCase(locale()) }), () => change(() => removeNode(node)));
    if (node.querySelector("bpm-field") !== null) remove.title = t("pageDesigner.fieldsStay");
    rows.push(row("", remove));
  }
  return rows;
}

function ownContentRows(node: Element, kind: Kind, field: PageDesignFieldDto | undefined): HTMLElement[] {
  const text = (label: string, value: string, apply: (value: string) => void, multiline = false): HTMLElement => {
    const input = multiline ? document.createElement("textarea") : document.createElement("input");
    if (input instanceof HTMLInputElement) input.type = "text";
    else input.rows = 3;
    input.value = value;
    input.addEventListener("input", () => change(() => apply(input.value), false));
    input.addEventListener("change", () => renderCanvas());
    return row(label, input);
  };
  const columnChips = (target: Element): HTMLElement =>
    row(t("pageDesigner.columns"), chips(["1", "2", "3", "4"].map((n) => ({ label: n, value: n })), String(columnsOf(target)), (value) => change(() => setColumns(target, Number(value || "1"))), false));
  switch (kind) {
    case "section":
    case "tab": {
      const rows = [text(t("pageDesigner.title"), node.querySelector(":scope > .bpm-section-title")?.textContent ?? "", (v) => setTitle(node, v)), columnChips(node)];
      const fold = chips([{ label: t("pageDesigner.collapsible"), value: "on" }], node.hasAttribute("data-collapsible") ? "on" : "", (v) => change(() => node.toggleAttribute("data-collapsible", v === "on")));
      rows.push(row(t("pageDesigner.folding"), fold));
      if (kind === "tab") rows.unshift(text(t("pageDesigner.tabName"), node.getAttribute("data-tab") ?? "", (v) => node.setAttribute("data-tab", v)));
      return rows;
    }
    case "tabs":
      return [row(kindLabel("tabs"), actionButton(t("pageDesigner.addTabLink"), () => addTab(node)))];
    case "row":
      return [columnChips(node)];
    case "field": {
      if (field === undefined) return [];
      const rows = [row(kindLabel("field"), actionButton(t("pageDesigner.editFieldMenu"), () => void editField(field)))];
      // Where the steps' Post-work writes it into this process's row (as the code is now), and the button that changes it.
      const written = writesText(field);
      if (written) rows.push(row(t("pageDesigner.writtenToLabel"), textElement("span", written, "page-hint")));
      if (field.dataType !== "Table" && field.dataType !== "Files") rows.push(row(t("pageDesigner.table"), actionButton(t("pageDesigner.writeToTableMenu"), () => openWriteDialog(field))));
      if (field.dataType === "Table" && !field.parentFieldId) rows.push(row(t("pageDesigner.table"), actionButton(t("pageDesigner.writeToTableMenu"), () => openGridDialog(field))));
      // On a step: its mode there (All steps: right click sets a mode on every step).
      const step = currentStep();
      if (step !== undefined) {
        const modes = ["Hidden", "ReadOnly", "Editable", "Required"].map((m) => ({ label: modeLabel(m), value: m }));
        const changed = (step.changedFields ?? []).includes(field.id ?? "");
        const mode = row(
          t("pageDesigner.onStep", { step: step.name ?? "" }),
          chips(modes, modeOf(field.id ?? ""), (value) => saveModes([field.id ?? ""], value === "Hidden" || !value ? null : value), false),
        );
        rows.push(mode);
        if (changed) rows.push(row("", actionButton(t("pageDesigner.resetToDefault", { mode: modeLabel(step.defaultMode ?? "Hidden", "") }), () => resetModes([field.id ?? ""]))));
      }
      return rows;
    }
    case "text":
      return [text(t("pageDesigner.text"), node.textContent ?? "", (v) => (node.textContent = v), true)];
    case "heading": {
      const level = chips([{ label: t("pageDesigner.large"), value: "h2" }, { label: t("pageDesigner.small"), value: "h3" }], node.localName, (value) => change(() => (selectedNode = retag(node, value || "h3"))), false);
      return [text(t("pageDesigner.text"), node.textContent ?? "", (v) => (node.textContent = v)), row(t("pageDesigner.size"), level)];
    }
    case "note": {
      const tones = Object.entries(NOTE_TONES).map(([value, key]) => ({ label: t(key), value }));
      const tone = ["info", "warning", "success", "error"].find((t) => node.classList.contains(`is-${t}`)) ?? "info";
      return [
        text(t("pageDesigner.text"), node.textContent ?? "", (v) => (node.textContent = v), true),
        row(t("pageDesigner.tone"), chips(tones, tone, (value) => change(() => { node.classList.remove("is-info", "is-warning", "is-success", "is-error"); node.classList.add(`is-${value || "info"}`); }), false)),
      ];
    }
    case "image":
      return [
        text(t("pageDesigner.address"), node.getAttribute("src") ?? "", (v) => node.setAttribute("src", v.trim())),
        text(t("pageDesigner.altText"), node.getAttribute("alt") ?? "", (v) => node.setAttribute("alt", v)),
      ];
    case "link":
      return [
        text(t("pageDesigner.text"), node.textContent ?? "", (v) => (node.textContent = v)),
        text(t("pageDesigner.address"), node.getAttribute("href") ?? "", (v) => node.setAttribute("href", v.trim())),
        row(t("pageDesigner.opens"), chips([{ label: t("pageDesigner.newTab"), value: "_blank" }], node.getAttribute("target") ?? "", (value) => change(() => { if (value) { node.setAttribute("target", "_blank"); node.setAttribute("rel", "noopener"); } else { node.removeAttribute("target"); node.removeAttribute("rel"); } }), false)),
      ];
    case "spacer": {
      const size = ["s", "m", "l"].find((s) => node.classList.contains(`is-${s}`)) ?? "m";
      return [row(t("pageDesigner.height"), chips([{ label: "S", value: "s" }, { label: "M", value: "m" }, { label: "L", value: "l" }], size, (value) => change(() => { node.classList.remove("is-s", "is-m", "is-l"); node.classList.add(`is-${value || "m"}`); }), false))];
    }
    case "list":
      return [
        textElement("p", t("pageDesigner.listRowsFrom", { command: node.getAttribute("command") ?? "", columns: node.getAttribute("labels") ?? node.getAttribute("columns") ?? "" }), "page-hint"),
        row(t("designer.code"), actionButton(t("pageDesigner.openItsCode"), () => openListCode(node))),
        // Its table's columns, order and filter, changed as when it was added (2026-12-06).
        ...(node.matches("bpm-list, bpm-tree") && design?.canWrite
          ? [
              row(t("pageDesigner.shows"), actionButton(t("pageDesigner.editList"), () => void openListEdit(node))),
              row(t("pageDesigner.itsRecords"), actionButton(t("pageDesigner.recordsMenu"), () => void openRecordDialog(node))),
            ]
          : []),
        // A list's row buttons (2026-12-05; a diagram opens its command's first one, as before - nothing to add here).
        ...(node.matches("bpm-list, bpm-tree")
          ? [...buttonsOf(node.getAttribute("command")).map(buttonRow), row(t("pageDesigner.rowButtons"), actionButton(t("pageDesigner.addRowButton"), () => void openButtonDialog(node)))]
          : []),
      ];
    case "html":
      return [textElement("p", t("pageDesigner.htmlHint"), "page-hint")];
    default:
      return [];
  }
}

// A heading's level is its tag: a new element with the same attributes and text takes its place.
function retag(node: Element, tag: string): Element {
  if (node.localName === tag) return node;
  const next = draft.content.ownerDocument.createElement(tag);
  for (const attribute of [...node.attributes]) next.setAttribute(attribute.name, attribute.value);
  next.append(...node.childNodes);
  node.replaceWith(next);
  return next;
}

function group(title: string, rows: HTMLElement[]): HTMLElement {
  const box = document.createElement("details");
  box.className = "inspector-group";
  box.open = true;
  box.append(textElement("summary", title), ...rows);
  return box;
}

function row(label: string, control: HTMLElement): HTMLElement {
  const box = document.createElement("label");
  box.className = "inspector-row";
  box.append(label, control);
  return box;
}

// A style setting's row: its name with a reset (↺) when it has a value, then its control.
function styleRow(node: Element | null, style: Partial<Record<StyleKey, string>>, keys: StyleKey[], label: string, control: HTMLElement): HTMLElement {
  const box = document.createElement("div");
  box.className = "inspector-row";
  box.append(head(label, resetButton(node, style, keys)), control);
  return box;
}

function head(label: string, reset: HTMLElement | null): HTMLElement {
  const line = document.createElement("div");
  line.className = "inspector-row-head";
  line.append(textElement("span", label));
  if (reset !== null) line.append(reset);
  return line;
}

// ↺: takes these settings out of page.css (the element falls back to its default look there).
function resetButton(node: Element | null, style: Partial<Record<StyleKey, string>>, keys: StyleKey[]): HTMLElement | null {
  if (!keys.some((k) => style[k])) return null;
  const button = textElement("button", "↺", "inspector-reset");
  button.type = "button";
  button.title = t("pageDesigner.resetDefault");
  button.setAttribute("aria-label", t("pageDesigner.resetDefault"));
  button.addEventListener("click", (event) => {
    event.preventDefault();
    const id = node === null ? null : node.getAttribute("data-bpm-id");
    if (node !== null && !id) return;
    change(() => keys.forEach((k) => styles.set(id, k, "")));
  });
  return button;
}

// A setting's choices (page-style.ts: their words are text keys) as chips' choices, in the screens' words.
function named(choices: readonly Choice[]): { label: string; value: string }[] {
  return choices.map((choice) => ({ label: t(choice.label), value: choice.value }));
}

// A few choices as buttons (their words as shown); the current one filled. Clicking it again clears it (when clearable).
function chips(choices: readonly { label: string; value: string }[], current: string | undefined, pick: (value: string) => void, clearable = true): HTMLElement {
  const box = document.createElement("div");
  box.className = "inspector-chips";
  for (const choice of choices) {
    const button = textElement("button", choice.label);
    button.type = "button";
    const on = current === choice.value;
    button.classList.toggle("is-on", on);
    button.addEventListener("click", (event) => {
      event.preventDefault();
      pick(on && clearable ? "" : choice.value);
    });
    box.append(button);
  }
  return box;
}

// Each element's margin / padding / border shown "each side" instead of "all sides" (remembered while editing).
const eachSide = new Map<string, boolean>();

// A box's margin, padding or border width: one slider for all four sides, or one per side. It opens
// on "each side" when the sides differ.
function sides(node: Element | null, prefix: SidePrefix, label: string, style: Partial<Record<StyleKey, string>>): HTMLElement {
  const keys = sideKeys(prefix);
  const values = keys.map((k) => style[k]);
  const memory = `${node?.getAttribute("data-bpm-id") ?? "page"}:${prefix}`;
  const each = eachSide.get(memory) ?? !values.every((v) => v === values[0]);
  const box = document.createElement("div");
  box.className = "inspector-row";
  const mode = chips(
    [{ label: t("pageDesigner.allSides"), value: "all" }, { label: t("pageDesigner.eachSide"), value: "each" }],
    each ? "each" : "all",
    (value) => {
      eachSide.set(memory, value === "each");
      renderInspector();
    },
    false,
  );
  box.append(head(label, resetButton(node, style, keys)), mode);
  if (!each) box.append(slider(node, keys, values.find((v) => v) ?? values[0]));
  else
    SIDES.forEach((side, i) => {
      const line = document.createElement("div");
      line.className = "inspector-side";
      line.append(textElement("span", t(SIDE_LABELS[side])), slider(node, [keys[i]!], values[i]));
      box.append(line);
    });
  return box;
}

// A number setting as a slider from 0 (not set); keys: one setting, or several moved together (all
// sides). Dragging shows it on the canvas at once (only the styles are rewritten); letting go saves
// it into the draft like any change.
function slider(node: Element | null, keyOrKeys: StyleKey | StyleKey[], current: string | undefined): HTMLElement {
  const keys = Array.isArray(keyOrKeys) ? keyOrKeys : [keyOrKeys];
  const key = keys[0]!;
  const scale = SCALES[key]!;
  const box = document.createElement("div");
  box.className = "inspector-slider";
  const input = document.createElement("input");
  input.type = "range";
  input.min = String(scale.min);
  input.max = String(scale.max);
  input.step = String(scale.step);
  input.value = String(Math.min(amountOf(current), scale.max));
  const readout = document.createElement("output");
  const show = (): void => {
    readout.textContent = Number(input.value) <= 0 ? (current && amountOf(current) === 0 ? current : "–") : scaled(key, Number(input.value));
  };
  show();
  input.addEventListener("input", () => {
    if (needsLayoutChoice()) {
      input.value = String(Math.min(amountOf(current), scale.max));
      askLayout(() => renderInspector());
      return;
    }
    const id = styleIdOf(node);
    for (const each of keys) styles.set(id, each, scaled(each, Number(input.value)));
    element("canvas-styles").textContent = styles.within(".page-canvas");
    current = scaled(key, Number(input.value));
    show();
  });
  input.addEventListener("change", () => change(() => undefined));
  box.append(input, readout);
  return box;
}

// The element's style id, given the first time it is styled (the canvas box is redrawn to carry it).
function styleIdOf(node: Element | null): string | null {
  if (node === null) return null;
  let id = node.getAttribute("data-bpm-id");
  if (!id) {
    // Not an id of the page, nor one page.css still has a rule for (written by hand, or left from before): that rule would
    // style this element.
    id = newStyleId((candidate) => draft.content.querySelector(`[data-bpm-id="${candidate}"]`) !== null || styles.has(candidate));
    node.setAttribute("data-bpm-id", id);
    dirty = true;
    renderCanvas();
  }
  return id;
}

// The product's colours as swatches (written as var(--...)), a free colour, and "none".
function colours(current: string | undefined, pick: (value: string) => void): HTMLElement {
  const box = document.createElement("div");
  box.className = "inspector-swatches";
  for (const colour of PALETTE) {
    const swatch = document.createElement("button");
    swatch.type = "button";
    swatch.title = t(colour.label);
    swatch.setAttribute("aria-label", t(colour.label));
    swatch.style.background = colour.value;
    swatch.classList.toggle("is-on", current === colour.value);
    swatch.addEventListener("click", (event) => {
      event.preventDefault();
      pick(current === colour.value ? "" : colour.value);
    });
    box.append(swatch);
  }
  const free = document.createElement("input");
  free.type = "color";
  free.title = t("pageDesigner.anyColour");
  // The picker starts on the chosen colour, or on the product's blue (tokens.css; a colour input takes only #rrggbb).
  free.value = current?.startsWith("#") ? current : getComputedStyle(document.documentElement).getPropertyValue("--color-cobalt").trim();
  free.addEventListener("change", () => pick(free.value));
  const none = textElement("button", "–");
  none.type = "button";
  none.title = t("pageDesigner.noColour");
  none.addEventListener("click", (event) => {
    event.preventDefault();
    pick("");
  });
  box.append(free, none);
  return box;
}

function actionButton(label: string, act: () => void): HTMLButtonElement {
  const button = textElement("button", label, "btn-secondary");
  button.type = "button";
  button.addEventListener("click", (event) => {
    event.preventDefault();
    act();
  });
  return button;
}

// A setting changed: the element gets a style id the first time (data-bpm-id in page.html), the
// rule goes into the designer's block of page.css, the canvas shows it at once.
function setStyle(node: Element | null, key: StyleKey, value: string): void {
  change(() => styles.set(styleIdOf(node), key, value));
}

// ---- Preview: the page as people will see it (the draft HTML and CSS, the shown step's modes) ----

function renderPreview(): void {
  const preview = element("preview");
  element("canvas").hidden = previewing;
  preview.hidden = !previewing;
  const toggle = element<HTMLButtonElement>("preview-toggle");
  toggle.setAttribute("aria-pressed", String(previewing));
  toggle.textContent = previewing ? t("pageDesigner.backToDesign") : t("pageDesigner.preview");
  // Out of the page while it is not shown: its page.css (a <style> for the whole document) would reach the canvas's page.
  if (!previewing) {
    preview.replaceChildren();
    return;
  }
  const page = draft.content.cloneNode(true) as DocumentFragment;
  const shown: PageFieldDto[] = [];
  forStep(page); // as the backend sends it for the step; <bpm-page> leaves out what is then empty
  for (const control of page.querySelectorAll("bpm-field")) {
    const field = fieldNamed(control.getAttribute("name"));
    if (field === undefined) continue;
    control.setAttribute("field", field.id ?? "");
    shown.push(pageField(field, shownMode(field)));
  }
  const holder = document.createElement("div");
  holder.append(page);
  const view = document.createElement("bpm-page") as PageView;
  view.model = { page: { html: holder.innerHTML }, fields: shown, canEdit: true, css: styles.toString() } as PageModel;
  for (const control of view.querySelectorAll<FormField>("bpm-field")) {
    const field = topFields().find((f) => f.id === control.fieldId);
    if (field !== undefined) personPlaceholder(control, field);
  }
  // A list's row buttons (2026-12-05): no command runs here, so after <bpm-page> drew its lists (its own microtask, queued first) a
  // tree with buttons is drawn as the canvas draws it - one row with no values carrying them -, inert: no address to follow.
  queueMicrotask(() => {
    for (const tree of view.querySelectorAll("bpm-tree")) {
      const buttons = rowButtons(tree);
      if (buttons.length === 0) continue;
      drawWithoutRows(tree, buttons);
      tree.inert = true;
    }
  });
  // On the same sheet as the canvas: the task page shows a page in its card - its start buttons above it.
  const sheet = document.createElement("div");
  sheet.className = "page-sheet";
  sheet.append(...startButtonsBar(), view);
  preview.replaceChildren(sheet);
}

// ---- Fields ----------------------------------------------------------------------------------

function topFields(): PageDesignFieldDto[] {
  return (design?.fields ?? []).filter((f) => !f.parentFieldId);
}

function fieldNamed(name: string | null): PageDesignFieldDto | undefined {
  return topFields().find((f) => same(f.code, name));
}

function same(a: string | null | undefined, b: string | null | undefined): boolean {
  return (a ?? "").toLowerCase() === (b ?? "").toLowerCase();
}

async function editField(field: PageDesignFieldDto | null): Promise<void> {
  const dialog = element<HTMLDialogElement>("field-dialog");
  const form = dialog.querySelector("form")!;
  const input = (name: string): HTMLInputElement | HTMLSelectElement => form.elements.namedItem(name) as HTMLInputElement | HTMLSelectElement;
  const errorBox = dialog.querySelector<HTMLElement>("[data-error]")!;
  const remove = dialog.querySelector<HTMLButtonElement>("[data-delete]")!;
  dialog.querySelector("[data-title]")!.textContent = field ? t("pageDesigner.editFieldTitle") : t("pageDesigner.newField");
  input("label").value = field?.label ?? "";
  dialog.querySelector<HTMLElement>("[data-code]")!.hidden = field === null;
  dialog.querySelector("[data-code-name]")!.textContent = field?.code ?? "";
  const type = input("dataType") as HTMLSelectElement;
  type.replaceChildren(...(design?.dataTypes ?? []).map((dataType) => new Option(typeName(dataType) ?? dataType, dataType)));
  type.value = field?.dataType ?? "Text";
  type.disabled = Boolean(field?.inUse);
  dialog.querySelector<HTMLElement>("[data-in-use]")!.hidden = !field?.inUse;
  remove.hidden = field === null;
  errorBox.hidden = true;
  renderColumns(field);

  const close = (): void => dialog.close();
  dialog.querySelector<HTMLButtonElement>("[data-close]")!.onclick = close;
  // Deleting asks first (the same way as from the right-click menu); an edited field stays where it is.
  remove.onclick = () => {
    close();
    confirmDeleteField(field!);
  };
  form.onsubmit = (event) => {
    event.preventDefault();
    const body = { label: input("label").value.trim(), dataType: type.value };
    void submitField(
      () => (field ? updateField(field.id ?? "", scope, body) : addField(templateId, scope, body)),
      () => false,
    );
  };

  // after: brings the draft in line with the change; true when it changed the draft.
  async function submitField(send: () => Promise<PageDesignDto>, after: (next: PageDesignDto) => boolean | void): Promise<void> {
    try {
      const next = await send();
      if (after(next)) dirty = true;
      render(next, false, true);
      setStatus(dirty ? t("pageDesigner.fieldSavedKeepPlace") : t("pageDesigner.fieldSaved"));
      close();
    } catch (error) {
      errorBox.textContent = errorText(error);
      errorBox.hidden = false;
    }
  }

  // A saved Table field lists its columns: add one, edit one (click), delete one (x). Each is saved at once. A new Dropdown
  // column (2026-12-04) asks what the Dropdown dialog asks - Records from, Shown by - and the backend writes its choices; an
  // existing column does not become one, nor stops being one, here (its choices' code is written when it is added).
  function renderColumns(table: PageDesignFieldDto | null): void {
    const block = dialog.querySelector<HTMLElement>("[data-columns]")!;
    block.hidden = table === null || table.dataType !== "Table";
    if (block.hidden) return;
    const label = block.querySelector<HTMLInputElement>("[data-column-label]")!;
    const type = block.querySelector<HTMLSelectElement>("[data-column-type]")!;
    const saveColumn = block.querySelector<HTMLButtonElement>("[data-column-save]")!;
    const pick = block.querySelector<HTMLElement>("[data-column-pick]")!;
    const records = block.querySelector<HTMLSelectElement>("[data-column-table]")!;
    type.replaceChildren(...(design?.columnTypes ?? []).map((t) => new Option(columnTypeLabel(t), t)));
    const tables = (design?.dataTables ?? []).filter((t) => t.hasId);
    fillRecordsFrom(records, tables);
    let text: ReturnType<typeof option>[] = [];
    const showText = (): void => {
      text = shownBy(tables.find((t) => t.name === records.value));
      block.querySelector("[data-column-text]")!.replaceChildren(...text.map((t) => t.row));
    };
    records.onchange = showText;
    showText();
    let editing: PageDesignFieldDto | null = null;
    const showPick = (): void => {
      pick.hidden = editing !== null || type.value !== "Reference";
    };
    type.onchange = showPick;
    const reset = (): void => {
      editing = null;
      label.value = "";
      type.value = "Text";
      type.disabled = false;
      type.title = "";
      for (const choice of type.options) choice.disabled = false;
      saveColumn.textContent = t("pageDesigner.addColumn");
      showPick();
    };
    const columns = (design?.fields ?? []).filter((f) => f.parentFieldId === table!.id);
    block.querySelector("[data-column-list]")!.replaceChildren(
      ...columns.map((column) => {
        const item = document.createElement("li");
        item.className = "palette-item";
        item.title = column.picksFrom ? t("pageDesigner.clickToEditFrom", { table: column.picksFrom }) : t("pageDesigner.clickToEdit");
        item.append(textElement("span", column.label ?? "", "palette-label"), textElement("span", columnTypeLabel(column.dataType), "palette-type"));
        const drop = textElement("button", "×", "page-remove");
        drop.type = "button";
        drop.title = t("pageDesigner.deleteColumn");
        drop.addEventListener("click", (event) => {
          event.stopPropagation();
          void columnChange(() => deleteField(column.id ?? "", scope));
        });
        item.append(drop);
        item.addEventListener("click", () => {
          editing = column;
          label.value = column.label ?? "";
          type.value = column.dataType ?? "Text";
          const dropdown = column.dataType === "Reference";
          type.disabled = Boolean(column.inUse) || dropdown;
          type.title = dropdown ? t("pageDesigner.dropdownStays") : "";
          for (const choice of type.options) choice.disabled = !dropdown && choice.value === "Reference";
          saveColumn.textContent = t("pageDesigner.saveColumn");
          showPick();
          label.focus();
        });
        return item;
      }),
    );
    reset();
    saveColumn.onclick = () => {
      const body = { label: label.value.trim(), dataType: type.value, parentFieldId: table!.id ?? null };
      if (editing === null && type.value === "Reference") {
        const shown = text.filter((t) => t.check.checked).map((t) => t.name);
        void columnChange(() => addColumnPicker(table!.id ?? "", scope, { table: records.value, label: body.label, textColumns: shown, fills: null }), t("pageDesigner.columnChoicesWritten"));
        return;
      }
      void columnChange(() => (editing ? updateField(editing.id ?? "", scope, body) : addField(templateId, scope, body)));
    };

    async function columnChange(send: () => Promise<PageDesignDto>, done = t("pageDesigner.columnsSaved")): Promise<void> {
      try {
        render(await send(), false);
        errorBox.hidden = true;
        renderColumns((design?.fields ?? []).find((f) => f.id === table!.id) ?? null);
        setStatus(done);
      } catch (error) {
        errorBox.textContent = errorText(error);
        errorBox.hidden = false;
      }
    }
  }
  dialog.showModal();
  (input("label") as HTMLInputElement).select();
}

// ---- Buttons that start another process (2026-12-05) ----------------------------------------------
//
// A list's row buttons ([RowAction] on its command) and the page's start buttons ([StartButton] on the process class), as the code
// has them (PageDesignDto.buttons, read from it): added and taken out here, written by the backend. They draw as the product draws
// them - a <bpm-tree>'s on each row (a <bpm-list> draws none: a list given a row button becomes a tree), the start buttons at the
// right of the page's header -, on the canvas and in Preview a tree's on one row with no values. A task's page has no row buttons.

/** A select's value for "The row's record" (a row button's fill of a Dropdown): no row property is named so. */
const ROW_RECORD = "*record";

/** The buttons of a list's command (command null: the page's start buttons), as the code has them. */
function buttonsOf(command: string | null): PageButtonDto[] {
  return (design?.buttons ?? []).filter((b) => (command === null ? !b.command : Boolean(b.command) && same(b.command, command)));
}

/** The labels of the row buttons a list draws here: a <bpm-tree>'s, on a page a start form shows (All steps, the Start step). */
function rowButtons(list: Element): string[] {
  if (!list.matches("bpm-tree") || currentStep()?.stepType === "Task") return [];
  return buttonsOf(list.getAttribute("command") ?? "").map((b) => b.label ?? "");
}

/** The page's start buttons as the start and task pages draw them at the right of their header (task.ts): above the page, inert. */
function startButtonsBar(): HTMLElement[] {
  const buttons = buttonsOf(null);
  if (buttons.length === 0) return [];
  const bar = document.createElement("div");
  bar.className = "page-header-side page-start-buttons";
  bar.inert = true;
  bar.append(...buttons.map((b) => textElement("a", b.label ?? "", "btn-secondary")));
  return [bar];
}

// A list's menu: add a row button, take one out.
function rowButtonEntries(list: Element): MenuEntry[] {
  return [
    { label: t("pageDesigner.addRowButton"), run: () => void openButtonDialog(list) },
    ...buttonsOf(list.getAttribute("command") ?? "").map((b) => ({ label: t("pageDesigner.removeButton", { label: b.label ?? "" }), run: () => takeOutButton(b) })),
  ];
}

// A button in Settings: its label and the process it starts; Go to code (its line) and Remove.
function buttonRow(button: PageButtonDto): HTMLElement {
  const box = document.createElement("div");
  box.className = "inspector-row";
  const actions = document.createElement("div");
  actions.className = "inspector-chips";
  const go = textElement("button", t("pageDesigner.goToCodeButton"));
  go.type = "button";
  go.addEventListener("click", () => openPlace({ kind: "Code", file: button.file, path: button.path, line: button.line }));
  const remove = textElement("button", t("common.remove"));
  remove.type = "button";
  remove.addEventListener("click", () => takeOutButton(button));
  actions.append(go, remove);
  box.append(textElement("span", t("pageDesigner.buttonStarts", { label: button.label ?? "", process: button.process ?? "" })), actions);
  return box;
}

// Takes a button out of the code (the backend refuses one changed by hand, naming its line).
function takeOutButton(button: PageButtonDto): void {
  void run(() => removeButton(templateId, scope, button.command ?? null, button.label ?? ""), t("pageDesigner.buttonTakenOut", { label: button.label ?? "" }));
}

// "Add a row button…" (list: its command gets a [RowAction]) or "Add a start button…" (list null: the process class gets a [StartButton]):
// the process it starts - one the developer may design whose code runs -, its label (Edit; New <process>) and what fills each field of
// that process's start form: from the row (a Dropdown: the row's record - chosen at first where it picks from the list's table -,
// another field: one of the row's values) or from this page's fields of the same type.
async function openButtonDialog(list: Element | null): Promise<void> {
  const command = list?.getAttribute("command") ?? null;
  let choices: ButtonChoicesDto;
  try {
    choices = await getButtonChoices(templateId, command);
  } catch (error) {
    showError(error);
    return;
  }
  const processes = choices.processes ?? [];
  const dialog = element<HTMLDialogElement>("button-dialog");
  const form = dialog.querySelector("form")!;
  const errorBox = dialog.querySelector<HTMLElement>("[data-error]")!;
  const process = form.elements.namedItem("process") as HTMLSelectElement;
  const label = form.elements.namedItem("label") as HTMLInputElement;
  dialog.querySelector("[data-title]")!.textContent = list ? t("pageDesigner.addRowButtonTitle") : t("pageDesigner.addStartButtonTitle");
  dialog.querySelector("[data-text]")!.textContent = list ? t("pageDesigner.rowButtonText") : t("pageDesigner.startButtonText");
  process.replaceChildren(...processes.map((p) => new Option(p.name ?? "", p.id ?? "")));
  errorBox.hidden = true;
  // The row's values: its Id and the list's columns.
  const columns = [...new Set(["Id", ...(list?.getAttribute("columns") ?? "").split(",").map((c) => c.trim()).filter(Boolean)])];
  let typed = false;
  label.value = list ? "Edit" : "";
  label.oninput = () => (typed = true);
  let fills: { field: string; from: HTMLSelectElement; line: HTMLLIElement }[] = [];
  const show = (): void => {
    const chosen = processes.find((p) => p.id === process.value);
    if (!list && !typed) label.value = chosen ? `New ${chosen.name ?? ""}` : "";
    fills = (chosen?.fields ?? []).map((f) => {
      const from = document.createElement("select");
      from.setAttribute("aria-label", t("pageDesigner.whatFills", { field: f.label ?? "" }));
      from.append(new Option(t("pageDesigner.notFilled"), ""));
      if (list && f.dataType === "Reference") {
        if (!f.picksFrom || !choices.table || f.picksFrom === choices.table) from.append(new Option(t("pageDesigner.rowRecord"), ROW_RECORD));
        if (f.picksFrom && f.picksFrom === choices.table) from.value = ROW_RECORD;
      } else if (list) {
        from.append(...columns.map((c) => new Option(t("pageDesigner.rowValue", { column: c }), c)));
      } else {
        from.append(...topFields().filter((t) => t.dataType === f.dataType).map((t) => new Option(t.label ?? "", t.code ?? "")));
      }
      const line = document.createElement("li");
      line.append(textElement("span", f.label ?? ""), from);
      return { field: f.code ?? "", from, line };
    });
    dialog.querySelector("[data-fills]")!.replaceChildren(...(fills.length > 0 ? fills.map((f) => f.line) : [textElement("li", t("pageDesigner.nothingToFill"), "page-hint")]));
  };
  process.onchange = show;
  show();

  dialog.querySelector<HTMLButtonElement>("[data-close]")!.onclick = () => dialog.close();
  form.onsubmit = (event) => {
    event.preventDefault();
    void submit();
  };
  dialog.showModal();
  process.focus();

  async function submit(): Promise<void> {
    const body = {
      processId: process.value || null,
      label: label.value.trim(),
      fills: fills
        .filter((f) => f.from.value)
        .map((f) => (f.from.value === ROW_RECORD ? { field: f.field, from: null, record: true } : { field: f.field, from: f.from.value, record: false })),
    };
    try {
      const next = list !== null ? await addRowButton(templateId, scope, command ?? "", body) : await addStartButton(templateId, scope, body);
      dialog.close();
      render(next, false);
      // A <bpm-list> draws no row buttons: the list becomes a <bpm-tree>, the way a list with row buttons is written (then saved).
      const lists = list !== null ? [...draft.content.querySelectorAll("bpm-list")].filter((l) => same(l.getAttribute("command"), command)) : [];
      if (lists.length > 0) change(() => (selectedNode = lists.map((l) => retag(l, "bpm-tree"))[0] ?? selectedNode));
      setStatus(lists.length > 0 ? `${t("pageDesigner.buttonWritten")} · ${t("pageDesigner.savePageShort")}` : t("pageDesigner.buttonWritten"));
    } catch (error) {
      errorBox.textContent = errorText(error);
      errorBox.hidden = false;
    }
  }
}

// ---- Data dropped on the page -------------------------------------------------------------------

// A table was dropped: ask what to make of it, let the backend write the fields and the C#, then put
// what was made (the new fields, or a <bpm-list>) where the table was dropped.
// "Pick from a list" / "List of records" dropped on the page: first whose records (this process's
// tables first, then the shared modules', then the product's), then what the field or list shows. The backend writes the code.
// edit (2026-12-06, "Edit list…"): the same dialog for a list on the page - its table and name stay, its order, filter and related
// columns come as the code has them now, ticked what the list shows (shown: its columns attribute), and are written again; nothing is
// placed (place null).
async function addData(mode: "pick" | "list", place: Place | null, edit?: { command: string; settings: ListSettingsDto; shown: string[] }): Promise<void> {
  const offered = (design?.dataTables ?? []).filter((t) => mode === "list" || t.hasId);
  const tables = edit ? offered.filter((t) => t.name === edit.settings.table) : offered;
  if (tables.length === 0) {
    if (edit) showError(new Error(t("pageDesigner.tableNotOffered", { table: edit.settings.table ?? "" })));
    return;
  }
  const dialog = element<HTMLDialogElement>("data-dialog");
  const form = dialog.querySelector("form")!;
  const errorBox = dialog.querySelector<HTMLElement>("[data-error]")!;
  const control = <T extends HTMLElement>(name: string): T => form.elements.namedItem(name) as unknown as T;
  dialog.querySelector("[data-title]")!.textContent = edit ? t("pageDesigner.editListTitle") : mode === "pick" ? t("pageDesigner.pickFromList") : t("pageDesigner.listOfRecords");
  dialog.querySelector<HTMLElement>("[data-pick]")!.hidden = mode !== "pick";
  dialog.querySelector<HTMLElement>("[data-list]")!.hidden = mode !== "list";
  form.querySelector<HTMLButtonElement>('button[type="submit"]')!.textContent = edit ? t("common.save") : t("common.add");
  errorBox.hidden = true;

  const source = control<HTMLSelectElement>("table");
  fillRecordsFrom(source, tables);
  source.disabled = edit !== undefined;
  control<HTMLInputElement>("name").readOnly = edit !== undefined;

  let table = tables[0]!;
  let text: ReturnType<typeof option>[] = [];
  let fills: { column: string; check: HTMLInputElement; target: HTMLSelectElement; row: HTMLLIElement }[] = [];
  let shown: ReturnType<typeof option>[] = [];
  // A list's related columns (2026-12-06): a column of the table an Id column points to, read in the list's query (the Id stays).
  let related: { column: string; shows: string; name: string; check: HTMLInputElement; row: HTMLLIElement }[] = [];
  const orderBy = control<HTMLSelectElement>("orderBy");
  const filterColumn = control<HTMLSelectElement>("filterColumn");
  const filterBy = control<HTMLSelectElement>("filterBy");

  // What the chosen table offers: what a record is shown by, what it fills; a list's columns, order, filter.
  const fill = (): void => {
    table = tables.find((t) => t.name === source.value) ?? tables[0]!;
    const columns = table.columns ?? [];
    const defaults = table.defaultText ?? [];
    control<HTMLInputElement>("label").value = table.name ?? "";
    text = shownBy(table);
    dialog.querySelector("[data-text]")!.replaceChildren(...text.map((t) => t.row));
    fills = columns
      .filter((c) => c.fieldType && c.name !== "Id")
      .map((c) => {
        const choice = option(c.name ?? "", false);
        const target = document.createElement("select");
        target.setAttribute("aria-label", t("pageDesigner.fieldFills", { column: c.name ?? "" }));
        target.append(
          new Option(t("pageDesigner.newField"), ""),
          ...topFields()
            .filter((f) => fitsField(f.dataType, c.fieldType))
            .map((f) => new Option(f.label ?? "", f.id ?? "")),
        );
        choice.row.append(target);
        return { column: c.name ?? "", check: choice.check, target, row: choice.row };
      });
    dialog.querySelector("[data-fills]")!.replaceChildren(...(fills.length > 0 ? fills.map((f) => f.row) : [textElement("li", t("pageDesigner.nothingToFill"), "page-hint")]));
    control<HTMLInputElement>("name").value = `${(table.name ?? "list").charAt(0).toLowerCase()}${(table.name ?? "list").slice(1)}List`;
    // Ticked at first: the columns a record reads as, or the first few - not the ones every table has (IsDeleted and the times).
    const plain = (c: DataColumnDto): boolean => !c.isGuid && columns.indexOf(c) <= 4 && !EVERY_TABLE.some((e) => e.name === c.name);
    shown = columns.filter((c) => c.name !== "Id").map((c) => option(c.name ?? "", defaults.includes(c.name ?? "") || plain(c)));
    related = columns
      .filter((c) => c.name !== "Id" && c.references)
      .flatMap((c) =>
        ((design?.dataTables ?? []).find((t) => t.name === c.references)?.columns ?? [])
          .filter((t) => t.name !== "Id")
          .map((t) => {
            const item = option(t.name ?? "", false);
            const name = edit?.settings.related?.find((r) => r.column === c.name && r.shows === t.name)?.name ?? relatedName(c.name ?? "", t.name ?? "");
            return { column: c.name ?? "", shows: t.name ?? "", name, check: item.check, row: item.row };
          }),
      );
    // Under an Id column, folded: "Also show from LeaveTypes" and that table's columns.
    const fold = (column: string): HTMLLIElement[] => {
      const mine = related.filter((r) => r.column === column);
      if (mine.length === 0) return [];
      const list = document.createElement("ul");
      list.className = "data-options";
      list.append(...mine.map((r) => r.row));
      const box = document.createElement("details");
      box.className = "data-related";
      box.append(textElement("summary", t("pageDesigner.alsoShowFrom", { table: columns.find((c) => c.name === column)?.references ?? "" })), list);
      const row = document.createElement("li");
      row.append(box);
      return [row];
    };
    dialog.querySelector("[data-columns]")!.replaceChildren(...shown.flatMap((s) => [s.row, ...fold(s.name)]));
    orderBy.replaceChildren(new Option(t("pageDesigner.asStored"), ""), ...columns.map((c) => new Option(c.name ?? "", c.name ?? "")));
    filterColumn.replaceChildren(new Option(t("pageDesigner.allRows"), ""), ...columns.filter((c) => c.isGuid && c.name !== "Id").map((c) => new Option(c.name ?? "", c.name ?? "")));
  };
  fill();
  // A Dropdown's record Id goes only into a column that points to the table it picks from (2026-12-01).
  const write = mountWrite(dialog.querySelector<HTMLElement>("[data-pick] [data-write]")!, () => "Reference", false, () => source.value || null);
  source.onchange = () => {
    fill();
    write.fit();
  };
  filterBy.replaceChildren(
    new Option(t("pageDesigner.filterInitiator"), "Initiator"),
    new Option(t("pageDesigner.filterActor"), "Actor"),
    ...topFields()
      .filter((f) => f.dataType === "Reference")
      .map((f) => new Option(t("pageDesigner.chosenIn", { label: f.label ?? "" }), f.code ?? "")),
  );
  control<HTMLInputElement>("descending").checked = edit?.settings.descending ?? false;
  if (edit) {
    // What the list shows now (its columns on the page; without them what its code holds), its order and filter as its code has them.
    const settings = edit.settings;
    const visible = edit.shown.length > 0 ? edit.shown : [...(settings.columns ?? []), ...(settings.related ?? []).map((r) => r.name ?? "")];
    control<HTMLInputElement>("name").value = edit.command;
    for (const s of shown) s.check.checked = visible.some((c) => same(c, s.name));
    for (const r of related) {
      r.check.checked = (settings.related ?? []).some((had) => had.name === r.name) && visible.some((c) => same(c, r.name));
      if (r.check.checked) r.check.closest("details")!.open = true;
    }
    orderBy.value = settings.orderBy ?? "";
    filterColumn.value = settings.filterColumn ?? "";
    if (settings.filterBy) filterBy.value = settings.filterBy;
  }

  dialog.querySelector<HTMLButtonElement>("[data-close]")!.onclick = () => dialog.close();
  form.onsubmit = (event) => {
    event.preventDefault();
    void (mode === "pick" ? submitPick() : submitList());
  };
  dialog.showModal();
  source.focus();

  async function submitPick(): Promise<void> {
    const before = new Set((design?.fields ?? []).map((f) => f.id));
    const written = write.value();
    await submit(
      () =>
        addPicker(templateId, scope, {
          table: table!.name ?? "",
          label: control<HTMLInputElement>("label").value.trim(),
          textColumns: text.filter((t) => t.check.checked).map((t) => t.name),
          fills: fills.filter((f) => f.check.checked).map((f) => ({ column: f.column, fieldId: f.target.value || null, newLabel: words(f.column) })),
          write: written,
        }),
      (next) => (next.fields ?? []).filter((f) => !f.parentFieldId && !before.has(f.id)).map((f) => newField(f.code ?? "")),
      t("pageDesigner.fieldChoicesWritten"),
      (written?.steps ?? []).slice(1),
    );
  }

  async function submitList(): Promise<void> {
    const ticked = related.filter((r) => r.check.checked);
    // What the list shows, in the dialog's order: each column, then the related columns read by it.
    const chosen = shown.flatMap((s) => [...(s.check.checked ? [s.name] : []), ...ticked.filter((r) => r.column === s.name).map((r) => r.name)]);
    const name = control<HTMLInputElement>("name").value.trim();
    const body = {
      table: table!.name ?? "",
      name,
      columns: shown.filter((s) => s.check.checked).map((s) => s.name),
      related: ticked.map((r) => ({ column: r.column, shows: r.shows, name: r.name })),
      orderBy: orderBy.value || null,
      descending: control<HTMLInputElement>("descending").checked,
      filterColumn: filterColumn.value || null,
      filterBy: filterColumn.value ? filterBy.value : null,
    };
    if (edit) {
      // The command written again; the page's lists of that command take the columns (then the page is saved).
      try {
        const next = await editList(templateId, scope, edit.command, body);
        dialog.close();
        render(next, false);
        const lists = [...draft.content.querySelectorAll("bpm-list, bpm-tree")].filter((l) => same(l.getAttribute("command"), edit.command));
        if (lists.length > 0) change(() => lists.forEach((l) => showColumns(l, chosen)));
        setStatus(lists.length > 0 ? `${t("pageDesigner.listWritten")} · ${t("pageDesigner.savePageShort")}` : t("pageDesigner.listWritten"));
      } catch (error) {
        errorBox.textContent = errorText(error);
        errorBox.hidden = false;
      }
      return;
    }
    await submit(
      () => addList(templateId, scope, body),
      () => {
        const list = markup("<bpm-list></bpm-list>");
        list.setAttribute("command", name);
        list.setAttribute("columns", chosen.join(","));
        list.setAttribute("labels", chosen.map(words).join(","));
        return [list];
      },
      `${t("pageDesigner.listWritten")} · ${t("pageDesigner.savePageShort")}`,
    );
  }

  // send: the backend writes; made: what goes on the page (the draft), where the table was dropped. others: the ticked steps
  // besides the first, whose Post-work the backend opened when it wrote "Write to a table"'s code (openedText).
  async function submit(send: () => Promise<PageDesignDto>, made: (next: PageDesignDto) => Element[], done: string, others: string[] = []): Promise<void> {
    try {
      const next = await send();
      const nodesMade = made(next);
      change(() => place?.(nodesMade), false);
      render(next, false, true);
      setStatus(done + openedText(next, others));
      dialog.close();
    } catch (error) {
      errorBox.textContent = errorText(error);
      errorBox.hidden = false;
    }
  }
}

// "Records from" (the Dropdown dialog, a grid's Dropdown column - 2026-12-04): this process's tables first, then the other
// processes' (2026-12-06), the shared modules', the product's (people are its User); chosen at first the process's first table,
// else User.
function fillRecordsFrom(select: HTMLSelectElement, tables: DataTableDto[]): void {
  const group = (label: string, list: DataTableDto[]): HTMLOptGroupElement => {
    const box = document.createElement("optgroup");
    box.label = label;
    box.append(...list.map((t) => new Option(tableLabel(t), t.name ?? "")));
    return box;
  };
  const own = tables.filter((t) => t.isOwn);
  const other = tables.filter((t) => t.process);
  const shared = tables.filter((t) => t.isShared);
  select.replaceChildren(
    ...(own.length > 0 ? [group(t("pageDesigner.thisProcess"), own)] : []),
    ...(other.length > 0 ? [group(t("pageDesigner.otherProcesses"), other)] : []),
    ...(shared.length > 0 ? [group(t("pageDesigner.sharedTables"), shared)] : []),
    group(t("pageDesigner.productTables"), tables.filter(isProductTable)),
  );
  select.value = (own[0] ?? tables.find((t) => t.name === "User") ?? tables[0])?.name ?? "";
}

// "Shown by": a record's text columns as checkbox rows, ticked at first the ones it reads as (DataTableDto.defaultText).
function shownBy(table: DataTableDto | undefined): ReturnType<typeof option>[] {
  const defaults = table?.defaultText ?? [];
  return (table?.columns ?? []).filter((c) => c.isText).map((c) => option(c.name ?? "", defaults.includes(c.name ?? "")));
}

// A column type as the grid's column list names it: a Reference column is a Dropdown, as the Add list's Dropdown.
function columnTypeLabel(type: string | null | undefined): string {
  return type === "Reference" ? t("pageDesigner.dropdown") : typeName(type ?? "") ?? type ?? "";
}

// A checkbox row of the data dialog.
function option(name: string, checked: boolean): { name: string; check: HTMLInputElement; row: HTMLLIElement } {
  const row = document.createElement("li");
  const label = document.createElement("label");
  const check = document.createElement("input");
  check.type = "checkbox";
  check.checked = checked;
  label.append(check, ` ${name}`);
  row.append(label);
  return { name, check, row };
}

// "InitiatorUserId" -> "Initiator user id": a column name as a label.
function words(name: string): string {
  const spaced = name.replace(/([a-z0-9])([A-Z])/g, "$1 $2").toLowerCase();
  return spaced.charAt(0).toUpperCase() + spaced.slice(1);
}

// ---- Toolbar ---------------------------------------------------------------------------------

function wire(): void {
  wireDragging();
  element("add-field").addEventListener("click", (event) => {
    event.preventDefault(); // in the section's title: adds, does not open or close it
    void editField(null);
  });
  // The Add list's search: what is typed, anywhere in an item's name (or in the words an item has for it, data-search: the
  // person pieces are found by "person" too).
  element("add-search").addEventListener("input", () => {
    const typed = element<HTMLInputElement>("add-search").value.trim().toLowerCase();
    for (const item of document.querySelectorAll<HTMLElement>("#add-list > li")) {
      const words = `${item.textContent ?? ""} ${item.dataset["search"] ?? ""}`.toLowerCase();
      item.classList.toggle("is-filtered", typed !== "" && !words.includes(typed));
    }
  });
  element("add-table").addEventListener("click", (event) => {
    event.preventDefault();
    openTableDialog();
  });
  element("code-state").addEventListener("code-ran", () => void readAfterCompile());
  // Save version (the same as in the flow designer): the screen loads again after it.
  element("save-version").addEventListener("version-saved", (event) =>
    void run(() => getPageDesign(templateId, scope), (event as CustomEvent<VersionSaved>).detail.used ? t("designer.versionSavedUsed") : t("designer.versionSaved"), true),
  );
  element("save-page").addEventListener("click", () =>
    void run(writePage, layoutStep() === null ? t("pageDesigner.pageSavedAll") : t("pageDesigner.pageSavedStep", { step: stepName(scope) }), true),
  );
  element("scope-all").addEventListener("click", () => {
    pickerOpen = false;
    if (scope === null) renderScope();
    else chooseScope(null);
  });
  element("scope-pick").addEventListener("click", () => {
    pickerOpen = !pickerOpen;
    renderScope();
    if (pickerOpen) element("step-picker").scrollIntoView({ block: "nearest" });
  });
  // A step chosen on the flow.
  element("step-flow").addEventListener("step-select", (event) => {
    const id = (event as CustomEvent<{ stepId?: string }>).detail.stepId ?? null;
    if (!pageSteps().some((s) => s.stepId === id)) return;
    if (id === scope) {
      pickerOpen = false;
      renderScope();
    } else chooseScope(id);
  });
  element("preview-toggle").addEventListener("click", () => {
    previewing = !previewing;
    renderPreview();
  });
  element("open-file").addEventListener("click", openFileMenu);
  // The marks' places follow the canvas's width (a side panel folded, Preview closed, the window) and the fonts' arrival.
  new ResizeObserver(() => placeMarks()).observe(element("canvas"));
  void document.fonts.ready.then(() => placeMarks());
  // A click on the empty canvas (around the sheet, on it, between the sections) selects the page itself.
  element("canvas").addEventListener("click", (event) => {
    if (event.target === event.currentTarget || (event.target instanceof Element && event.target.matches(".page-sheet, .page-canvas > .page-sheet > .bpm-page-root"))) select(null, false);
  });
  window.addEventListener("beforeunload", (event) => {
    if (dirty) event.preventDefault();
  });
  const menu = element("page-menu");
  document.addEventListener("pointerdown", (event) => {
    if (!(event.target instanceof Node && menu.contains(event.target))) menu.hidden = true;
  });
  document.addEventListener("keydown", (event) => {
    if (event.key !== "Escape") return;
    if (!menu.hidden) {
      menu.hidden = true;
      menuReturn?.focus({ preventScroll: true });
    } else if (selectedNode !== null && !document.querySelector("dialog[open]") && !(event.target instanceof HTMLInputElement || event.target instanceof HTMLTextAreaElement)) select(null, false);
  });
}

// Opens one of the page's files in the chosen editor (a missing one is written with a starting
// content first). Unsaved layout changes are not in page.html yet: saving first is asked for.
async function openFile(file: PageFile): Promise<void> {
  if (file === "page.html" && dirty) {
    setStatus(t("pageDesigner.savePageFirstFile"));
    return;
  }
  const editor = chosenEditor();
  hideError();
  try {
    await openPage(templateId, layoutStep(), editor, file);
    setStatus(t("pageDesigner.openedFileIn", { file, editor }));
    if (!(design?.files ?? []).some((f) => fileName(f) === file)) render(await getPageDesign(templateId, scope), false);
  } catch (error) {
    showError(error);
  }
}

// Opens a piece of the process's code; the form / process class is written first when missing.
async function openCodeItem(kind: CodeKind, item: ProcessCodeItemDto | undefined): Promise<void> {
  const editor = chosenEditor();
  hideError();
  try {
    await openCode(templateId, editor, kind, item?.name ?? null);
    setStatus(t("pageDesigner.openedFileIn", { file: item?.name ?? kind, editor }));
    if (item === undefined) render(await getPageDesign(templateId, scope), false);
  } catch (error) {
    showError(error);
  }
}

// ---- The Add box: one box decides what a dropped item is ---------------------------------------

type AddKind = "input" | "grid" | "text" | "heading" | "field" | "person";

const TYPE_LABELS: Record<string, TextKey> = {
  Text: "pageDesigner.text", Number: "pageDesigner.number", Decimal: "pageDesigner.decimal", Date: "common.date", DateTime: "pageDesigner.dateTime",
  Bool: "pageDesigner.yesNo",
};

// A field type in the screens' words ("Date & time"); undefined for a type the list does not name.
function typeName(type: string): string | undefined {
  const key = TYPE_LABELS[type];
  return key === undefined ? undefined : t(key);
}

// A note's tones in the screens' words (its class is-<tone>).
const NOTE_TONES: Record<string, TextKey> = {
  info: "pageDesigner.toneInfo", warning: "pageDesigner.toneWarning", success: "pageDesigner.toneSuccess", error: "pageDesigner.toneError",
};

// A box's sides (page-style.ts SIDES) in the screens' words.
const SIDE_LABELS: Record<(typeof SIDES)[number], TextKey> = {
  Top: "pageDesigner.sideTop", Right: "pageDesigner.sideRight", Bottom: "pageDesigner.sideBottom", Left: "pageDesigner.sideLeft",
};

// The Add list's person pieces (owner's request 2026-12-02; words: Sally): a read-only field that shows a person's name and keeps
// their Id - who started (Initiator) and who acts on the step (Actor), the backend's DataCatalog.People; its code DataCode.PersonPiece.
// label: the new field's label at first (a value it is saved with, as written); name: the item's name (the dialog's title); line:
// the Add dialog's one line on what it holds; shown: the canvas's and Preview's placeholder (the designer has no real person).
// PERSON_ITSELF: what of the person the field reads - the person themself.
const PERSON_PIECES: Record<string, { label: string; name: TextKey; line: TextKey; shown: TextKey }> = {
  Initiator: {
    label: "Started by",
    name: "pageDesigner.startedBy",
    line: "pageDesigner.startedByLine",
    shown: "pageDesigner.startedByShown",
  },
  Actor: {
    label: "Acting person",
    name: "pageDesigner.actingPerson",
    line: "pageDesigner.actingPersonLine",
    shown: "pageDesigner.actingPersonShown",
  },
};
const PERSON_ITSELF = "Person";

// Whether a table's column fits a field of this type: the same type, or a moment's column (C# DateTime, read as "Date")
// for a "Date & time" field too (2026-11-28).
function fitsField(fieldType: string | null | undefined, columnType: string | null | undefined): boolean {
  return fieldType === columnType || (fieldType === "DateTime" && columnType === "Date");
}
// Whose value (a person): the core knows who started, who acts and their manager; a record-picking
// field gives the person chosen in it. In the table list each is "person:<who>".
const PEOPLE: { value: string; label: TextKey }[] = [
  { value: "Initiator", label: "pageDesigner.startedBy" },
  { value: "Actor", label: "pageDesigner.actingUser" },
  { value: "InitiatorManager", label: "pageDesigner.managerOfStarter" },
];
const PERSON = "person:";

// kind: an input (its type given), a grid, a text or heading (its text, or a value from a table), or
// "field" (a text, heading or note made into a field; replaced: the node it replaces, for the label), or "person" (a person
// piece, PERSON_PIECES[who]: only its label and "Write to a table").
// Backend field off: the input lives on the page only (plain HTML page.js reads). Read from a table:
// the value comes from a table or a person (the backend writes the code; the field is read-only).
function openAddDialog(kind: AddKind, place: Place, type = "Text", initial = "", replaced?: Element, who = ""): void {
  const dialog = element<HTMLDialogElement>("add-dialog");
  const form = dialog.querySelector("form")!;
  const errorBox = dialog.querySelector<HTMLElement>("[data-error]")!;
  const control = <T extends HTMLElement>(name: string): T => form.elements.namedItem(name) as unknown as T;
  const rowOf = (name: string): HTMLElement => dialog.querySelector<HTMLElement>(`[data-row="${name}"]`)!;
  const isText = kind === "text" || kind === "heading";
  const piece = kind === "person" ? PERSON_PIECES[who] : undefined;
  const what =
    piece !== undefined ? t(piece.name) : kind === "grid" ? t("pageDesigner.grid") : kind === "text" ? t("pageDesigner.text") : kind === "heading" ? t("pageDesigner.heading")
    : type === "Bool" ? t("pageDesigner.checkbox") : type === "Text" ? t("pageDesigner.textBox") : type === "Files" ? t("pageDesigner.files") : typeName(type) ?? type;
  dialog.querySelector("[data-title]")!.textContent = kind === "field" ? t("pageDesigner.makeFieldTitle") : t("pageDesigner.addWhat", { what });
  dialog.querySelector("[data-label-name]")!.textContent = isText ? t("pageDesigner.text") : t("pageDesigner.label");
  dialog.querySelector("[data-read-title]")!.textContent = isText ? t("pageDesigner.valueFromTable") : t("pageDesigner.readFromTable");
  rowOf("person").textContent = piece !== undefined ? t(piece.line) : "";
  errorBox.hidden = true;

  const label = control<HTMLInputElement>("label");
  label.value = initial || (piece?.label ?? "");
  const typePick = control<HTMLSelectElement>("type");
  typePick.replaceChildren(...Object.entries(TYPE_LABELS).filter(([value]) => value !== "Bool" || type === "Bool").map(([value, key]) => new Option(t(key), value)));
  typePick.value = type;
  // Where the value lives: one choice (store) - only on the page, a backend field, read from a table
  // (a field the server fills) or written to a table (a field that is also saved into a table). A person piece has no choice:
  // the server fills it; "Write to a table" is a tick of its own, into a column that points to User, on the start for who
  // started and on no step yet for who acts (the developer ticks the step whose actor they want).
  const stores = form.elements.namedItem("store") as RadioNodeList;
  const write =
    piece !== undefined
      ? mountWrite(rowOf("write"), () => "Reference", false, () => "User", who === "Initiator" ? startSteps() : [], true)
      : mountWrite(rowOf("write"), () => (kind === "grid" ? "Table" : typePick.value), true);
  const store = (): string => stores.value;
  stores.value = isText ? "page" : "backend";
  dialog.querySelector("[data-page-title]")!.textContent = isText ? t("pageDesigner.plainText") : t("pageDesigner.onlyOnPage");
  dialog.querySelector("[data-page-hint]")!.textContent = isText ? t("pageDesigner.writtenAsIs") : t("pageDesigner.onlyOnPageHint");
  dialog.querySelector("[data-backend-hint]")!.textContent = kind === "grid" ? t("pageDesigner.gridKeepsRows") : t("pageDesigner.backendHint");

  const tableSel = control<HTMLSelectElement>("readTable");
  const columnSel = control<HTMLSelectElement>("readColumn");
  const filterColumn = control<HTMLSelectElement>("readFilterColumn");
  const filterBy = control<HTMLSelectElement>("readFilterBy");
  const tables = design?.dataTables ?? [];
  const group = (name: string, options: HTMLOptionElement[]): HTMLOptGroupElement => {
    const box = document.createElement("optgroup");
    box.label = name;
    box.append(...options);
    return box;
  };
  const options = (list: typeof tables): HTMLOptionElement[] => list.map((t) => new Option(tableLabel(t), t.name ?? ""));
  tableSel.replaceChildren(
    ...(tables.some((table) => table.isOwn) ? [group(t("pageDesigner.thisProcess"), options(tables.filter((table) => table.isOwn)))] : []),
    ...(tables.some((table) => table.process) ? [group(t("pageDesigner.otherProcesses"), options(tables.filter((table) => table.process)))] : []),
    ...(tables.some((table) => table.isShared) ? [group(t("pageDesigner.sharedTables"), options(tables.filter((table) => table.isShared)))] : []),
    group(t("pageDesigner.aPerson"), [
      ...PEOPLE.map((p) => new Option(t(p.label), PERSON + p.value)),
      ...topFields()
        .filter((f) => f.dataType === "Reference")
        .map((f) => new Option(t("pageDesigner.chosenInCap", { label: f.label ?? "" }), PERSON + (f.code ?? ""))),
    ]),
    group(t("pageDesigner.productTables"), options(tables.filter(isProductTable))),
  );
  filterBy.replaceChildren(
    new Option(t("pageDesigner.isStarter"), "Initiator"),
    new Option(t("pageDesigner.isActor"), "Actor"),
    ...topFields()
      .filter((f) => f.dataType === "Reference")
      .map((f) => new Option(t("pageDesigner.isChosenIn", { label: f.label ?? "" }), f.code ?? "")),
  );
  // The columns that fit the value's type; how the row is found (a table: by one of its Id columns).
  const fit = (): void => {
    const person = tableSel.value.startsWith(PERSON);
    const wanted = typePick.value;
    const columns = person
      ? (design?.personColumns ?? []).filter((c) => fitsField(wanted, c.fieldType))
      : (tables.find((t) => t.name === tableSel.value)?.columns ?? []).filter((c) => fitsField(wanted, c.fieldType));
    const chosen = columnSel.value;
    columnSel.replaceChildren(...(columns.length > 0 ? columns.map((c) => new Option(c.name ?? "", c.name ?? "")) : [new Option(t("pageDesigner.noTypeColumn", { type: typeName(wanted) ?? wanted }), "")]));
    if (columns.some((c) => c.name === chosen)) columnSel.value = chosen;
    const source = tables.find((t) => t.name === tableSel.value);
    const ids = person ? [] : (source?.columns ?? []).filter((c) => c.isGuid && c.name !== "Id");
    // "The first row" is any row of another process's, a shared or a product table (whose position?): there a row is found by an Id column.
    filterColumn.replaceChildren(
      ...(source?.isOwn ? [new Option(t("pageDesigner.firstRow"), "")] : ids.length === 0 ? [new Option(t("pageDesigner.readFromPerson"), "")] : []),
      ...ids.map((c) => new Option(t("pageDesigner.rowWhose", { column: c.name ?? "" }), c.name ?? "")),
    );
    dialog.querySelector<HTMLElement>("[data-read-filter]")!.hidden = person;
    filterBy.disabled = !filterColumn.value;
    // A person: who acts and a chosen person are written again on every step by themselves.
    dialog.querySelector<HTMLElement>("[data-read-refresh]")!.hidden = person && !["person:Initiator", "person:InitiatorManager"].includes(tableSel.value);
  };
  // Only the choices that fit the kind (a grid is always a backend field; making a piece a field saves it;
  // a text is plain or shows a value), and the details of the chosen one.
  // Files are always a backend field: uploaded files are kept with the process, never only on the page.
  const files = type === "Files";
  const person = piece !== undefined;
  const show = (): void => {
    rowOf("person").hidden = !person;
    rowOf("type").hidden = kind === "grid" || type === "Bool" || files || person || (isText && store() !== "read");
    rowOf("page").hidden = kind === "grid" || kind === "field" || files || person;
    rowOf("backend").hidden = isText || person;
    rowOf("read").hidden = kind === "grid" || files || person;
    rowOf("write").hidden = isText || kind === "grid" || files; // a grid's rows: its own Write to a table… once its columns are made; files: not yet
    dialog.querySelector<HTMLElement>("[data-read-sub]")!.hidden = store() !== "read";
    write.sync();
    fit();
    write.fit();
  };
  for (const choice of stores) (choice as HTMLInputElement).onchange = show;
  typePick.onchange = () => {
    fit();
    write.fit();
  };
  tableSel.onchange = () => {
    fit();
    write.fit();
  };
  filterColumn.onchange = () => (filterBy.disabled = !filterColumn.value);
  show();

  dialog.querySelector<HTMLButtonElement>("[data-close]")!.onclick = () => dialog.close();
  form.onsubmit = async (event) => {
    event.preventDefault();
    const text = label.value.trim();
    if (!text) {
      errorBox.textContent = isText ? t("pageDesigner.writeText") : t("pageDesigner.writeLabel");
      errorBox.hidden = false;
      return;
    }
    // A plain text or heading: a piece with this text, no backend.
    if (isText && store() === "page") {
      dialog.close();
      change(() => {
        const piece = newPiece(kind as NewPiece);
        piece.textContent = text;
        place([piece]);
      });
      return;
    }
    // An input that is not saved: it lives on the page only (page.js reads it by its name).
    if (!isText && store() === "page") {
      dialog.close();
      change(() => place([localInput(text, typePick.value)]));
      return;
    }
    const before = new Set(topFields().map((f) => f.id));
    const dataType = person ? "Reference" : kind === "grid" ? "Table" : rowOf("type").hidden && type === "Bool" ? "Bool" : typePick.value;
    try {
      const written = person || store() === "write" ? write.value() : undefined;
      const next = await addInput(templateId, scope, {
        label: text,
        dataType,
        read: person
          ? { person: who, column: PERSON_ITSELF, refresh: false }
          : store() === "read"
            ? tableSel.value.startsWith(PERSON)
              ? { person: tableSel.value.slice(PERSON.length), column: columnSel.value || null, refresh: control<HTMLInputElement>("readRefresh").checked }
              : { table: tableSel.value, column: columnSel.value || null, filterColumn: filterColumn.value || null, filterBy: filterColumn.value ? filterBy.value : null, refresh: control<HTMLInputElement>("readRefresh").checked }
            : undefined,
        write: written,
      });
      const made = (next.fields ?? []).find((f) => !f.parentFieldId && !before.has(f.id));
      dialog.close();
      if (made === undefined) return;
      change(() => {
        const field = newField(made.code ?? "");
        if (replaced?.getAttribute("data-span")) field.setAttribute("data-span", replaced.getAttribute("data-span")!);
        place([field]);
      }, false);
      render(next, false, true);
      const opened = openedText(next, (written?.steps ?? []).slice(1));
      setStatus(dirty ? `${t("pageDesigner.addedKeepPlace", { label: text })}${opened}` : `${t("pageDesigner.added", { label: text })}${opened}`);
      if (dataType === "Table") void editField(made);
    } catch (error) {
      errorBox.textContent = errorText(error);
      errorBox.hidden = false;
    }
  };
  dialog.showModal();
  label.focus();
  label.select();
}

// "Write to a table" (template #write-template), in the Add box and the Dropdown box: which of this
// process's tables and column, and which row - this process's row, written in the Post-work of the steps
// ticked (the default, owner's decision 2026-12-01: its Id is the process's; Saves/<Table>Record.cs opens
// and saves it, each step's Post-work has the field's line; the steps where a new field is typed are ticked
// at first), or a new row on one action. The per-action "This process's row" of 2026-11-28 is not offered
// (its contract, updateProcessRow, stays for the API, as updateReadRow).
// fieldType: the field's type (a dropdown: Reference, its record's Id goes in).
// choice: it is one of the Add dialog's store choices (a radio of that group) instead of a checkbox of its own.
// picksFrom: a dropdown's table (only a column that points to it is offered).
// steps: the steps ticked at first (a new field's: where it is typed; a person piece's: its own, openAddDialog).
// person: the field is a person piece (Started by, Acting person) - the sentence when no column fits says so.
function mountWrite(
  host: HTMLElement,
  fieldType: () => string,
  choice = false,
  picksFrom: () => string | null = () => null,
  steps: readonly string[] = newFieldTypedOn(),
  person = false,
): { value: () => WriteToRequest | undefined; fit: () => void; sync: () => void } {
  host.replaceChildren(element<HTMLTemplateElement>("write-template").content.cloneNode(true));
  translate(host); // a template's words are not the page's: put in the screens' language as it is cloned
  const on = host.querySelector<HTMLInputElement>("[data-write-on]")!;
  if (choice) {
    on.type = "radio";
    on.name = "store";
    on.value = "write";
  }
  const sub = host.querySelector<HTMLElement>("[data-write-sub]")!;
  const table = host.querySelector<HTMLSelectElement>("[data-write-table]")!;
  const column = host.querySelector<HTMLSelectElement>("[data-write-column]")!;
  const action = host.querySelector<HTMLSelectElement>("[data-write-action]")!;
  const row = host.querySelector<HTMLSelectElement>("[data-write-row]")!;
  const ticked = stepChecks(host.querySelector<HTMLElement>("[data-write-steps]")!, steps);
  const tables = writeTables(table);
  on.disabled = tables === 0;
  host.querySelector("[data-write-hint]")!.textContent = tables === 0 ? t("pageDesigner.makeTableFirst") : t("pageDesigner.writeHint");
  action.replaceChildren(
    ...(design?.flowNodes ?? []).flatMap((n) => (n.actions ?? []).map((a) => new Option(t("pageDesigner.onAction", { action: a.name ?? "", step: n.name ?? "" }), a.actionId ?? ""))),
  );
  const why = host.querySelector<HTMLElement>("[data-write-why]")!;
  // A radio is unchecked without its own change event: the dialog calls sync after any choice. The action is
  // asked only for a new row, the steps for this process's row and for the record chosen in a Dropdown.
  const sync = (): void => {
    sub.hidden = !on.checked;
    action.hidden = row.value !== "new";
    host.querySelector<HTMLElement>("[data-write-steps]")!.hidden = row.value === "new" || row.value === "";
  };
  const fit = (): void => {
    const columns = writableColumns(table.value, fieldType(), picksFrom());
    const chosen = column.value;
    column.replaceChildren(...(columns.length > 0 ? columns.map((c) => new Option(c.text, c.name)) : [new Option(t("pageDesigner.noneParens"), "")]));
    if (columns.some((c) => c.name === chosen)) column.value = chosen;
    why.textContent = columns.length > 0 ? "" : noColumnWhy(table.value, fieldType(), picksFrom(), person);
    why.hidden = why.textContent === "";
    // Which row the table offers: this process's row and a new row (its own tables), the record chosen in a Dropdown that picks from it.
    const rowChosen = row.value;
    row.replaceChildren(...rowOptions(table.value, true));
    if ([...row.options].some((o) => o.value === rowChosen)) row.value = rowChosen;
    sync();
  };
  on.onchange = sync;
  row.onchange = sync;
  table.onchange = fit;
  fit();
  return {
    fit,
    sync,
    value: () =>
      on.checked
        ? row.value === "new"
          ? { table: table.value, column: column.value || null, actionId: action.value || null, updateReadRow: false, updateProcessRow: false, steps: null }
          : { table: table.value, column: column.value || null, actionId: null, updateReadRow: false, updateProcessRow: false, steps: ticked(), editor: chosenEditor() || null,
              openedBy: openedBy(row.value) }
        : undefined,
  };
}

// The Dropdowns of the form whose chosen record a field can be written to (2026-12-05): those that pick from the table (not a person
// piece, not the field itself - except).
function openers(tableName: string, except: string | null = null): PageDesignFieldDto[] {
  return topFields().filter((f) => f.dataType === "Reference" && !f.person && f.picksFrom === tableName && f.id !== except);
}

// The tables "Write to a table" offers, into select: this process's own, then - in their own groups - the other processes' tables
// (2026-12-06) and the shared tables a Dropdown of the form picks from (only the record chosen there is written to one). Answers how many.
function writeTables(select: HTMLSelectElement, except: string | null = null): number {
  const own = (design?.dataTables ?? []).filter((t) => t.isOwn);
  const other = (design?.dataTables ?? []).filter((t) => t.process && openers(t.name ?? "", except).length > 0);
  const shared = (design?.dataTables ?? []).filter((t) => t.isShared && openers(t.name ?? "", except).length > 0);
  const options = (list: DataTableDto[]): HTMLOptionElement[] => list.map((t) => new Option(tableLabel(t), t.name ?? ""));
  const group = (label: string, list: DataTableDto[]): HTMLOptGroupElement => {
    const box = document.createElement("optgroup");
    box.label = label;
    box.append(...options(list));
    return box;
  };
  select.replaceChildren(
    ...(other.length + shared.length === 0
      ? options(own)
      : [
          ...(own.length > 0 ? [group(t("pageDesigner.thisProcess"), own)] : []),
          ...(other.length > 0 ? [group(t("pageDesigner.otherProcesses"), other)] : []),
          ...(shared.length > 0 ? [group(t("pageDesigner.sharedTables"), shared)] : []),
        ]),
  );
  return own.length + other.length + shared.length;
}

// Which row of a table a field is written to: this process's row ("steps") and - withNew, the Add dialogs - a new row on one action
// ("new"), both of its own tables only; and the record chosen in each Dropdown that picks from it ("opened:<its field's Id>").
function rowOptions(tableName: string, withNew: boolean, except: string | null = null): HTMLOptionElement[] {
  const own = (design?.dataTables ?? []).some((t) => t.isOwn && t.name === tableName);
  return [
    ...(own ? [new Option(t("pageDesigner.processRow"), "steps")] : []),
    ...(own && withNew ? [new Option(t("pageDesigner.newRow"), "new")] : []),
    ...openers(tableName, except).map((f) => new Option(t("pageDesigner.chosenRecord", { label: f.label ?? "" }), `opened:${f.id ?? ""}`)),
  ];
}

// The Dropdown a row choice names ("opened:<field Id>"); null: this process's row.
function openedBy(choice: string): string | null {
  return choice.startsWith("opened:") ? choice.slice("opened:".length) : null;
}

// The steps whose Post-work writes a field into this process's row (2026-12-01): a checkbox per step, in the flow's
// order, those given ticked; answers the ticked ones as they are when asked.
function stepChecks(host: HTMLElement, ticked: readonly string[]): () => string[] {
  const boxes = pageSteps().map((step) => {
    const box = document.createElement("input");
    box.type = "checkbox";
    box.value = step.stepId ?? "";
    box.checked = ticked.includes(box.value);
    const label = document.createElement("label");
    label.className = "add-sub-check";
    label.append(box, ` ${step.name ?? ""}`);
    return label;
  });
  host.replaceChildren(...boxes);
  return () => [...host.querySelectorAll<HTMLInputElement>("input:checked")].map((box) => box.value);
}

// Where a field is typed: the steps that show it editable or required (its modes, PageDesignDto.modes).
function typedOn(fieldId: string): string[] {
  return (design?.modes ?? []).filter((m) => m.fieldId === fieldId && (m.mode === "Editable" || m.mode === "Required")).map((m) => m.stepId ?? "");
}

// Where a new field will be typed: the steps whose default mode for a field is editable (FieldModes.DefaultFor: the start).
function newFieldTypedOn(): string[] {
  return pageSteps().filter((s) => s.defaultMode === "Editable" || s.defaultMode === "Required").map((s) => s.stepId ?? "");
}

// What the backend opened in the editor after it wrote a field's "Write to a table" code (PageDesignDto.openedCode: the first
// ticked step's Post-work, at the field's line), for the status: " · OnStartExit.cs opened in VS Code", and the other ticked
// steps that got the line when the status does not name them already ("" when nothing opened).
function openedText(next: PageDesignDto, others: readonly string[] = []): string {
  if (!next.openedCode) return "";
  const also = others.length > 0 ? ` (${t("pageDesigner.alsoWrittenOn", { steps: others.map(stepName).join(", ") })})` : "";
  return ` · ${t("pageDesigner.fileOpenedIn", { file: fileName(next.openedCode), editor: chosenEditor() })}${also}`;
}

// Where the steps' Post-work writes a field (PageDesignFieldDto.writesTo, read from the code): "Leave.StartDate on Start,
// Request Check" - each column with its steps.
function writesText(field: PageDesignFieldDto): string {
  // A grid's rows go into a table's rows (its Id, SDK 1.18): "Leave, a row each, on Start"; the record chosen in a Dropdown (2026-12-05):
  // "LeaveType.Name of the record chosen in "Leave type" on Start".
  const chosenIn = (id: string | null | undefined): string =>
    id ? ` ${t("pageDesigner.ofChosenRecord", { label: topFields().find((f) => f.id === id)?.label ?? "" })}` : "";
  return (field.writesTo ?? [])
    .map((w) => t("pageDesigner.writesOn", {
      what: field.dataType === "Table" ? t("pageDesigner.rowEach", { table: w.table ?? "" }) : `${w.table ?? ""}.${w.column ?? ""}${chosenIn(w.openedBy)}`,
      steps: (w.steps ?? []).map(stepName).join(", "),
    }))
    .join("; ");
}

// The columns of one of this process's tables a field of this type can be written to, each with what the list shows; never
// the table's own Id. A dropdown gives its record's Id: only a column that points to the table it picks from (picksFrom,
// 2026-12-01 - the backend refuses any other); when that table is not known (its choices' code reads none or several), every
// Id column, each saying what it points to.
function writableColumns(tableName: string, type: string, picksFrom: string | null = null): { name: string; text: string }[] {
  const table = writeTable(tableName);
  return (table?.columns ?? [])
    .filter((c) => c.name !== "Id" && (type === "Reference" ? c.isGuid && (picksFrom === null || c.references === picksFrom) : fitsField(type, c.fieldType)))
    .map((c) => ({
      name: c.name ?? "",
      text: type === "Reference" && picksFrom === null ? t("pageDesigner.pointsToTable", { column: c.name ?? "", table: c.references ?? t("pageDesigner.noTable") }) : (c.name ?? ""),
    }));
}

// A table a field can be written to by its name: one of this process's own, else another process's (2026-12-06) or a shared one
// (2026-12-05: the record chosen in a Dropdown) - as the backend finds it.
function writeTable(tableName: string): DataTableDto | undefined {
  const tables = design?.dataTables ?? [];
  return tables.find((t) => t.isOwn && t.name === tableName) ?? tables.find((t) => !isProductTable(t) && t.name === tableName);
}

// What a value of each field type is, for the sentence of a table without a column for it (noColumnWhy).
const HOLDS: Record<string, { field: TextKey; column: TextKey }> = {
  Text: { field: "pageDesigner.holdsText", column: "pageDesigner.columnText" },
  Number: { field: "pageDesigner.holdsNumber", column: "pageDesigner.columnNumber" },
  Decimal: { field: "pageDesigner.holdsDecimal", column: "pageDesigner.columnNumber" },
  Date: { field: "pageDesigner.holdsDate", column: "pageDesigner.columnDate" },
  DateTime: { field: "pageDesigner.holdsDateTime", column: "pageDesigner.columnDate" },
  Bool: { field: "pageDesigner.holdsBool", column: "pageDesigner.columnYesNo" },
};

// Why a field of this type has no column of the table to be written to, in one plain sentence (2026-12-01; "" with no table):
// a dropdown's table that no column points to (a person piece's: User), or a value of another kind than the table's columns - an
// Id a Dropdown gives, or for a person Started by / Acting person.
function noColumnWhy(tableName: string, type: string, picksFrom: string | null, person = false): string {
  if (!tableName) return "";
  const add = t("pageDesigner.addColumnHow");
  if (type === "Reference")
    return picksFrom !== null
      ? person
        ? t("pageDesigner.noColumnForPerson", { table: tableName, target: picksFrom, add })
        : t("pageDesigner.noColumnForDropdown", { table: tableName, target: picksFrom, add })
      : t("pageDesigner.noIdColumn", { table: tableName, add });
  const known = HOLDS[type];
  const holds = known === undefined ? t("pageDesigner.holdsOther") : t(known.field);
  const column = known === undefined ? typeName(type) ?? type : t(known.column);
  const ids = (writeTable(tableName)?.columns ?? []).some((c) => c.isGuid && c.name !== "Id");
  return ids
    ? t("pageDesigner.noColumnUseDropdown", { holds, table: tableName, column })
    : t("pageDesigner.noColumnAddOne", { holds, table: tableName, column, add });
}

// The start steps (a ready value "the person who started" is ticked there at first).
function startSteps(): string[] {
  return pageSteps().filter((s) => s.stepType === "Start").map((s) => s.stepId ?? "");
}

// A ready value in the screen's words (owner's decision 2026-12-01; the backend's ReadyValues): Initiator, Now.
const READY_VALUES: Record<string, { label: TextKey; words: TextKey }> = {
  Initiator: { label: "pageDesigner.readyInitiator", words: "pageDesigner.readyInitiatorWords" },
  Now: { label: "pageDesigner.readyNow", words: "pageDesigner.readyNowWords" },
};

// A ready value's words in a sentence ("the person who started"); one the list does not know as it is.
function readyWords(value: string): string {
  const known = READY_VALUES[value];
  return known === undefined ? value : t(known.words);
}

// A table's ready values as the code writes them now: "EmployeeId = the person who started on Start; SentAt = now on Start".
function readyText(table: ProcessTableDto): string {
  return (table.readyValues ?? [])
    .map((r) => t("pageDesigner.readyOn", { column: r.column ?? "", value: readyWords(r.value ?? ""), steps: (r.steps ?? []).map(stepName).join(", ") }))
    .join("; ");
}

// A table's row → "Write a ready value…" (owner's decision 2026-12-01): a column of this process's row gets the person who
// started or now in the Post-work of the steps ticked, without any field - the same code, refusals and opening in the editor
// as a field's "Write to a table…" (the backend's WriteValueAsync). Only the columns a ready value fits are offered
// (DataColumnDto.readyValues), each with the values it takes. Ticked at first: the steps whose Post-work writes it now; else
// the start for the person who started, none for now (whose moment it is, the step that records it, is the developer's
// choice). None ticked takes it off the column. The person acting is never offered: a timer or a schedule acts too.
function openValueDialog(table: ProcessTableDto): void {
  const dialog = element<HTMLDialogElement>("value-dialog");
  const form = dialog.querySelector("form")!;
  const errorBox = dialog.querySelector<HTMLElement>("[data-error]")!;
  const hint = dialog.querySelector<HTMLElement>("[data-hint]")!;
  const columnSel = form.elements.namedItem("column") as HTMLSelectElement;
  const valueSel = form.elements.namedItem("value") as HTMLSelectElement;
  const stepsHost = dialog.querySelector<HTMLElement>("[data-steps]")!;
  const name = table.name ?? "";
  const columns = ((design?.dataTables ?? []).find((t) => t.isOwn && t.name === name)?.columns ?? []).filter((c) => (c.readyValues ?? []).length > 0);
  const written = table.readyValues ?? [];
  dialog.querySelector("[data-title]")!.textContent = t("pageDesigner.writeReadyValueTo", { table: name });
  dialog.querySelector("[data-file]")!.textContent = `Saves/${name}Record.cs`;
  errorBox.hidden = true;
  columnSel.replaceChildren(...(columns.length > 0 ? columns.map((c) => new Option(c.name ?? "", c.name ?? "")) : [new Option(t("pageDesigner.noneParens"), "")]));
  // A column written already comes first, as it is.
  const first = written.find((w) => columns.some((c) => c.name === w.column));
  if (first) columnSel.value = first.column ?? "";
  let ticked = (): string[] => [];
  const tick = (): void => {
    const bound = written.find((w) => w.column === columnSel.value && w.value === valueSel.value);
    ticked = stepChecks(stepsHost, bound?.steps ?? (valueSel.value === "Initiator" ? startSteps() : []));
  };
  const fit = (): void => {
    const fits = columns.find((c) => c.name === columnSel.value)?.readyValues ?? [];
    const chosen = valueSel.value;
    valueSel.replaceChildren(...fits.map((v) => new Option(READY_VALUES[v] === undefined ? v : t(READY_VALUES[v]!.label), v)));
    const bound = written.find((w) => w.column === columnSel.value);
    if (bound && fits.includes(bound.value ?? "")) valueSel.value = bound.value ?? "";
    else if (fits.includes(chosen)) valueSel.value = chosen;
    tick();
  };
  columnSel.onchange = fit;
  valueSel.onchange = tick;
  fit();
  hint.textContent =
    columns.length === 0
      ? t("pageDesigner.noReadyColumn", { table: name })
      : written.length > 0
        ? t("pageDesigner.writtenAlreadyValues", { values: readyText(table) })
        : "";
  hint.hidden = hint.textContent === "";
  dialog.querySelector<HTMLButtonElement>("[data-close]")!.onclick = () => dialog.close();
  form.onsubmit = async (event) => {
    event.preventDefault();
    const column = columnSel.value;
    const value = valueSel.value;
    try {
      const steps = ticked();
      const next = await writeValue(templateId, scope, name, { column: column || null, value: value || null, steps, editor: chosenEditor() || null });
      dialog.close();
      render(next, false);
      setStatus(
        steps.length > 0
          ? `${t("pageDesigner.getsValue", { column: `${name}.${column}`, value: readyWords(value), steps: steps.map(stepName).join(", ") })}${openedText(next)}`
          : t("pageDesigner.getsNoValue", { column: `${name}.${column}` }),
      );
    } catch (error) {
      errorBox.textContent = errorText(error);
      errorBox.hidden = false;
    }
  };
  dialog.showModal();
  columnSel.focus();
}

// Right click on a field → "Write to a table…" (2026-12-01): a field already on the form written to a column of this
// process's row in the Post-work of the steps ticked - the same code as "Write to a table" when a field is added. Ticked at
// first: the steps that write it to that column now (read from the code), else the steps where it is typed; a step
// unticked loses its line, none ticked takes the field off the column.
function openWriteDialog(field: PageDesignFieldDto): void {
  const dialog = element<HTMLDialogElement>("write-dialog");
  const form = dialog.querySelector("form")!;
  const errorBox = dialog.querySelector<HTMLElement>("[data-error]")!;
  const hint = dialog.querySelector<HTMLElement>("[data-hint]")!;
  const tableSel = form.elements.namedItem("table") as HTMLSelectElement;
  const columnSel = form.elements.namedItem("column") as HTMLSelectElement;
  const rowSel = form.elements.namedItem("row") as HTMLSelectElement;
  const stepsHost = dialog.querySelector<HTMLElement>("[data-steps]")!;
  const why = dialog.querySelector<HTMLElement>("[data-why]")!;
  // A Dropdown: the table it picks from, as its choices' code reads it (null: not known - every Id column, saying what it points to).
  const picks = field.picksFrom ?? null;
  dialog.querySelector("[data-title]")!.textContent = t("pageDesigner.writeFieldTitle", { label: field.label ?? "" });
  errorBox.hidden = true;
  // This process's tables, and another process's or a shared one a Dropdown of the form picks from (the record chosen in it).
  const tables = writeTables(tableSel, field.id ?? null);
  // A written column (its steps from the code) comes first, as it is.
  const first = (field.writesTo ?? [])[0];
  if (first && [...tableSel.options].some((o) => o.value === first.table)) tableSel.value = first.table ?? "";
  let ticked = (): string[] => [];
  // Not written yet: ticked where it is typed - a person piece is typed nowhere: Started by on the start, Acting person on no step.
  const unwritten = (): string[] => (field.person === "Initiator" ? startSteps() : field.person ? [] : typedOn(field.id ?? ""));
  const tick = (): void => {
    const bound = (field.writesTo ?? []).find((w) => w.table === tableSel.value && w.column === columnSel.value);
    ticked = stepChecks(stepsHost, bound?.steps ?? unwritten());
  };
  const fit = (): void => {
    const columns = writableColumns(tableSel.value, field.dataType ?? "", picks);
    columnSel.replaceChildren(...(columns.length > 0 ? columns.map((c) => new Option(c.text, c.name)) : [new Option(t("pageDesigner.noneParens"), "")]));
    const bound = (field.writesTo ?? []).find((w) => w.table === tableSel.value);
    if (bound && columns.some((c) => c.name === bound.column)) columnSel.value = bound.column ?? "";
    why.textContent = columns.length > 0 ? "" : noColumnWhy(tableSel.value, field.dataType ?? "", picks, Boolean(field.person));
    why.hidden = why.textContent === "";
    dialog.querySelector("[data-file]")!.textContent = tableSel.value ? `Saves/${tableSel.value}Record.cs` : "Saves/";
    // Which row: this process's row, or the record chosen in a Dropdown that picks from the table - as it is written now.
    rowSel.replaceChildren(...rowOptions(tableSel.value, false, field.id ?? null));
    if (bound?.openedBy && [...rowSel.options].some((o) => o.value === `opened:${bound.openedBy}`)) rowSel.value = `opened:${bound.openedBy}`;
    tick();
  };
  tableSel.onchange = fit;
  columnSel.onchange = tick;
  fit();
  // Where it is written already, said before another column is chosen.
  const written = writesText(field);
  hint.textContent = tables === 0 ? t("pageDesigner.noTableYet") : written ? t("pageDesigner.writtenAlreadyTo", { where: written }) : "";
  hint.hidden = hint.textContent === "";
  dialog.querySelector<HTMLButtonElement>("[data-close]")!.onclick = () => dialog.close();
  form.onsubmit = async (event) => {
    event.preventDefault();
    try {
      const steps = ticked();
      const next = await writeField(field.id ?? "", scope, {
        table: tableSel.value || null,
        column: columnSel.value || null,
        actionId: null,
        updateReadRow: false,
        updateProcessRow: false,
        steps,
        editor: chosenEditor() || null,
        openedBy: openedBy(rowSel.value),
      });
      dialog.close();
      const left = next.codeToFix ?? [];
      if (left.length > 0) codeToFix = { label: field.label ?? "", lines: left, kind: "unbound" };
      else if (codeToFix?.kind === "unbound") codeToFix = null;
      render(next, false);
      const where = `${tableSel.value}.${columnSel.value}`;
      setStatus(steps.length > 0
        ? `${t("pageDesigner.isWrittenTo", { label: field.label ?? "", where, steps: steps.map(stepName).join(", ") })}${openedText(next)}`
        : t("pageDesigner.isNotWrittenTo", { label: field.label ?? "", where }));
    } catch (error) {
      errorBox.textContent = errorText(error);
      errorBox.hidden = false;
    }
  };
  dialog.showModal();
  tableSel.focus();
}

// Right click on a grid → "Write to a table…" (SDK 1.18, plan "Many rows from one form" phase 2): each grid row saved as a row of
// one of this process's tables - the table row's Id is the grid row's - in the Post-work of the steps ticked; the write dialog's
// pieces, a column list per grid column (the table's columns that fit it, `writableColumns`; never the column holding whose rows
// they are). The table must hold its process (a Reference to WorkflowInstance): its sentence says how. Ticked at first: the steps
// whose Post-work writes the rows now, else the steps where the grid is typed; none ticked takes the grid off the table.
function openGridDialog(grid: PageDesignFieldDto): void {
  const dialog = element<HTMLDialogElement>("grid-dialog");
  const form = dialog.querySelector("form")!;
  const errorBox = dialog.querySelector<HTMLElement>("[data-error]")!;
  const hint = dialog.querySelector<HTMLElement>("[data-hint]")!;
  const why = dialog.querySelector<HTMLElement>("[data-why]")!;
  const tableSel = form.elements.namedItem("table") as HTMLSelectElement;
  const columnsHost = dialog.querySelector<HTMLElement>("[data-columns]")!;
  const stepsHost = dialog.querySelector<HTMLElement>("[data-steps]")!;
  const own = (design?.dataTables ?? []).filter((t) => t.isOwn);
  const columns = (design?.fields ?? []).filter((f) => f.parentFieldId === grid.id);
  dialog.querySelector("[data-title]")!.textContent = t("pageDesigner.writeFieldTitle", { label: grid.label ?? "" });
  errorBox.hidden = true;
  tableSel.replaceChildren(...own.map((t) => new Option(t.name ?? "", t.name ?? "")));
  const first = (grid.writesTo ?? [])[0];
  if (first && own.some((t) => t.name === first.table)) tableSel.value = first.table ?? "";
  let picks: { column: PageDesignFieldDto; select: HTMLSelectElement }[] = [];
  let ticked = (): string[] => [];
  const fit = (): void => {
    const table = tableSel.value;
    const dto = own.find((t) => t.name === table);
    // The column holding whose rows they are is the designer's to write.
    const process = new Set((dto?.columns ?? []).filter((c) => c.references === "WorkflowInstance").map((c) => c.name ?? ""));
    picks = columns.map((column) => {
      const select = document.createElement("select");
      const fits = writableColumns(table, column.dataType ?? "", column.picksFrom ?? null).filter((c) => !process.has(c.name));
      select.replaceChildren(new Option(t("pageDesigner.notWritten"), ""), ...fits.map((c) => new Option(c.text, c.name)));
      const bound = (column.writesTo ?? []).find((w) => w.table === table);
      if (bound && fits.some((c) => c.name === bound.column)) select.value = bound.column ?? "";
      return { column, select };
    });
    columnsHost.replaceChildren(
      ...picks.map(({ column, select }) => {
        const label = document.createElement("label");
        label.className = "field";
        label.append(column.label ?? "", select);
        return label;
      }),
    );
    why.textContent = dto?.processRowProblem ?? "";
    why.hidden = why.textContent === "";
    dialog.querySelector("[data-file]")!.textContent = table ? `Saves/${table}Rows.cs` : "Saves/";
    const bound = (grid.writesTo ?? []).find((w) => w.table === table);
    ticked = stepChecks(stepsHost, bound?.steps ?? typedOn(grid.id ?? ""));
  };
  tableSel.onchange = fit;
  fit();
  const written = writesText(grid);
  hint.textContent = own.length === 0 ? t("pageDesigner.noTableYet") : written ? t("pageDesigner.writtenAlreadyTo", { where: written }) : "";
  hint.hidden = hint.textContent === "";
  dialog.querySelector<HTMLButtonElement>("[data-close]")!.onclick = () => dialog.close();
  form.onsubmit = async (event) => {
    event.preventDefault();
    try {
      const steps = ticked();
      const table = tableSel.value;
      const next = await writeGrid(grid.id ?? "", scope, {
        table: table || null,
        columns: picks.map(({ column, select }) => ({ columnId: column.id ?? "", column: select.value || null })),
        steps,
        editor: chosenEditor() || null,
      });
      dialog.close();
      const left = next.codeToFix ?? [];
      if (left.length > 0) codeToFix = { label: grid.label ?? "", lines: left, kind: "unbound" };
      else if (codeToFix?.kind === "unbound") codeToFix = null;
      render(next, false);
      setStatus(steps.length > 0
        ? `${t("pageDesigner.gridWrittenTo", { label: grid.label ?? "", table, steps: steps.map(stepName).join(", ") })}${openedText(next)}`
        : t("pageDesigner.isNotWrittenTo", { label: grid.label ?? "", where: table }));
    } catch (error) {
      errorBox.textContent = errorText(error);
      errorBox.hidden = false;
    }
  };
  dialog.showModal();
  tableSel.focus();
}

// An input that is not a field: plain HTML on the page (its value is never sent or kept; page.js reads
// it: page.root.querySelector('[name="StartDate"]')). Named after its label.
function localInput(label: string, type: string): Element {
  const name = label.replace(/[^A-Za-z0-9 ]/g, "").split(" ").filter(Boolean).map((w) => w[0]!.toUpperCase() + w.slice(1)).join("") || "Input";
  // The same look as a field's (.field: its label over its box).
  const box = markup('<label class="field bpm-local"><input></label>');
  const input = box.querySelector("input")!;
  box.insertBefore(box.ownerDocument.createTextNode(label), input);
  input.setAttribute("name", name);
  input.setAttribute("type", type === "Number" || type === "Decimal" ? "number" : type === "Date" ? "date" : type === "DateTime" ? "datetime-local" : type === "Bool" ? "checkbox" : "text");
  if (type === "Decimal") input.setAttribute("step", "any");
  return box;
}

// ---- The process's own tables (SDK 1.7) ------------------------------------------------------

function openTableClass(path: string | null): void {
  if (!path) {
    setStatus(t("pageDesigner.classNotInFolder"));
    return;
  }
  const editor = chosenEditor();
  void openCodeAt(templateId, editor, path, null).then(() => setStatus(t("pageDesigner.openedFileIn", { file: fileName(path), editor }))).catch(showError);
}

// "+ New table" (a name and columns) and a table's "Edit table…" (existing: its name, fixed; 2026-12-02 - it was "Add
// column…") - one dialog, one column row (name, type, what a reference points to, length, required, remove). A new table's
// class is written once and opened. Editing, the table's columns are rows like the new ones: renamed, changed, removed (×,
// undone with ↺) or added; Save asks the backend what it would do first (checkTableEdit) and, when a value would be lost or
// other code uses a renamed or removed column, says so in a confirm bar before anything is written (editTable): the class,
// the designer's lines that use the columns, and a migration that changes the table on every database.
function openTableDialog(existing: string | null = null): void {
  const dialog = element<HTMLDialogElement>("table-dialog");
  const form = dialog.querySelector("form")!;
  const errorBox = dialog.querySelector<HTMLElement>("[data-error]")!;
  const rows = dialog.querySelector<HTMLElement>("[data-rows]")!;
  const name = form.elements.namedItem("name") as HTMLInputElement;
  name.value = existing ?? "";
  dialog.querySelector<HTMLElement>("[data-name]")!.hidden = existing !== null;
  dialog.querySelector<HTMLElement>("[data-hint]")!.textContent = existing !== null
    ? t("pageDesigner.editTableLong")
    : t("pageDesigner.newTableLong");
  element("table-dialog-title").textContent = existing === null ? t("pageDesigner.addTable") : t("pageDesigner.editTableTitle", { table: existing });
  dialog.querySelector<HTMLElement>("[data-submit]")!.textContent = existing === null ? t("pageDesigner.addTable") : t("common.save");
  errorBox.hidden = true;
  dialog.querySelector(".confirm-bar")?.remove();
  rows.replaceChildren();
  // What a reference can point to: this process's tables (the new one too) and the shared and product tables that have an Id
  // (another process's table is pointed to in the class itself, [References(typeof(...))] by its full name).
  const targets = (): string[] => [
    ...new Set([
      name.value.trim(),
      ...(design?.processTables ?? []).map((t) => t.name ?? ""),
      ...(design?.dataTables ?? []).filter((t) => t.hasId && !t.process).map((t) => t.name ?? ""),
    ]),
  ].filter(Boolean);

  // A column row: a new one (column null; given: one of the columns every table has at first), or one the table has (its compiled
  // column: data-was holds its name now).
  const addRow = (column: DataColumnDto | null = null, given: (typeof EVERY_TABLE)[number] | null = null): void => {
    const row = document.createElement("li");
    row.className = "table-column-row";
    if (column) row.dataset.was = column.name ?? "";
    const columnName = document.createElement("input");
    columnName.placeholder = t("pageDesigner.columnExample");
    columnName.maxLength = 100;
    columnName.value = column?.name ?? given?.name ?? "";
    columnName.setAttribute("aria-label", t("pageDesigner.columnName"));
    const type = document.createElement("select");
    type.setAttribute("aria-label", t("common.type"));
    const now = column ? dialogType(column) : null;
    if (!column) type.append(...(design?.tableColumnTypes ?? []).map((t) => new Option(typeLabel(t), t)));
    else {
      // A column's type changes only from Number to Decimal; any other stays as it is (one the dialog does not offer, by its name).
      const choices = now === null ? [] : now === "Number" ? ["Number", "Decimal"] : [now];
      type.append(...(now === null ? [new Option((column.type ?? "").replace(/\?$/, ""), "")] : choices.map((t) => new Option(typeLabel(t), t))));
      type.value = now ?? "";
      type.disabled = choices.length < 2;
      type.title = t("pageDesigner.typeChangeHint");
    }
    const target = document.createElement("select");
    target.setAttribute("aria-label", t("pageDesigner.pointsTo"));
    if (column?.references) target.append(new Option(column.references, column.references)); // chosen at first (fit lists the rest)
    const length = document.createElement("input");
    length.type = "number";
    length.min = "1";
    length.max = "4000";
    length.placeholder = t("pageDesigner.any");
    length.value = column?.length != null ? String(column.length) : "";
    length.setAttribute("aria-label", t("pageDesigner.length"));
    if (given) type.value = given.type;
    const required = document.createElement("input");
    required.type = "checkbox";
    required.checked = column?.isRequired === true || given?.required === true;
    required.setAttribute("aria-label", t("common.required"));
    const remove = textElement("button", "×", "page-remove");
    remove.type = "button";
    remove.title = t("pageDesigner.removeColumn");
    remove.setAttribute("aria-label", t("pageDesigner.removeColumn"));
    const controls = [columnName, type, target, length, required];
    remove.addEventListener("click", () => {
      if (!column) {
        row.remove();
        return;
      }
      // A column the table has is marked, not dropped from the list: ↺ keeps it after all.
      const removing = !row.classList.contains("is-removed");
      row.classList.toggle("is-removed", removing);
      for (const control of controls) control.disabled = removing || (control === type && type.options.length < 2);
      remove.textContent = removing ? "↺" : "×";
      remove.title = removing ? t("pageDesigner.keepColumn") : t("pageDesigner.removeColumn");
      remove.setAttribute("aria-label", remove.title);
      remove.setAttribute("aria-pressed", String(removing));
    });
    // Only what fits the type: a reference chooses a table (a new one is named after it), text a length.
    const fit = (): void => {
      target.hidden = type.value !== "Reference";
      length.hidden = type.value !== "Text";
      if (!target.hidden) {
        const chosen = target.value;
        target.replaceChildren(new Option(column ? t("pageDesigner.noTableOption") : t("pageDesigner.chooseTable"), ""), ...targets().map((name) => new Option(name, name)));
        target.value = chosen;
      }
    };
    type.addEventListener("change", fit);
    target.addEventListener("focus", fit);
    target.addEventListener("change", () => {
      if (!column && target.value && !columnName.value.trim()) columnName.value = `${target.value}Id`;
    });
    row.append(columnName, type, target, length, required, remove);
    rows.append(row);
    fit();
    if (!column && !given) columnName.focus();
  };
  // The columns every table has at first (2026-12-06, owner: as the product's own tables): rows like a new column's, made with the
  // table unless taken off with ×; editing a table without them, they come the same way.
  const everyTable = (has: string[]): void => {
    for (const given of EVERY_TABLE) if (!has.some((h) => h.toLowerCase() === given.name.toLowerCase())) addRow(null, given);
  };

  // The rows as the backend takes them: each the table has (was) - removed or as it is to be -, then the new ones with a name.
  const editedColumns = (): EditColumnRequest[] =>
    [...rows.querySelectorAll<HTMLElement>(".table-column-row")]
      .map((row) => {
        const [columnName, length] = [...row.querySelectorAll<HTMLInputElement>("input:not([type=checkbox])")];
        const [type, target] = [...row.querySelectorAll<HTMLSelectElement>("select")];
        const chosen = type!.value || null;
        return {
          was: row.dataset.was ?? null,
          name: columnName!.value.trim(),
          type: chosen,
          references: chosen === "Reference" ? target!.value || null : null,
          length: chosen === "Text" && length!.value ? Number(length!.value) : null,
          required: row.querySelector<HTMLInputElement>("input[type=checkbox]")!.checked,
          remove: row.classList.contains("is-removed"),
        };
      })
      .filter((c) => c.was !== null || c.name !== "");

  const showProblem = (error: unknown): void => {
    errorBox.textContent = errorText(error);
    errorBox.hidden = false;
  };

  // Saved: the class, the designer's lines and the migration are written (confirmed: what is lost was shown and accepted).
  const applyEdit = async (table: string, files: string[], confirmed: boolean): Promise<void> => {
    const next = await editTable(templateId, scope, table, { columns: editedColumns(), confirmed });
    const left = next.codeToFix ?? [];
    if (left.length > 0) codeToFix = { label: table, lines: left, kind: "edited" };
    else if (codeToFix?.kind === "edited") codeToFix = null;
    render(next, false);
    dialog.close();
    showTable(table);
    setStatus(t("pageDesigner.tableChanged", { table, files: files.map(fileName).join(", ") }));
  };

  // What saving does, in a confirm bar above the buttons: a sentence per change, what is lost, the lines to change after.
  const confirmEdit = (table: string, plan: TableEditDto): void => {
    dialog.querySelector(".confirm-bar")?.remove();
    const bar = document.createElement("div");
    bar.className = "confirm-bar table-edit-plan";
    const changes = document.createElement("ul");
    changes.append(...(plan.changes ?? []).map((text) => textElement("li", text)));
    bar.append(textElement("p", t("pageDesigner.savingDoes")), changes);
    for (const text of plan.confirm ?? []) bar.append(textElement("p", text, "table-edit-loss"));
    const lines = plan.codeToChange ?? [];
    if (lines.length > 0)
      bar.append(textElement("p", t("pageDesigner.linesUseColumn", { lines: lines.join(", ") })));
    const loses = (plan.confirm ?? []).length > 0;
    const yes = textElement("button", loses ? t("pageDesigner.deleteValuesSave") : t("common.save"), loses ? "btn-danger" : "btn-primary");
    yes.type = "button";
    const no = textElement("button", t("common.cancel"), "btn-link");
    no.type = "button";
    no.addEventListener("click", () => bar.remove());
    yes.addEventListener("click", () => void applyEdit(table, plan.files ?? [], loses).catch(showProblem));
    const actions = document.createElement("div");
    actions.className = "confirm-actions";
    actions.append(no, yes);
    bar.append(actions);
    form.querySelector(".form-actions")!.before(bar);
    yes.focus();
  };

  dialog.querySelector<HTMLButtonElement>("[data-add-column]")!.onclick = () => addRow();
  dialog.querySelector<HTMLButtonElement>("[data-close]")!.onclick = () => dialog.close();
  form.onsubmit = async (event) => {
    event.preventDefault();
    errorBox.hidden = true;
    dialog.querySelector(".confirm-bar")?.remove();
    try {
      if (existing !== null) {
        const plan = await checkTableEdit(templateId, existing, { columns: editedColumns() });
        if ((plan.changes ?? []).length === 0) {
          showProblem(new Error(t("pageDesigner.nothingChanges")));
          return;
        }
        if ((plan.confirm ?? []).length === 0 && (plan.codeToChange ?? []).length === 0) await applyEdit(existing, plan.files ?? [], false);
        else confirmEdit(existing, plan);
        return;
      }
      const columns = editedColumns().map(({ name: column, type, references, length, required }) => ({ name: column, type, references, length, required }));
      render(await addTable(templateId, scope, { name: name.value.trim(), columns, editor: chosenEditor() || null }), false);
      setStatus(t("pageDesigner.tableWritten", { table: name.value.trim() }));
      dialog.close();
      showTable(name.value.trim());
    } catch (error) {
      showProblem(error);
    }
  };
  dialog.showModal();
  // A new table starts at its name; editing, the table's columns (its compiled ones, the Id left out as in the row's count)
  // with one empty row under them for a new column.
  if (existing === null) {
    everyTable([]);
    name.focus();
    return;
  }
  const columns = ((design?.dataTables ?? []).find((t) => t.isOwn && t.name === existing)?.columns ?? []).filter((c) => c.name !== "Id");
  for (const column of columns) addRow(column);
  everyTable(columns.map((c) => c.name ?? ""));
  addRow();
}

// The columns every table has at first (2026-12-06; the root CLAUDE.md's IsDeleted and a row's own times): IsDeleted - a row is
// removed from use, never deleted -, CreatedAt and UpdatedAt, which the data store fills itself (SDK 1.16: a DateTime CreatedAt, a
// DateTime? UpdatedAt).
const EVERY_TABLE = [
  { name: "IsDeleted", type: "YesNo", required: true },
  { name: "CreatedAt", type: "Date", required: true },
  { name: "UpdatedAt", type: "Date", required: false },
] as const;

// The table dialog's type of a column the table has (its C# type, DataColumnDto.type); null: one the dialog does not offer
// (an enum, a long, a double) - it stays as it is.
const DIALOG_TYPES: Record<string, string> = { String: "Text", Int32: "Number", Decimal: "Decimal", DateTime: "Date", Boolean: "YesNo", Guid: "Reference" };

function dialogType(column: DataColumnDto): string | null {
  return DIALOG_TYPES[(column.type ?? "").replace(/\?$/, "")] ?? null;
}

// A table column's type as the table dialog names it ("Yes/No"); one it does not know as it is.
const TABLE_TYPES: Record<string, TextKey> = {
  Text: "pageDesigner.text", Number: "pageDesigner.number", Decimal: "pageDesigner.decimal", Date: "common.date", YesNo: "pageDesigner.yesNo",
  Reference: "pageDesigner.reference",
};

function typeLabel(type: string): string {
  const key = TABLE_TYPES[type];
  return key === undefined ? type : t(key);
}

// A table just added is shown where it went: "+ New table" sits in the Tables header, which is usually closed, so
// the section and its group open and the row comes into sight (the backend may have capitalised the name).
function showTable(table: string): void {
  const list = element("process-tables");
  element<HTMLDetailsElement>("tables-panel").open = true;
  const group = list.closest("details");
  if (group) group.open = true;
  [...list.querySelectorAll<HTMLElement>("[data-table]")]
    .find((item) => item.dataset.table?.toLowerCase() === table.toLowerCase())
    ?.scrollIntoView({ block: "nearest" });
}

// The process's code runs now (<bpm-code-state> "code-ran"): what it made - a new table, a command - is read again,
// so a table stops being "made when its code compiles" and the Add dialogs can read and write it. An unsaved page
// stays as it is (render keeps the draft).
async function readAfterCompile(): Promise<void> {
  try {
    const next = await getPageDesign(templateId, scope);
    // The code compiles again: what a deleted field left in the C# was changed. A page's lines are not compiled: they stay
    // named until another field is deleted.
    if ((next.codeErrors ?? []).length === 0 && codeToFix?.kind === "edited") codeToFix = null;
    if ((next.codeErrors ?? []).length === 0 && codeToFix?.kind === "deleted") {
      const pageLines = codeToFix.lines.filter((line) => !isCSharpLine(line));
      codeToFix = pageLines.length > 0 ? { ...codeToFix, lines: pageLines } : null;
    }
    render(next, false);
  } catch (error) {
    showError(error);
  }
}

// The editor files open in ("" on a machine without one).
function chosenEditor(): string {
  return editor;
}

// Another editor chosen in "Open file ▾": remembered for the next visit (the flow designer's code dialog reads it too).
function chooseEditor(next: string): void {
  editor = next;
  try {
    localStorage.setItem(EDITOR_KEY, next);
  } catch {
    // not remembered; this visit still uses it
  }
  renderFiles();
}

// A "file:line" of the C# (compiled) rather than of a page (page.js, page.css).
function isCSharpLine(place: string): boolean {
  return /\.cs:\d+$/i.test(place);
}

function hasPageFile(): boolean {
  return (design?.files ?? []).some((f) => fileName(f) === "page.html");
}

function fileName(path: string): string {
  return path.split(/[\\/]/).pop() ?? path;
}

function readRemembered(): string | null {
  try {
    return localStorage.getItem(EDITOR_KEY);
  } catch {
    return null;
  }
}

async function run(send: () => Promise<PageDesignDto>, done: string, fresh = false): Promise<void> {
  hideError();
  setStatus(t("common.saving"));
  try {
    render(await send(), fresh);
    setStatus(done);
  } catch (error) {
    setStatus("");
    showError(error);
  }
}

function setStatus(text: string): void {
  const status = element("save-status");
  status.textContent = text;
  status.title = text; // the toolbar cuts a long one; the whole text on hover
}
