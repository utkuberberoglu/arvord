import {
  addTemplate, createStatus, deleteTemplate, getTicketSettings, saveDefinitions, saveProjectTemplates, saveSetups, saveTemplate, type DefinitionList,
} from "../api/ticketSettings.js";
import { getDefaultPermissions, setDefaultPermission } from "../api/projectPermissions.js";
import type { DefinitionItemRequest, FlowAssigneeDto, SaveWorkflowRequest, SetupRequest, TicketSettingsDto } from "../api/types.js";
import { assigneeChip, assigneeRequests } from "../components/assignee-picker.js";
import "../components/detailed-permissions.js";
import type { DetailedPermissions } from "../components/detailed-permissions.js";
import { familyName, featureName } from "../components/project-tabs.js";
import { STATUS_CATEGORIES, type WorkflowEditor } from "../components/workflow-editor.js";
import { element, errorText, hideError, showError, textElement } from "../dom.js";
import { t, type TextKey } from "../i18n.js";

// Administration → Work tracking (user decision 2026-10-30): the definitions every project shares and the workflow
// templates a new project copies. Each list is one card edited in place - a row's name, its detail (a type's kind, a
// status's category, a link type's other side, a field's type and choices), its order - and saved whole; a row taken
// away goes only when nothing uses it (the backend says so). "In use" on a row says what holds it. A template is
// edited with the workflow editor (the same one a project's Settings use). A project template (what a new project
// starts from: its family, the workflow template it copies, its ticket types, its features) is a row of its own list,
// saved whole the same way. A company setup (what a shared-setup project uses as it is: its ticket types, the workflow
// each follows, each type's custom fields in order) is a row of the Setups list, saved whole too; a setup a project
// shares cannot be removed, and the backend says when tickets keep a type in it. Every answer is the whole page
// afterwards. The Default permissions card (the company's rule for each detailed permission, every project without its
// own follows it) is <bpm-detailed-permissions> - the same card a project's Settings show - and reads and saves by itself.

let shown: TicketSettingsDto = {};
let saving = false;
let setups: SetupRow[] = []; // the Setups card as edited now

/** A row being edited: its Id (null: new), name, detail, choices (an Option field's) and what uses it. */
interface Row {
  id: string | null;
  name: string;
  detail: string;
  options: { id: string | null; name: string }[];
  inUse: number;
  /** A status's (2026-12-10): no ticket moves into it any more. */
  passive?: boolean;
  /** A status's: who hears a ticket moved into it; notifyOpen: being chosen. */
  notify?: FlowAssigneeDto[];
  notifyOpen?: boolean;
}

// The statuses' list as drawn (its rows hold what is being edited): a status made from a workflow editor joins it.
let statusList: { spec: ListSpec; rows: Row[] } | null = null;

/** How a list's rows look: its words (the add button, a new row's placeholder, a row with no name), the detail's control
 *  and words, and how "in use" reads. */
interface ListSpec {
  list: DefinitionList;
  container: string;
  add: string;
  fresh: string;
  thisOne: string;
  ordered: boolean;
  detail: { kind: "select"; label: string; choices: [string, string][] } | { kind: "input"; label: string; placeholder: string; wide?: boolean } | null;
  used: (count: number) => string;
  rows: () => Row[];
}

/** A custom field's data types and how they read (the backend's ticket field types). */
const fieldTypes = (): [string, string][] => [
  ["Text", t("ticketSettings.fieldText")], ["Number", t("ticketSettings.fieldNumber")], ["Date", t("common.date")],
  ["Bool", t("ticketSettings.fieldBool")], ["Option", t("ticketSettings.fieldOption")], ["User", t("common.person")],
];

// "N things": the count in words, one or many.
const counted = (one: TextKey, many: TextKey) => (n: number): string => t(n === 1 ? one : many, { count: n });

// The lists, in the screens' language (made when drawn).
const specs = (): ListSpec[] => [
  {
    list: "Types", container: "types", add: t("ticketSettings.addType"), fresh: t("ticketSettings.newType"), thisOne: t("ticketSettings.thisType"),
    ordered: true,
    detail: {
      kind: "select", label: t("ticketSettings.kind"),
      choices: [["Standard", t("ticketSettings.kindStandard")], ["Epic", t("boardPage.epic")], ["SubTask", t("ticketSettings.kindSubTask")]],
    },
    used: counted("ticketSettings.projectOne", "ticketSettings.projectMany"),
    rows: () => (shown.types ?? []).map((type) => ({ id: type.id ?? null, name: type.name ?? "", detail: type.kind ?? "Standard", options: [], inUse: type.inUse ?? 0 })),
  },
  {
    list: "Priorities", container: "priorities", add: t("ticketSettings.addPriority"), fresh: t("ticketSettings.newPriority"),
    thisOne: t("ticketSettings.thisPriority"), ordered: true, detail: null,
    used: counted("backlogPage.ticketOne", "backlogPage.ticketMany"),
    rows: () => rowsOf(shown.priorities ?? []),
  },
  {
    list: "Resolutions", container: "resolutions", add: t("ticketSettings.addResolution"), fresh: t("ticketSettings.newResolution"),
    thisOne: t("ticketSettings.thisResolution"), ordered: true, detail: null,
    used: counted("backlogPage.ticketOne", "backlogPage.ticketMany"),
    rows: () => rowsOf(shown.resolutions ?? []),
  },
  {
    list: "Statuses", container: "statuses", add: t("ticketSettings.addStatus"), fresh: t("ticketSettings.newStatus"),
    thisOne: t("ticketSettings.thisStatus"), ordered: false,
    detail: { kind: "select", label: t("projectsPage.category"), choices: STATUS_CATEGORIES() },
    used: counted("ticketSettings.workflowOne", "ticketSettings.workflowMany"),
    rows: () => rowsOf(shown.statuses ?? []),
  },
  {
    list: "LinkTypes", container: "link-types", add: t("ticketSettings.addLinkType"), fresh: t("ticketSettings.linkFromHint"),
    thisOne: t("ticketSettings.thisLinkType"), ordered: false,
    detail: { kind: "input", label: t("ticketSettings.fromOther"), placeholder: t("ticketSettings.linkToHint") },
    used: counted("ticketSettings.linkOne", "ticketSettings.linkMany"),
    rows: () => rowsOf(shown.linkTypes ?? []),
  },
  {
    list: "Fields", container: "fields", add: t("ticketSettings.addFieldRow"), fresh: t("ticketSettings.newField"),
    thisOne: t("ticketSettings.thisField"), ordered: false,
    detail: { kind: "select", label: t("common.type"), choices: fieldTypes() },
    used: counted("ticketSettings.valueOne", "ticketSettings.valueMany"),
    rows: () => rowsOf(shown.fields ?? []),
  },
  {
    list: "Categories", container: "categories", add: t("ticketSettings.addCategory"), fresh: t("ticketSettings.newCategory"),
    thisOne: t("ticketSettings.thisCategory"), ordered: false,
    detail: { kind: "input", label: t("projectsPage.description"), placeholder: t("ticketSettings.categoryHint"), wide: true },
    used: counted("ticketSettings.projectOne", "ticketSettings.projectMany"),
    rows: () => rowsOf(shown.categories ?? []),
  },
];

/** A project template being edited: its Id (null: new), and what a project made from it gets. */
interface TemplateRow {
  id: string | null;
  name: string;
  description: string;
  family: string;
  workflowId: string;
  typeIds: string[];
  features: string[];
}

/** A company setup being edited: its Id (null: new), name, description, its ticket types - each with the workflow it
 *  follows and its custom fields in order - and how many projects share it. */
interface SetupRow {
  id: string | null;
  name: string;
  description: string;
  types: SetupTypeRow[];
  projects: number;
}

interface SetupTypeRow {
  typeId: string;
  workflowId: string;
  fields: { fieldId: string; required: boolean }[];
}

/** The families templates are grouped by in the New project window (the backend's ProjectTemplateFamily). */
const FAMILIES = ["Software", "Business"] as const;

function rowsOf(items: readonly {
  id?: string; name?: string | null; detail?: string | null; inUse?: number; options?: { id?: string; name?: string | null }[] | null;
  isPassive?: boolean; notify?: FlowAssigneeDto[] | null;
}[]): Row[] {
  return items.map((i) => ({
    id: i.id ?? null,
    name: i.name ?? "",
    detail: i.detail ?? "",
    options: (i.options ?? []).map((o) => ({ id: o.id ?? null, name: o.name ?? "" })),
    inUse: i.inUse ?? 0,
    passive: i.isPassive ?? false,
    notify: i.notify ?? [],
  }));
}

export async function renderTicketSettings(): Promise<void> {
  element("setup-add").addEventListener("click", () => {
    const workflowId = shown.workflows?.[0]?.id ?? "";
    // A new setup starts with every company type following the first workflow template; its rows change that.
    setups.push({ id: null, name: "", description: "", types: (shown.types ?? []).map((type) => ({ typeId: type.id ?? "", workflowId, fields: [] })), projects: 0 });
    drawSetups();
    element("setups").querySelector<HTMLInputElement>(".setup-row:last-child input")?.focus();
  });
  element("setups-save").addEventListener("click", () => void save(() => saveSetups(setups.map((r): SetupRequest => ({
    id: r.id,
    name: r.name,
    description: r.description || null,
    types: r.types.map((type) => ({ typeId: type.typeId, workflowId: type.workflowId })),
    fields: r.types.flatMap((type) => type.fields.map((f) => ({ typeId: type.typeId, fieldId: f.fieldId, required: f.required }))),
  }))), element("setups-error")));
  element("template-add").addEventListener("click", () => {
    const name = element<HTMLInputElement>("template-name");
    void save(() => addTemplate(name.value)).then(() => (name.value = ""));
  });
  element("templates").addEventListener("workflow-save", (event) => {
    const id = event.target instanceof HTMLElement ? event.target.dataset["id"] ?? "" : "";
    void save(() => saveTemplate(id, (event as CustomEvent<SaveWorkflowRequest>).detail));
  });
  // A status made in a template's editor: it joins that workflow and the statuses' list (what is being edited stays).
  element("templates").addEventListener("status-create", (event) => {
    const editor = event.target as WorkflowEditor;
    const { name, category } = (event as CustomEvent<{ name: string; category: string }>).detail;
    hideError();
    void createStatus(name, category).then((status) => {
      shown.allStatuses = [...(shown.allStatuses ?? []), status];
      editor.addNewStatus(status);
      if (statusList) {
        statusList.rows.push({ id: status.id ?? null, name: status.name ?? "", detail: status.category ?? "", options: [], inUse: 0, passive: false, notify: [] });
        drawList(statusList.spec, statusList.rows);
      }
    }).catch(showError);
  });
  hideError();
  void element<DetailedPermissions>("permissions").load({ own: "General", read: getDefaultPermissions, write: setDefaultPermission });
  try {
    shown = await getTicketSettings();
    render();
  } catch (error) {
    showError(error);
  }
}

// Every card's Save: the answer is the whole page afterwards (a failed one keeps what is being edited). A card with its
// own error line (Setups) shows the refusal there, where the person is looking.
async function save(send: () => Promise<TicketSettingsDto>, errorBox?: HTMLElement): Promise<void> {
  if (saving) return;
  saving = true;
  element("settings-saving").textContent = t("common.saving");
  hideError();
  if (errorBox) errorBox.hidden = true;
  try {
    shown = await send();
    render();
    element("settings-saving").textContent = t("projectSettings.saved");
  } catch (error) {
    if (errorBox) {
      errorBox.textContent = errorText(error);
      errorBox.hidden = false;
    } else {
      showError(error);
    }
    element("settings-saving").textContent = "";
  } finally {
    saving = false;
  }
}

function render(): void {
  element("settings").hidden = false;
  for (const spec of specs()) drawList(spec, spec.rows());
  drawTemplates();
  setups = (shown.setups ?? []).map((s) => ({
    id: s.id ?? null,
    name: s.name ?? "",
    description: s.description ?? "",
    // A type's fields keep the order they come in (the setup's order).
    types: (s.types ?? []).map((type) => ({
      typeId: type.typeId ?? "",
      workflowId: type.workflowId ?? "",
      fields: (s.fields ?? []).filter((f) => f.typeId === type.typeId).map((f) => ({ fieldId: f.fieldId ?? "", required: f.required === true })),
    })),
    projects: s.projects ?? 0,
  }));
  element("setups-error").hidden = true;
  drawSetups();
  drawProjectTemplates((shown.projectTemplates ?? []).map((template) => ({
    id: template.id ?? null,
    name: template.name ?? "",
    description: template.description ?? "",
    family: template.family ?? FAMILIES[0],
    workflowId: template.workflowId ?? "",
    typeIds: [...(template.typeIds ?? [])],
    features: [...(template.features ?? [])],
  })));
}

// ---- A definition list ------------------------------------------------------------------------

function drawList(spec: ListSpec, rows: Row[]): void {
  if (spec.list === "Statuses") statusList = { spec, rows };
  const box = element(spec.container);
  const redraw = (): void => drawList(spec, rows);
  const list = document.createElement("ol");
  list.className = "definition-list";
  rows.forEach((row, index) => list.append(drawRow(spec, rows, row, index, redraw)));
  const add = textElement("button", spec.add, "btn-link");
  add.type = "button";
  add.addEventListener("click", () => {
    rows.push({ id: null, name: "", detail: spec.detail?.kind === "select" ? spec.detail.choices[0]![0] : "", options: [], inUse: 0, passive: false, notify: [] });
    redraw();
    box.querySelector<HTMLInputElement>(".definition-row:last-child input")?.focus();
  });
  const saveButton = textElement("button", t("common.save"), "btn-primary");
  saveButton.type = "button";
  saveButton.addEventListener("click", () => void save(() => saveDefinitions(spec.list, rows.map((r): DefinitionItemRequest => ({
    id: r.id,
    name: r.name,
    detail: r.detail,
    options: r.options.map((o) => ({ id: o.id, name: o.name, detail: null })),
    ...(spec.list === "Statuses" ? { passive: r.passive ?? false, notify: assigneeRequests(r.notify ?? []) } : {}),
  })))));
  const actions = document.createElement("div");
  actions.className = "card-actions";
  actions.append(add, saveButton);
  box.replaceChildren(list, actions);
}

function drawRow(spec: ListSpec, rows: Row[], row: Row, index: number, redraw: () => void): HTMLLIElement {
  const item = document.createElement("li");
  item.className = "definition-row";
  if (spec.list === "Statuses") item.dataset["category"] = row.detail;

  const name = document.createElement("input");
  name.value = row.name;
  name.placeholder = spec.fresh;
  name.setAttribute("aria-label", spec.list === "LinkTypes" ? t("ticketSettings.fromThis") : t("common.name"));
  name.addEventListener("input", () => (row.name = name.value));
  item.append(name);

  if (spec.detail?.kind === "select") {
    const select = document.createElement("select");
    select.setAttribute("aria-label", spec.detail.label);
    select.append(...spec.detail.choices.map(([value, label]) => new Option(label, value)));
    select.value = row.detail;
    select.addEventListener("change", () => {
      row.detail = select.value;
      redraw();
    });
    item.append(select);
    if (spec.list === "Statuses") item.append(passiveChip(row), notifyCell(row, redraw));
  } else if (spec.detail?.kind === "input") {
    const input = document.createElement("input");
    if (spec.detail.wide) input.className = "definition-wide";
    input.value = row.detail;
    input.placeholder = spec.detail.placeholder;
    input.setAttribute("aria-label", spec.detail.label);
    input.addEventListener("input", () => (row.detail = input.value));
    item.append(input);
  }
  if (row.inUse > 0) {
    const chip = textElement("span", spec.used(row.inUse), "settings-chip is-own");
    chip.title = t("ticketSettings.inUse");
    item.append(chip);
  }
  if (spec.ordered) {
    item.append(
      small("↑", t("releasesPage.moveUp"), index === 0, () => {
        [rows[index - 1], rows[index]] = [rows[index]!, rows[index - 1]!];
        redraw();
      }),
      small("↓", t("releasesPage.moveDown"), index === rows.length - 1, () => {
        [rows[index + 1], rows[index]] = [rows[index]!, rows[index + 1]!];
        redraw();
      }),
    );
  }
  item.append(small("×", t("releasesPage.removeNamed", { name: row.name || spec.thisOne }), false, () => {
    rows.splice(index, 1);
    redraw();
  }));

  // An Option field's choices, written with commas; a choice keeps its Id while its name stays.
  if (spec.list === "Fields" && row.detail === "Option") {
    const choices = document.createElement("input");
    choices.className = "definition-choices";
    choices.value = row.options.map((o) => o.name).join(", ");
    choices.placeholder = t("ticketSettings.choicesHint");
    choices.setAttribute("aria-label", t("ticketSettings.choicesOf", { name: row.name }));
    choices.addEventListener("change", () => {
      const before = row.options;
      row.options = choices.value.split(",").map((n) => n.trim()).filter((n) => n !== "")
        .map((n) => ({ id: before.find((o) => o.name.toLocaleLowerCase() === n.toLocaleLowerCase())?.id ?? null, name: n }));
    });
    item.append(choices);
  }
  if (spec.list === "Statuses" && row.notifyOpen) item.append(notifyEditor(row, redraw));
  return item;
}

// ---- A status's settings (2026-12-10) ---------------------------------------------------------

// Passive: no ticket moves into it any more; the tickets in it may still leave.
function passiveChip(row: Row): HTMLLabelElement {
  const box = document.createElement("input");
  box.type = "checkbox";
  box.checked = row.passive === true;
  box.addEventListener("change", () => (row.passive = box.checked));
  const chip = textElement("label", "", "check-chip");
  chip.title = t("ticketSettings.passiveHint");
  chip.append(box, t("ticketSettings.passive"));
  return chip;
}

// Who hears a ticket moved into it: its people as chips (a denied one struck through), or only the ticket's people.
function notifyCell(row: Row, redraw: () => void): HTMLElement {
  const cell = document.createElement("div");
  cell.className = "workflow-who";
  const notify = row.notify ?? [];
  if (notify.length === 0) cell.append(textElement("span", t("ticketSettings.notifyNobody"), "workflow-who-all"));
  for (const target of notify) cell.append(assigneeChip(target.type, target.name, Boolean(target.isExcluded)));
  const change = textElement("button", row.notifyOpen ? t("common.close") : t("ticketSettings.notifyChange"), "btn-link");
  change.type = "button";
  change.setAttribute("aria-expanded", String(row.notifyOpen === true));
  change.setAttribute("aria-label", t("ticketSettings.notifyChangeLabel", { name: row.name }));
  change.addEventListener("click", () => {
    row.notifyOpen = !row.notifyOpen;
    redraw();
  });
  cell.append(change);
  return cell;
}

// The list chosen as a move's "Who" is: the people, positions and departments, a denied one winning (saved with the list).
function notifyEditor(row: Row, redraw: () => void): HTMLElement {
  const box = document.createElement("div");
  box.className = "definition-choices workflow-who-edit";
  const picker = document.createElement("bpm-assignee-picker");
  picker.forMembers = true;
  picker.options = shown.whoChoices ?? [];
  picker.value = row.notify ?? [];
  picker.addEventListener("change", () => (row.notify = picker.value));
  const done = textElement("button", t("common.done"), "btn-secondary");
  done.type = "button";
  done.addEventListener("click", () => {
    row.notifyOpen = false;
    redraw();
  });
  const actions = document.createElement("div");
  actions.className = "card-actions";
  actions.append(done);
  box.append(textElement("p", t("ticketSettings.notifyHint"), "form-text"), picker, actions);
  queueMicrotask(() => picker.querySelector<HTMLInputElement>(".picker-search")?.focus());
  return box;
}

function small(text: string, label: string, disabled: boolean, run: () => void): HTMLButtonElement {
  const button = textElement("button", text, "btn-link");
  button.type = "button";
  button.disabled = disabled;
  button.title = label;
  button.setAttribute("aria-label", label);
  button.addEventListener("click", run);
  return button;
}

// ---- Workflow templates ---------------------------------------------------------------------------

function drawTemplates(): void {
  const templates = shown.workflows ?? [];
  element("templates").replaceChildren(...templates.map((w) => {
    const box = document.createElement("div");
    box.className = "template";
    const head = document.createElement("div");
    head.className = "template-head";
    head.append(textElement("strong", w.name ?? ""));
    if (templates.length > 1) {
      const remove = textElement("button", t("ticketSettings.removeTemplateAsk"), "btn-link");
      remove.type = "button";
      remove.addEventListener("click", () => {
        if (remove.dataset["sure"]) void save(() => deleteTemplate(w.id ?? ""));
        else {
          remove.dataset["sure"] = "1";
          remove.textContent = t("ticketSettings.clickAgain");
        }
      });
      head.append(remove);
    }
    const editor = document.createElement("bpm-workflow-editor");
    editor.dataset["id"] = w.id ?? "";
    editor.data = { workflow: w, statuses: shown.allStatuses ?? [], targets: shown.whoChoices ?? [], canAddStatus: true };
    box.append(head, editor);
    return box;
  }));
}

// ---- Company setups -------------------------------------------------------------------------------

function drawSetups(): void {
  element("setups").replaceChildren(...setups.map((row, index) => setupRow(row, index)));
  element("setups-none").hidden = setups.length > 0;
}

// A setup as a tile: its name, how many projects share it and its removal on top; its description; then a table of its
// ticket types - each with its workflow and, in its row, its custom fields in order.
function setupRow(row: SetupRow, index: number): HTMLLIElement {
  const item = document.createElement("li");
  item.className = "definition-row setup-row";

  const name = document.createElement("input");
  name.value = row.name;
  name.maxLength = 200;
  name.placeholder = t("ticketSettings.newSetup");
  name.setAttribute("aria-label", t("common.name"));
  name.addEventListener("input", () => (row.name = name.value));

  const sharing = row.projects;
  const chip = textElement("span", sharing === 0 ? t("ticketSettings.sharedByNone")
    : t(sharing === 1 ? "ticketSettings.sharedByOne" : "ticketSettings.sharedByMany", { count: sharing }),
  `settings-chip${sharing > 0 ? " is-own" : ""}`);
  const remove = small("×", sharing > 0 ? t("ticketSettings.setupStays", { name: row.name })
    : t("releasesPage.removeNamed", { name: row.name || t("ticketSettings.thisSetup") }), sharing > 0, () => {
    setups.splice(index, 1);
    drawSetups();
  });

  const description = document.createElement("input");
  description.className = "definition-choices";
  description.value = row.description;
  description.maxLength = 2000;
  description.placeholder = t("ticketSettings.setupHint");
  description.setAttribute("aria-label", t("releasesPage.descriptionOf", { name: row.name || t("ticketSettings.theSetup") }));
  description.addEventListener("input", () => (row.description = description.value));

  item.append(name, chip, remove, description, setupTypes(row));
  return item;
}

function setupTypes(row: SetupRow): HTMLDivElement {
  const types = shown.types ?? [];
  const typeName = (id: string): string => types.find((type) => type.id === id)?.name ?? "";
  const box = document.createElement("div");
  box.className = "setup-types-box";

  const head = document.createElement("tr");
  head.append(textElement("th", t("ticketSettings.ticketType")), textElement("th", t("projectSettings.workflow")), textElement("th", t("ticketSettings.fieldsInOrder")), textElement("th", ""));
  const thead = document.createElement("thead");
  thead.append(head);
  const body = document.createElement("tbody");
  body.append(...row.types.map((setupType, index) => {
    // The type: its square by its kind, then a choice of the company types this setup does not use yet (and its own).
    const mark = textElement("span", "", "ticket-type");
    mark.dataset["kind"] = types.find((x) => x.id === setupType.typeId)?.kind ?? "";
    const type = document.createElement("select");
    type.setAttribute("aria-label", t("ticketSettings.ticketType"));
    type.append(...types.filter((x) => x.id === setupType.typeId || !row.types.some((y) => y.typeId === x.id))
      .map((x) => new Option(x.name ?? "", x.id ?? "")));
    type.value = setupType.typeId;
    type.addEventListener("change", () => {
      setupType.typeId = type.value;
      drawSetups();
    });
    const typeBox = textElement("span", "", "setup-type");
    typeBox.append(mark, type);
    const typeCell = document.createElement("td");
    typeCell.append(typeBox);

    const workflow = document.createElement("select");
    workflow.setAttribute("aria-label", t("ticketSettings.workflowOf", { type: typeName(setupType.typeId) }));
    workflow.append(...(shown.workflows ?? []).map((w) => new Option(w.name ?? "", w.id ?? "")));
    workflow.value = setupType.workflowId;
    workflow.addEventListener("change", () => (setupType.workflowId = workflow.value));
    const workflowCell = document.createElement("td");
    workflowCell.append(workflow);

    const fieldsCell = document.createElement("td");
    fieldsCell.append(setupFields(setupType, typeName(setupType.typeId)));

    const removeCell = document.createElement("td");
    removeCell.className = "num";
    removeCell.append(small("×", t("ticketSettings.typeOut", { type: typeName(setupType.typeId) || t("projectSettings.theType") }), false, () => {
      row.types.splice(index, 1);
      drawSetups();
    }));
    const tr = document.createElement("tr");
    tr.append(typeCell, workflowCell, fieldsCell, removeCell);
    return tr;
  }));
  const table = document.createElement("table");
  table.className = "table setup-types";
  table.append(thead, body);
  const scroll = document.createElement("div");
  scroll.className = "table-scroll";
  scroll.append(table);

  const unused = types.filter((x) => !row.types.some((y) => y.typeId === x.id));
  const add = textElement("button", t("ticketSettings.addAType"), "btn-link");
  add.type = "button";
  add.disabled = unused.length === 0;
  if (unused.length === 0) add.title = t("ticketSettings.everyType");
  add.addEventListener("click", () => {
    const next = unused[0];
    if (!next) return;
    row.types.push({ typeId: next.id ?? "", workflowId: shown.workflows?.[0]?.id ?? "", fields: [] });
    drawSetups();
  });
  box.append(row.types.length > 0 ? scroll : textElement("p", t("ticketSettings.noTypeYet"), "ticket-note"), add);
  return box;
}

// A type's custom fields in a setup, in order: each a company field with Required (a new ticket must fill it), its
// place and ×.
function setupFields(type: SetupTypeRow, typeName: string): HTMLDivElement {
  const fields = shown.fields ?? [];
  const kinds = new Map(fieldTypes());
  const label = (f: { name?: string | null; detail?: string | null }): string =>
    `${f.name ?? ""} (${kinds.get(f.detail ?? "") ?? f.detail ?? ""})`;
  const box = document.createElement("div");
  box.className = "setup-fields";
  const list = document.createElement("ol");
  list.className = "setup-field-list";
  list.append(...type.fields.map((f, index) => {
    const select = document.createElement("select");
    select.setAttribute("aria-label", t("ticketSettings.fieldOf", { number: index + 1, type: typeName }));
    select.append(...fields.filter((x) => x.id === f.fieldId || !type.fields.some((y) => y.fieldId === x.id))
      .map((x) => new Option(label(x), x.id ?? "")));
    select.value = f.fieldId;
    select.addEventListener("change", () => {
      f.fieldId = select.value;
      drawSetups();
    });
    const required = checkChip(t("common.required"), f.required, (on) => (f.required = on));
    required.title = t("projectSettings.requiredHint");
    const line = document.createElement("li");
    line.className = "setup-field";
    line.append(select, required,
      small("↑", t("releasesPage.moveUp"), index === 0, () => {
        [type.fields[index - 1], type.fields[index]] = [type.fields[index]!, type.fields[index - 1]!];
        drawSetups();
      }),
      small("↓", t("releasesPage.moveDown"), index === type.fields.length - 1, () => {
        [type.fields[index + 1], type.fields[index]] = [type.fields[index]!, type.fields[index + 1]!];
        drawSetups();
      }),
      small("×", t("projectSettings.takeFieldOff", { field: fields.find((x) => x.id === f.fieldId)?.name ?? t("projectSettings.theField"), type: typeName }), false, () => {
        type.fields.splice(index, 1);
        drawSetups();
      }));
    return line;
  }));
  const unused = fields.filter((x) => !type.fields.some((y) => y.fieldId === x.id));
  const add = textElement("button", t("projectSettings.addField"), "btn-link");
  add.type = "button";
  add.disabled = unused.length === 0;
  if (unused.length === 0) add.title = fields.length === 0 ? t("ticketSettings.noFieldsYet") : t("ticketSettings.everyField");
  add.addEventListener("click", () => {
    const next = unused[0];
    if (!next) return;
    type.fields.push({ fieldId: next.id ?? "", required: false });
    drawSetups();
  });
  if (type.fields.length > 0) box.append(list);
  box.append(add);
  return box;
}

// ---- Project templates ----------------------------------------------------------------------------

function drawProjectTemplates(rows: TemplateRow[]): void {
  const box = element("project-templates");
  const redraw = (): void => drawProjectTemplates(rows);
  const list = document.createElement("ol");
  list.className = "definition-list";
  rows.forEach((row, index) => list.append(projectTemplateRow(rows, row, index, redraw)));
  const add = textElement("button", t("ticketSettings.addProjectTemplate"), "btn-link");
  add.type = "button";
  add.addEventListener("click", () => {
    rows.push({
      id: null,
      name: "",
      description: "",
      family: FAMILIES[0],
      workflowId: shown.workflows?.[0]?.id ?? "",
      typeIds: (shown.types ?? []).map((type) => type.id ?? ""),
      features: [],
    });
    redraw();
    box.querySelector<HTMLInputElement>(".definition-row:last-child input")?.focus();
  });
  const saveButton = textElement("button", t("common.save"), "btn-primary");
  saveButton.type = "button";
  saveButton.addEventListener("click", () => void save(() => saveProjectTemplates(rows.map((r) => ({
    id: r.id,
    name: r.name,
    description: r.description,
    family: r.family,
    workflowId: r.workflowId || null,
    typeIds: r.typeIds,
    features: r.features,
  })))));
  const actions = document.createElement("div");
  actions.className = "card-actions";
  actions.append(add, saveButton);
  box.replaceChildren(list, actions);
}

// A template as a tile: its name, family and workflow template with the order buttons on top; its description; its
// ticket types and features as chips to tick.
function projectTemplateRow(rows: TemplateRow[], row: TemplateRow, index: number, redraw: () => void): HTMLLIElement {
  const item = document.createElement("li");
  item.className = "definition-row project-template-row";
  item.dataset["family"] = row.family;

  const name = document.createElement("input");
  name.value = row.name;
  name.maxLength = 200;
  name.placeholder = t("ticketSettings.newProjectTemplate");
  name.setAttribute("aria-label", t("common.name"));
  name.addEventListener("input", () => (row.name = name.value));

  const family = document.createElement("select");
  family.setAttribute("aria-label", t("ticketSettings.family"));
  family.append(...FAMILIES.map((f) => new Option(familyName(f), f)));
  family.value = row.family;
  family.addEventListener("change", () => {
    row.family = family.value;
    item.dataset["family"] = row.family;
  });

  const workflow = document.createElement("select");
  workflow.setAttribute("aria-label", t("ticketSettings.workflowTemplate"));
  workflow.title = t("ticketSettings.workflowTemplateHint");
  workflow.append(...(shown.workflows ?? []).map((w) => new Option(w.name ?? "", w.id ?? "")));
  workflow.value = row.workflowId;
  workflow.addEventListener("change", () => (row.workflowId = workflow.value));

  item.append(name, family, workflow,
    small("↑", t("releasesPage.moveUp"), index === 0, () => {
      [rows[index - 1], rows[index]] = [rows[index]!, rows[index - 1]!];
      redraw();
    }),
    small("↓", t("releasesPage.moveDown"), index === rows.length - 1, () => {
      [rows[index + 1], rows[index]] = [rows[index]!, rows[index + 1]!];
      redraw();
    }),
    small("×", t("releasesPage.removeNamed", { name: row.name || t("ticketSettings.thisProjectTemplate") }), false, () => {
      rows.splice(index, 1);
      redraw();
    }));

  const description = document.createElement("input");
  description.className = "definition-choices";
  description.value = row.description;
  description.maxLength = 2000;
  description.placeholder = t("ticketSettings.projectTemplateHint");
  description.setAttribute("aria-label", t("releasesPage.descriptionOf", { name: row.name || t("ticketSettings.theTemplate") }));
  description.addEventListener("input", () => (row.description = description.value));

  // A tick adds the item to the list or takes it off, keeping the list's order.
  const toggle = (list: string[], value: string, on: boolean): void => {
    const at = list.indexOf(value);
    if (on && at < 0) list.push(value);
    else if (!on && at >= 0) list.splice(at, 1);
  };
  const types = line(t("ticketSettings.types"), (shown.types ?? []).map((ticketType) => {
    const type = textElement("span", ticketType.name ?? "", "ticket-type");
    type.dataset["kind"] = ticketType.kind ?? "";
    return checkChip(type, row.typeIds.includes(ticketType.id ?? ""), (on) => toggle(row.typeIds, ticketType.id ?? "", on));
  }));
  const features = line(t("projectSettings.features"), (shown.allFeatures ?? []).map((f) => {
    const chip = checkChip(featureName(f), row.features.includes(f), (on) => toggle(row.features, f, on));
    chip.dataset["feature"] = f;
    return chip;
  }));
  item.append(description, types, features);
  return item;
}

/** A labelled line of chips inside a row. */
function line(label: string, chips: HTMLElement[]): HTMLDivElement {
  const box = document.createElement("div");
  box.className = "definition-line";
  box.append(textElement("span", label, "definition-label"), ...chips);
  return box;
}

/** A chip with a tick box: ticked, it takes the tile's (or its feature's) tint. */
function checkChip(content: HTMLElement | string, checked: boolean, change: (on: boolean) => void): HTMLLabelElement {
  const box = document.createElement("input");
  box.type = "checkbox";
  box.checked = checked;
  box.addEventListener("change", () => change(box.checked));
  const chip = textElement("label", "", "check-chip");
  chip.append(box, content);
  return chip;
}
