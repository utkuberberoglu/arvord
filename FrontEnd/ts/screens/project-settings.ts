import {
  addProjectWorkflow, deleteProject, deleteProjectWorkflow, getProjectSettings, saveBoard, saveProject, saveProjectFeatures, saveProjectTypes,
  saveProjectWorkflow, saveTypeFields, setProjectArchived, setTypeWorkflow, type ProjectFeature,
} from "../api/projects.js";
import { getProjectPermissions, setProjectPermission } from "../api/projectPermissions.js";
import type { ProjectSettingsDto, SaveWorkflowRequest, SettingsTypeDto, TypeFieldRequest } from "../api/types.js";
import "../components/detailed-permissions.js";
import type { DetailedPermissions } from "../components/detailed-permissions.js";
import { featureName, type ProjectTabs } from "../components/project-tabs.js";
import type { TicketCreate } from "../components/ticket-create.js";
import "../components/tone-picker.js";
import type { TonePicker } from "../components/tone-picker.js";
import type { WorkflowEditor } from "../components/workflow-editor.js";
import "../components/workflow-editor.js";
import { createStatus } from "../api/ticketSettings.js";
import { element, errorText, hideError, pageLink, showError, textElement } from "../dom.js";
import { t, tParts, type TextKey } from "../i18n.js";

// A project's Settings (the work tracker; user decision 2026-10-30), for someone who administers it: its name, code,
// lead, description, category and colour (a new code: old keys and links keep working), moving it to the trash, its
// features (Backlog, Sprints, Estimation: with Sprints it works in Scrum, without in Kanban), its ticket types, its own
// workflows (the workflow editor; another project never changes with it), its board - the columns and which status
// shows in which (a status in none is hidden: its tickets are not on the board) - and archiving it. Who may see, work in
// and administer the project is shown in one line each and changed on the Permissions page; what each one may do in it
// (its detailed permissions) is the Permissions card, <bpm-detailed-permissions> over the project's own rules - the
// same card Administration shows for the company's defaults - which reads and saves by itself. Each card saves on its own;
// the answer is the whole settings afterwards, and the page draws from it. An archived project's settings are read
// only; whoever may bring it back does it from the strip at the top. A project on a company setup (not independent)
// shows its ticket types, custom fields and workflows read only, under a strip that names the setup: Administration →
// Work tracking changes them, for every project sharing it. The rules are the backend's (ProjectSettingsService).

/** What each feature gives, in one line (the names are the backend's). */
const FEATURE_HINTS: Readonly<Record<string, TextKey>> = {
  Backlog: "projectSettings.backlogHint",
  Sprints: "projectSettings.sprintsHint",
  Estimation: "projectSettings.estimationHint",
};

let code = new URLSearchParams(location.search).get("project") ?? "";
let shown: ProjectSettingsDto = {};
let saving = false;
// The board as edited now: the columns (an existing one keeps its Id; its limit as typed, "" = none) and the column each
// status is placed in (its index; -1: hidden).
let columns: { id: string | null; name: string; limit: string }[] = [];
let placed = new Map<string, number>();

export async function renderProjectSettings(): Promise<void> {
  element("project-tabs").addEventListener("create-ticket", () => void element<TicketCreate>("ticket-create").open(code));
  element("general-save").addEventListener("click", () => void save(() => saveProject(code, {
    name: element<HTMLInputElement>("general-name").value,
    code: element<HTMLInputElement>("general-code").value,
    leadUserId: element<HTMLSelectElement>("general-lead").value || null,
    description: element<HTMLTextAreaElement>("general-description").value,
    categoryId: element<HTMLSelectElement>("general-category").value || null,
    tone: element<TonePicker>("general-tone").value,
  })));
  element("features-save").addEventListener("click", () => {
    const on = [...element("features").querySelectorAll<HTMLInputElement>("input:checked")].map((box) => box.value);
    void save(() => saveProjectFeatures(code, on), element("features-error"));
  });
  element("types-save").addEventListener("click", () => {
    const ids = [...element("types").querySelectorAll<HTMLInputElement>("input:checked")].map((box) => box.value);
    void save(() => saveProjectTypes(code, ids));
  });
  element("column-add").addEventListener("click", () => {
    columns.push({ id: null, name: "", limit: "" });
    drawBoard();
  });
  element("board-save").addEventListener("click", () => void save(() => saveBoard(code, {
    columns: columns.map((c, index) => ({
      id: c.id,
      name: c.name,
      statusIds: [...placed].filter(([, at]) => at === index).map(([status]) => status),
      wipLimit: c.limit ? Number.parseInt(c.limit, 10) : null,
    })),
  })));
  // A status an administrator made in the editor (the company's): it joins that workflow, to be saved with it.
  element("workflows").addEventListener("status-create", (event) => {
    const editor = event.target as WorkflowEditor;
    const { name, category } = (event as CustomEvent<{ name: string; category: string }>).detail;
    hideError();
    void createStatus(name, category).then((status) => {
      shown.statuses = [...(shown.statuses ?? []), status];
      editor.addNewStatus(status);
    }).catch(showError);
  });
  element("workflows").addEventListener("workflow-save", (event) => {
    const editor = event.target instanceof HTMLElement ? event.target : null;
    const id = editor?.dataset["id"] ?? "";
    void save(() => saveProjectWorkflow(code, id, (event as CustomEvent<SaveWorkflowRequest>).detail));
  });
  wireDelete();
  wireArchive();
  hideError();
  // The code is read at each call: a new code saved in General is the one asked for afterwards.
  void element<DetailedPermissions>("permissions").load({
    own: "Project",
    read: () => getProjectPermissions(code),
    write: (permission, change) => setProjectPermission(code, permission, change),
  });
  try {
    shown = await getProjectSettings(code);
    render();
  } catch (error) {
    showError(error);
  }
}

// Every card's Save: the answer is the settings afterwards (a failed one keeps what is being edited). A card with its
// own error line (Features) shows the refusal there, where the person is looking.
async function save(send: () => Promise<ProjectSettingsDto>, errorBox?: HTMLElement): Promise<void> {
  if (saving) return;
  saving = true;
  element("settings-saving").textContent = t("common.saving");
  hideError();
  if (errorBox) errorBox.hidden = true;
  try {
    shown = await send();
    code = shown.project?.code ?? code;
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

function wireDelete(): void {
  const confirm = element("delete-confirm");
  element("delete-project").addEventListener("click", () => {
    element("delete-question").textContent = t("projectSettings.trashQuestion", { name: shown.project?.name ?? t("projectSettings.thisProject") });
    confirm.hidden = false;
  });
  element("delete-no").addEventListener("click", () => (confirm.hidden = true));
  element("delete-yes").addEventListener("click", async () => {
    hideError();
    try {
      await deleteProject(code);
      window.location.assign("projects.html");
    } catch (error) {
      showError(error);
    }
  });
}

// Archiving asks first, in place; an archived project is brought back from the strip at the top. Either way the
// Permissions card reads again: an archived project's permissions are read only.
function wireArchive(): void {
  const confirm = element("archive-confirm");
  const archive = (archived: boolean): void =>
    void save(() => setProjectArchived(code, archived)).then(() => element<DetailedPermissions>("permissions").load());
  element("archive-project").addEventListener("click", () => {
    element("archive-question").textContent = t("projectSettings.archiveQuestion", { name: shown.project?.name ?? t("projectSettings.thisProject") });
    confirm.hidden = false;
  });
  element("archive-no").addEventListener("click", () => (confirm.hidden = true));
  element("archive-yes").addEventListener("click", () => {
    confirm.hidden = true;
    archive(true);
  });
  element("unarchive").addEventListener("click", () => archive(false));
}

// ---- Drawing --------------------------------------------------------------------------------

function render(): void {
  const project = shown.project;
  element<ProjectTabs>("project-tabs").project = project;
  if (project?.code) document.title = t("projectSettings.docTitle", { code: project.code });
  element("settings").hidden = !project;
  // An archived project opens read only (the backend gives no right to change it): every card is locked.
  const archived = project?.isArchived === true;
  element<HTMLFieldSetElement>("settings-lock").disabled = project?.canAdmin !== true;
  element("archived-strip").hidden = !archived;
  element("unarchive").hidden = !shown.canArchive;
  element("archive-card").hidden = archived || !shown.canArchive;
  drawSetup();
  drawGeneral();
  drawFeatures();
  drawAccess();
  drawTypes();
  drawTypeFields();
  drawWorkflows();
  columns = (shown.columns ?? []).map((c) => ({ id: c.id ?? null, name: c.name ?? "", limit: c.wipLimit ? String(c.wipLimit) : "" }));
  placed = new Map((shown.columns ?? []).flatMap((c, index) => (c.statusIds ?? []).map((s): [string, number] => [s, index])));
  drawBoard();
}

// A project on a company setup: its types, fields and workflows are locked here, and the strip says whose they are and
// where they change (the page itself tells who may open it).
function drawSetup(): void {
  const shared = shown.project ? !shown.project.isIndependent : false;
  element<HTMLFieldSetElement>("setup-lock").disabled = shared;
  element("setup-strip").hidden = !shared;
  element("setup-text").replaceChildren(...tParts("projectSettings.setupText", {
    title: textElement("strong", t("projectSettings.setupTitle")),
    setup: shown.setupName ?? "",
    link: pageLink("ticket-settings.html", t("projectSettings.setupLink")),
  }));
}

function drawGeneral(): void {
  element<HTMLInputElement>("general-name").value = shown.project?.name ?? "";
  element<HTMLInputElement>("general-code").value = shown.project?.code ?? "";
  const former = shown.formerCodes ?? [];
  element("general-code-note").textContent = t("projectSettings.codeNote", { code: shown.project?.code ?? "" })
    + (former.length > 0 ? t("projectSettings.formerCodes", { codes: former.join(", ") }) : "");
  const lead = element<HTMLSelectElement>("general-lead");
  lead.replaceChildren(...(shown.people ?? []).map((p) => new Option(p.name ?? "", p.id ?? "")));
  lead.value = shown.leadUserId ?? "";
  element<HTMLTextAreaElement>("general-description").value = shown.description ?? "";
  const category = element<HTMLSelectElement>("general-category");
  category.replaceChildren(new Option(t("projectsPage.noCategory"), ""), ...(shown.categories ?? []).map((c) => new Option(c.name ?? "", c.id ?? "")));
  category.value = shown.categoryId ?? "";
  const tone = element<TonePicker>("general-tone");
  tone.tones = shown.tones ?? [];
  tone.value = shown.project?.tone ?? null;
}

// The features as tiles to tick, each with what it gives; the line under them says how the project works with the
// ticks as they are now (with Sprints: Scrum; without: Kanban).
function drawFeatures(): void {
  const on = shown.project?.features ?? [];
  element("features").replaceChildren(...(shown.allFeatures ?? []).map((feature) => {
    const box = document.createElement("input");
    box.type = "checkbox";
    box.value = feature;
    box.checked = on.includes(feature);
    box.addEventListener("change", drawMode);
    const text = document.createElement("span");
    const hint = FEATURE_HINTS[feature];
    text.append(textElement("strong", featureName(feature)), textElement("span", hint ? t(hint) : "", "form-text"));
    const tile = textElement("label", "", "feature-toggle");
    tile.dataset["feature"] = feature;
    tile.append(box, text);
    return tile;
  }));
  element("features-error").hidden = true;
  drawMode();
}

function drawMode(): void {
  const ticked = (feature: ProjectFeature): boolean =>
    element("features").querySelector<HTMLInputElement>(`input[value="${feature}"]`)?.checked === true;
  const scrum = ticked("Sprints");
  const mode = element("features-mode");
  mode.dataset["method"] = scrum ? "scrum" : "kanban";
  mode.textContent = scrum ? t("projectSettings.worksScrum") : t("projectSettings.worksKanban");
}

// Who sees, works in and administers the project: three coloured tiles, one line each (changed on the Permissions page).
function drawAccess(): void {
  element("access").replaceChildren(...(shown.access ?? []).map((a) => {
    const tile = document.createElement("div");
    tile.className = "settings-access-tile";
    tile.dataset["code"] = a.code ?? "";
    const head = document.createElement("div");
    head.className = "settings-access-head";
    head.append(textElement("strong", a.label ?? ""), textElement("span", a.ownRule ? t("projectSettings.ownRule") : t("detailedPermissions.sourceBase"), `settings-chip${a.ownRule ? " is-own" : ""}`));
    tile.append(head, textElement("span", a.summary ?? ""));
    return tile;
  }));
  element<HTMLAnchorElement>("access-edit").href = `permissions.html?project=${encodeURIComponent(shown.project?.id ?? "")}`;
}

// Every ticket type as a small card to tick: its square, its name, how many tickets it has here.
function drawTypes(): void {
  element("types").replaceChildren(...(shown.types ?? []).map((ticketType) => {
    const box = document.createElement("input");
    box.type = "checkbox";
    box.value = ticketType.id ?? "";
    box.checked = ticketType.enabled === true;
    const label = textElement("label", "", "settings-type");
    const type = textElement("span", ticketType.name ?? "", "ticket-type");
    type.dataset["kind"] = ticketType.kind ?? "";
    label.append(box, type);
    const tickets = ticketType.tickets ?? 0;
    if (tickets > 0) label.append(textElement("span", t(tickets === 1 ? "backlogPage.ticketOne" : "backlogPage.ticketMany", { count: tickets }), "settings-chip"));
    return label;
  }));
}

// A row per type the project uses: its fields as chips (Required ticks, × takes one off) and "+ Add a field".
function drawTypeFields(): void {
  const fields = shown.fields ?? [];
  const nameOf = new Map(fields.map((f) => [f.id ?? "", f.name ?? ""]));
  const used = (shown.types ?? []).filter((type) => type.enabled);
  element("type-fields-none").hidden = fields.length > 0;
  element("type-fields").hidden = fields.length === 0;
  element("type-fields").replaceChildren(...used.map((ticketType: SettingsTypeDto) => {
    const now: { fieldId: string; required: boolean }[] = (ticketType.fields ?? []).map((f) => ({ fieldId: f.fieldId ?? "", required: f.required === true }));
    const send = (next: TypeFieldRequest[]): void => void save(() => saveTypeFields(code, ticketType.id ?? "", next));
    const row = document.createElement("div");
    row.className = "settings-type-row";
    const type = textElement("span", ticketType.name ?? "", "ticket-type");
    type.dataset["kind"] = ticketType.kind ?? "";
    const chips = document.createElement("div");
    chips.className = "ticket-chips";
    now.forEach((f, index) => {
      const chip = textElement("span", "", "settings-field-chip");
      const required = document.createElement("input");
      required.type = "checkbox";
      required.checked = f.required;
      required.title = t("projectSettings.requiredHint");
      required.addEventListener("change", () => send(now.map((x, i) => (i === index ? { ...x, required: required.checked } : x))));
      const tick = document.createElement("label");
      tick.append(required, t("common.required"));
      const remove = textElement("button", "×");
      remove.type = "button";
      remove.setAttribute("aria-label", t("projectSettings.takeFieldOff", { field: nameOf.get(f.fieldId) ?? t("projectSettings.theField"), type: ticketType.name ?? t("projectSettings.theType") }));
      remove.addEventListener("click", () => send(now.filter((_, i) => i !== index)));
      chip.append(textElement("strong", nameOf.get(f.fieldId) ?? ""), tick, remove);
      chips.append(chip);
    });
    const others = fields.filter((f) => !now.some((x) => x.fieldId === f.id));
    if (others.length > 0) {
      const add = document.createElement("select");
      add.setAttribute("aria-label", t("projectSettings.addFieldTo", { type: ticketType.name ?? t("projectSettings.theType") }));
      add.replaceChildren(new Option(t("projectSettings.addField"), ""), ...others.map((f) => new Option(`${f.name ?? ""} (${f.type ?? ""})`, f.id ?? "")));
      add.addEventListener("change", () => {
        if (add.value) send([...now, { fieldId: add.value, required: false }]);
      });
      chips.append(add);
    } else if (now.length === 0) {
      chips.append(textElement("span", t("projectSettings.noFields"), "ticket-note"));
    }
    row.append(type, chips);
    return row;
  }));
}

function drawWorkflows(): void {
  element("workflows").replaceChildren(typeWorkflows(), ...(shown.workflows ?? []).map((w) => {
    const card = document.createElement("section");
    card.className = "card settings-card";
    card.dataset["tone"] = "teal";
    const header = document.createElement("header");
    const followers = (w.types ?? []).join(", ");
    const whose = shown.project?.isIndependent ? t("projectSettings.workflowOwn") : t("projectSettings.workflowShared");
    header.append(textElement("h2", w.name || t("projectSettings.workflow")),
      textElement("p", t("projectSettings.workflowText", { whose })
        + (followers ? t("projectSettings.followedBy", { types: followers }) : t("projectSettings.followedByNone"))));
    // One of its own no type follows: it may go (asked again first).
    if (shown.project?.isIndependent && (w.types ?? []).length === 0) {
      const remove = textElement("button", t("projectSettings.removeWorkflow"), "btn-link");
      remove.type = "button";
      remove.addEventListener("click", () => {
        if (remove.dataset["sure"]) void save(() => deleteProjectWorkflow(code, w.id ?? ""));
        else {
          remove.dataset["sure"] = "1";
          remove.textContent = t("projectSettings.removeWorkflowAgain");
        }
      });
      header.append(remove);
    }
    const body = document.createElement("div");
    body.className = "settings-body";
    const editor = document.createElement("bpm-workflow-editor");
    editor.dataset["id"] = w.id ?? "";
    editor.data = { workflow: w, statuses: shown.statuses ?? [], targets: shown.whoChoices ?? [], canAddStatus: shown.canAddStatus === true };
    body.append(editor);
    card.append(header, body);
    return card;
  }));
}

// Which workflow each ticket type follows (2026-12-10, as in Jira): a type per row with the project's workflows to choose from
// (a project on a company setup shows them read only), and "+ Add workflow" - a new one starts in the first "to do" status.
function typeWorkflows(): HTMLElement {
  const card = document.createElement("section");
  card.className = "card settings-card";
  card.dataset["tone"] = "teal";
  const header = document.createElement("header");
  header.append(textElement("h2", t("projectSettings.typeWorkflows")), textElement("p", t("projectSettings.typeWorkflowsText")));
  const body = document.createElement("div");
  body.className = "settings-body";
  const workflows = shown.workflows ?? [];
  const rows = document.createElement("div");
  rows.className = "settings-type-fields";
  rows.append(...(shown.types ?? []).filter((type) => type.enabled).map((ticketType) => {
    const row = document.createElement("div");
    row.className = "settings-type-row";
    const type = textElement("span", ticketType.name ?? "", "ticket-type");
    type.dataset["kind"] = ticketType.kind ?? "";
    const pick = document.createElement("select");
    pick.setAttribute("aria-label", t("projectSettings.workflowOf", { type: ticketType.name ?? "" }));
    pick.append(...workflows.map((w) => new Option(w.name ?? "", w.id ?? "")));
    pick.value = ticketType.workflowId ?? "";
    pick.addEventListener("change", () => void save(() => setTypeWorkflow(code, ticketType.id ?? "", pick.value)));
    row.append(type, pick);
    return row;
  }));
  body.append(rows);
  if (shown.project?.isIndependent) {
    const form = document.createElement("div");
    form.className = "ticket-inline-form";
    const name = document.createElement("input");
    name.maxLength = 200;
    name.placeholder = t("projectSettings.newWorkflowName");
    name.setAttribute("aria-label", t("projectSettings.newWorkflowName"));
    const add = textElement("button", t("projectSettings.addWorkflow"), "btn-secondary");
    add.type = "button";
    add.addEventListener("click", () => {
      if (name.value.trim() === "") return name.focus();
      void save(() => addProjectWorkflow(code, name.value.trim()));
    });
    form.append(name, add);
    body.append(form);
  }
  card.append(header, body);
  return card;
}

// The board as lanes, left to right: first the hidden statuses (no column), then each column - its name, moving and
// removing it, and the statuses it shows as pills (placed below, per status).
function drawBoard(): void {
  const statuses = new Map((shown.statuses ?? []).map((s) => [s.id ?? "", s]));
  const pills = (at: number): HTMLElement[] => (shown.boardStatusIds ?? [])
    .filter((id) => (placed.get(id) ?? -1) === at)
    .map((id) => {
      const pill = textElement("span", statuses.get(id)?.name ?? "", "ticket-status");
      pill.dataset["category"] = statuses.get(id)?.category ?? "";
      return pill;
    });
  const hidden = document.createElement("div");
  hidden.className = "settings-lane is-hidden";
  hidden.append(textElement("strong", t("projectSettings.hiddenStatuses"), "settings-lane-name"), textElement("span", t("projectSettings.hiddenText"), "form-text"));
  const hiddenPills = pills(-1);
  if (hiddenPills.length > 0) hidden.append(...hiddenPills);
  element("columns").replaceChildren(hidden, ...columns.map((column, index) => {
    const lane = document.createElement("div");
    lane.className = "settings-lane";
    const head = document.createElement("div");
    head.className = "settings-lane-head";
    const name = document.createElement("input");
    name.value = column.name;
    name.maxLength = 100;
    name.placeholder = t("projectSettings.columnName");
    name.setAttribute("aria-label", t("projectSettings.columnNumber", { number: index + 1 }));
    name.addEventListener("input", () => {
      column.name = name.value;
      drawPlacing();
    });
    const named = column.name || t("projectSettings.theColumn");
    head.append(name, button("←", t("projectSettings.moveLeft", { name: named }), index === 0, () => swap(index, index - 1)),
      button("→", t("projectSettings.moveRight", { name: named }), index === columns.length - 1, () => swap(index, index + 1)),
      button("×", t("projectSettings.removeColumn", { name: named }), columns.length === 1, () => removeColumn(index)));
    // How many cards it should hold at most: over it the board warns, never refuses.
    const limit = document.createElement("input");
    limit.type = "number";
    limit.min = "1";
    limit.max = "999";
    limit.step = "1";
    limit.placeholder = t("common.none");
    limit.value = column.limit;
    limit.setAttribute("aria-label", t("projectSettings.limitOf", { name: column.name || t("projectSettings.columnLower", { number: index + 1 }) }));
    limit.addEventListener("input", () => { column.limit = limit.value; });
    const limitField = textElement("label", t("projectSettings.limit"), "settings-limit");
    limitField.title = t("projectSettings.limitHint");
    limitField.append(limit);
    const placedHere = pills(index);
    lane.append(head, limitField, ...(placedHere.length > 0 ? placedHere : [textElement("span", t("projectSettings.noStatus"), "form-text")]));
    return lane;
  }));
  drawPlacing();
}

function drawPlacing(): void {
  const statuses = new Map((shown.statuses ?? []).map((s) => [s.id ?? "", s]));
  element("placing").replaceChildren(...(shown.boardStatusIds ?? []).map((id) => {
    const status = statuses.get(id);
    const select = document.createElement("select");
    select.setAttribute("aria-label", t("projectSettings.columnOf", { name: status?.name ?? "" }));
    select.append(new Option(t("projectSettings.hidden"), "-1"), ...columns.map((c, index) => new Option(c.name || t("projectSettings.columnNumber", { number: index + 1 }), String(index))));
    select.value = String(placed.get(id) ?? -1);
    select.addEventListener("change", () => {
      const at = Number(select.value);
      if (at < 0) placed.delete(id);
      else placed.set(id, at);
      drawBoard();
    });
    const label = textElement("label", "", "settings-place");
    const pill = textElement("span", status?.name ?? "", "ticket-status");
    pill.dataset["category"] = status?.category ?? "";
    label.append(pill, select);
    return label;
  }));
  drawHidden();
}

// The statuses no column shows now: their tickets would not be on the board.
function drawHidden(): void {
  const names = (shown.boardStatusIds ?? []).filter((id) => !placed.has(id))
    .map((id) => shown.statuses?.find((s) => s.id === id)?.name ?? "");
  const warning = element("hidden-warning");
  warning.hidden = names.length === 0;
  warning.textContent = t(names.length === 1 ? "projectSettings.hiddenOne" : "projectSettings.hiddenMany", { count: names.length, names: names.join(", ") });
}

function button(text: string, label: string, disabled: boolean, run: () => void): HTMLButtonElement {
  const b = textElement("button", text, "btn-link");
  b.type = "button";
  b.disabled = disabled;
  b.setAttribute("aria-label", label);
  b.title = label;
  b.addEventListener("click", run);
  return b;
}

// Two columns change places; the statuses go with their columns.
function swap(a: number, b: number): void {
  [columns[a], columns[b]] = [columns[b]!, columns[a]!];
  for (const [status, at] of placed) placed.set(status, at === a ? b : at === b ? a : at);
  drawBoard();
}

function removeColumn(index: number): void {
  columns.splice(index, 1);
  for (const [status, at] of [...placed]) {
    if (at === index) placed.delete(status);
    else if (at > index) placed.set(status, at - 1);
  }
  drawBoard();
}
