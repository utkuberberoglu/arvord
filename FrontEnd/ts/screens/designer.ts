import {
  addAction,
  addActionCode,
  addCondition,
  addPath,
  addSchedule,
  addStepCode,
  addSubProcess,
  addSubProcessCode,
  deleteAction,
  deleteSchedule,
  deletePath,
  deleteStep,
  deleteSubProcess,
  getDesign,
  movePath,
  openActionCode,
  openCondition,
  openStepCode,
  openSubProcessCode,
  removeCondition,
  renameAction,
  setSubProcessStart,
  setSubProcessesDone,
  renameProcess,
  retrySchedule,
  saveStep,
  type StepCodeKind,
} from "../api/design.js";
import type { SaveVersion, VersionSaved } from "../components/save-version.js";
import type { AddPathRequest, AssigneeRequest, DesignDto, FlowActionDto, FlowEdgeDto, FlowNodeDto, FlowSubProcessDto, InstanceFlowDto } from "../api/types.js";
import type { AssigneePicker } from "../components/assignee-picker.js";
import { stepTypeLabel, type FlowDiagram } from "../components/flow-diagram.js";
import { wireZoomButtons, type ZoomView } from "../components/zoom-view.js";
import { designState, element, formatDate, hideError, schedulePhrase, showError, textElement } from "../dom.js";
import { t } from "../i18n.js";

// The process designer. The drawing is <bpm-flow mode="design">; it only says what was clicked.
// Here a click becomes a request: right-click a step -> add an action; right-click an action -> add the
// step it leads to (or an end, or an existing step); click a step -> its panel (name, who does it);
// click a path -> its panel (condition in C#). Every change is one request answering with the whole
// design; the screen redraws from it. Rules, validation and code files are the backend's.

type Change = () => Promise<DesignDto>;
type Selection = { kind: "step" | "action" | "path"; id: string } | null;
interface MenuEntry {
  label: string;
  run: () => void;
}

let design: DesignDto | null = null;
let selection: Selection = null;
let saving = false;
let removingCondition: string | null = null; // the path whose "Remove condition" asks in place (.confirm-bar)

export async function renderDesigner(): Promise<void> {
  const id = new URLSearchParams(location.search).get("id");
  if (!id) {
    showError(new Error(t("designer.noProcess")));
    return;
  }
  wireCanvas();
  wirePanels();
  wireZoomButtons(element<ZoomView>("canvas-view"), document.querySelector(".zoom-group")!, element("zoom-level"));
  element("rename-process").addEventListener("click", () => void renameTheProcess());
  element("problem-count").addEventListener("click", () => select(null)); // back to the problem list
  element("save-version").addEventListener("version-saved", (event) =>
    void save(() => getDesign(id), (event as CustomEvent<VersionSaved>).detail.used ? t("designer.versionSavedUsed") : t("designer.versionSaved")));
  // The process's code runs as saved now (<bpm-code-state>): the design is read again, so the code buttons say what runs - a
  // condition written turns solid, one removed leaves its path unconditional.
  element("code-state").addEventListener("code-ran", () => void readAgain(id));
  try {
    render(await getDesign(id));
    // Back from a step's page: that step stays selected.
    const step = new URLSearchParams(location.search).get("step");
    if (step && design?.nodes?.some((n) => n.templateStepId === step)) select({ kind: "step", id: step });
  } catch (error) {
    showError(error);
  }
}

// ---- Drawing -------------------------------------------------------------------------------

function render(next: DesignDto): void {
  design = next;
  document.querySelector("bpm-code-state")!.show(next.id ?? "", next.pendingCode, next.codeErrors);
  document.title = next.name ? `Arvord · ${next.name}` : t("title.designer");
  element("process-name").textContent = next.name ?? "";
  element("process-name").title = next.name ?? ""; // a long name is cut ("…"): the whole name on hover
  const state = element("process-state");
  const shown = designState(next.state);
  state.textContent = shown.text;
  state.title = shown.hint;
  state.className = `design-state is-${shown.tone}`;

  const problems = next.problems ?? [];
  const errors = problems.filter((p) => !p.isWarning).length;
  // Errors block saving a version; with none left, the warnings still lead back to the list.
  const warnings = problems.length - errors;
  const count = element("problem-count");
  count.textContent =
    errors > 0 ? (errors === 1 ? t("designer.problemOne") : t("designer.problemMany", { count: errors }))
    : warnings === 1 ? t("designer.warningOne") : t("designer.warningMany", { count: warnings });
  count.classList.toggle("is-warning", errors === 0);
  count.hidden = problems.length === 0;
  // Save version: whenever the design differs from the latest version and has no errors.
  const changed = Boolean(next.state?.hasUnversionedChanges);
  element<SaveVersion>("save-version").state = {
    process: next.id ?? "",
    canSave: errors === 0 && changed,
    why: errors > 0 ? t("designer.fixProblemsFirst") : changed ? t("designer.saveAsVersion") : t("designer.latestIsThis"),
  };

  // Keep the selection when the item still exists.
  if (selection?.kind === "step" && !stepById(selection.id)) selection = null;
  if (selection?.kind === "path" && !pathById(selection.id)) selection = null;
  if (selection?.kind === "action" && !actionById(selection.id)) selection = null;

  for (const picker of document.querySelectorAll("bpm-assignee-picker")) {
    picker.options = next.targets ?? [];
  }

  const flow = element<FlowDiagram>("design");
  flow.data = { nodes: next.nodes ?? [], edges: next.edges ?? [] } as InstanceFlowDto;
  flow.selected = selection?.id ?? null;
  renderPanel();
}

function select(next: Selection): void {
  selection = next;
  removingCondition = null;
  element<FlowDiagram>("design").selected = next?.id ?? null;
  renderPanel();
}

function renderPanel(): void {
  element("panel-help").hidden = selection !== null;
  element("panel-step").hidden = selection?.kind !== "step";
  element("panel-path").hidden = selection?.kind !== "path";
  element("panel-action").hidden = selection?.kind !== "action";
  if (selection === null) {
    renderProblems();
  } else if (selection.kind === "step") {
    renderStepPanel(stepById(selection.id)!);
  } else if (selection.kind === "action") {
    renderActionPanel(selection.id);
  } else {
    renderPathPanel(pathById(selection.id)!);
  }
}

function renderProblems(): void {
  const problems = design?.problems ?? [];
  element("problems").replaceChildren(
    ...problems.map((problem) => {
      const item = document.createElement("li");
      const button = textElement("button", problem.message ?? "", problem.isWarning ? "is-warning" : "");
      button.type = "button";
      button.addEventListener("click", () =>
        select(problem.transitionId ? { kind: "path", id: problem.transitionId } : problem.stepId ? { kind: "step", id: problem.stepId } : null),
      );
      item.append(button);
      return item;
    }),
  );
  element("no-problems").hidden = problems.length > 0;
}

// ---- Step panel ----------------------------------------------------------------------------

function renderStepPanel(step: FlowNodeDto): void {
  const form = element<HTMLFormElement>("panel-step");
  const type = step.stepType ?? "";
  const waits = type === "Task";
  element("step-title").textContent = stepTypeLabel(type);
  renderStepCode(step);
  field(form, "name").value = step.name ?? "";
  // The start step's list says who may start the process (user decision 2026-10-04).
  const start = type === "Start";
  element("assignee-row").hidden = !waits && !start;
  element("assignee-label").textContent = start ? t("designer.whoCanStart") : t("designer.assignedTo");
  const picker = element<AssigneePicker>("step-assignees");
  picker.forStart = start;
  picker.confirmRemove = true;
  picker.value = step.assignees ?? [];
  element("watcher-row").hidden = !waits;
  const watchers = element<AssigneePicker>("step-watchers");
  watchers.forWatchers = true;
  watchers.confirmRemove = true;
  watchers.value = step.watchers ?? [];
  renderTimer(form, step, waits);
  renderSubProcesses(form, step, waits);
  renderSchedules(form, step, start);
  element("delete-step").hidden = type === "Start";

  element("step-actions").replaceChildren(
    ...(step.actions ?? []).map((action) => {
      const item = document.createElement("li");
      const name = textElement("button", action.name ?? "", "design-action-name");
      name.type = "button";
      name.title = t("designer.openAction");
      name.addEventListener("click", () => select({ kind: "action", id: action.actionId ?? "" }));
      item.append(name);
      // Its own code, as its tab's ⚡ says it: running, or written and not running yet (none: no mark).
      if (action.hasCode || action.codeFile) {
        const mark = textElement("span", "⚡", `design-code-mark${action.hasCode ? "" : " is-written"}`);
        mark.title = action.hasCode ? t("designer.codeRunsMark") : t("designer.codeWrittenMark");
        item.append(mark);
      }
      item.append(
        linkButton(t("designer.rename"), () => void renameTheAction(action.actionId ?? "", action.name ?? "")),
        linkButton(t("common.delete"), () => void save(() => deleteAction(action.actionId ?? ""))),
      );
      return item;
    }),
  );
}

// Sub-processes (Task; user decision 2026-10-12): the processes the step starts when a process arrives at it. Each row:
// the process, what its code does (how many start and with what; without code, one with an empty form) with a link
// that writes or opens it, why it cannot start (in red), and x (asks first). Adding saves at once.
let subProcessAsking: string | null = null; // the row asking "Remove?"

function renderSubProcesses(form: HTMLFormElement, step: FlowNodeDto, waits: boolean): void {
  element("sub-process-row").hidden = !waits;
  if (!waits) return;
  const started = step.subProcesses ?? [];
  element("sub-process-list").replaceChildren(...started.map((sub) => {
    const item = document.createElement("li");
    item.className = `schedule-item${sub.problem ? " is-stopped" : ""}`;
    if (subProcessAsking === sub.id) {
      const yes = textElement("button", t("common.remove"), "picker-confirm-yes") as HTMLButtonElement;
      yes.type = "button";
      yes.addEventListener("click", () => {
        subProcessAsking = null;
        void save(() => deleteSubProcess(sub.id ?? ""), t("designer.subProcessRemoved"));
      });
      const no = textElement("button", t("common.cancel"), "picker-confirm-no") as HTMLButtonElement;
      no.type = "button";
      no.addEventListener("click", () => {
        subProcessAsking = null;
        renderPanel();
      });
      item.append(textElement("span", t("designer.stopStartingAsk", { name: sub.name ?? "" })), yes, no);
      queueMicrotask(() => yes.focus());
      return item;
    }
    item.append(textElement("span", sub.name ?? ""));
    if (sub.problem) item.append(textElement("span", sub.problem, "form-text schedule-problem"));
    const code = textElement("span", `${sub.hasCode ? t("designer.subCodeDecides") : sub.codeFile ? t("designer.subCodeWritten") : t("designer.subStartsOne")} `, "form-text");
    if (sub.codeFile || sub.hasCode || design?.canWriteConditions) {
      code.append(linkButton(sub.codeFile || sub.hasCode ? t("designer.openCode") : t("designer.addCode"), () => void openTheSubProcessCode(step, sub)));
    }
    item.append(code);
    // A process that starts in several ways: the action it is started with (the backend says when one must be chosen).
    if ((sub.startActions ?? []).length > 1) {
      const taking = textElement("label", `${t("designer.startsItTaking")} `, "form-text sub-process-start");
      const choose = document.createElement("select");
      choose.setAttribute("aria-label", t("designer.startActionOf", { name: sub.name ?? "" }));
      choose.append(new Option(t("designer.choose"), ""), ...(sub.startActions ?? []).map((a) => new Option(a.name ?? "", a.actionId ?? "")));
      choose.value = sub.startActionId ?? "";
      choose.addEventListener("change", () => void save(() => setSubProcessStart(sub.id ?? "", { actionId: choose.value || null }), t("designer.startActionSaved")));
      taking.append(choose);
      item.append(taking);
    }
    const remove = textElement("button", "×", "picker-remove") as HTMLButtonElement;
    remove.type = "button";
    remove.title = t("designer.removeSubProcess");
    remove.setAttribute("aria-label", t("designer.removeNamed", { name: sub.name ?? "" }));
    remove.addEventListener("click", () => {
      subProcessAsking = sub.id ?? null;
      renderPanel();
    });
    item.append(remove);
    return item;
  }));
  // The processes it does not start yet (the backend's list: every process but the reports, this one too).
  const taken = new Set(started.map((sub) => sub.processId));
  const choices = (design?.processes ?? []).filter((p) => !taken.has(p.id));
  const select = field(form, "subProcess") as HTMLSelectElement;
  const chosen = select.value;
  select.replaceChildren(new Option(t("designer.chooseProcess"), ""), ...choices.map((p) => new Option(p.name ?? "", p.id ?? "")));
  select.value = choices.some((p) => p.id === chosen) ? chosen : "";
  element("sub-process-form").hidden = choices.length === 0;
  // Once they have all finished: a person acts, or the step takes one of its actions by itself.
  element("sub-process-done").hidden = started.length === 0;
  const done = field(form, "subProcessesDone") as HTMLSelectElement;
  done.replaceChildren(new Option(t("designer.personActs"), ""), ...(step.actions ?? []).map((a) => new Option(t("designer.takeByItself", { action: a.name ?? "" }), a.actionId ?? "")));
  done.value = step.subProcessesDoneActionId ?? "";
}

async function addTheSubProcess(): Promise<void> {
  if (selection?.kind !== "step") return;
  const stepId = selection.id;
  const processId = (field(element<HTMLFormElement>("panel-step"), "subProcess") as HTMLSelectElement).value;
  if (processId === "") {
    showError(new Error(t("designer.chooseSubProcess")));
    return;
  }
  await save(() => addSubProcess(stepId, { processId }), t("designer.subProcessAdded"));
}

// A sub-process's code, asked first like a step's: written on OK when there is none
// (SubProcesses/Start<Process>On<Step>.cs), then opened. It runs as soon as it is saved and compiled.
async function openTheSubProcessCode(step: FlowNodeDto, sub: FlowSubProcessDto): Promise<void> {
  const id = sub.id ?? "";
  const file = sub.codeFile;
  const editor = await askCode({
    title: file ? t("designer.openSubCodeTitle") : t("designer.addSubCodeTitle"),
    text: file
      ? t("designer.subCodeOpenText", { name: sub.name ?? "" })
      : t("designer.subCodeAddText", { name: sub.name ?? "", step: step.name ?? "" }),
    where: file ?? t("designer.writtenToSubProcesses"),
    ok: file ? t("common.open") : t("designer.addAndOpen"),
    canWrite: Boolean(file) || Boolean(design?.canWriteConditions),
  });
  if (editor === null) return;
  hideError();
  try {
    if (!file) await save(async () => (await addSubProcessCode(id)).design!, t("designer.subProcessCodeWritten"));
    const written = (stepById(step.templateStepId ?? "")?.subProcesses ?? []).find((s) => s.id === id)?.codeFile;
    if (editor && written) {
      await openSubProcessCode(id, editor);
      setStatus(t("designer.openedIn", { editor }));
    }
  } catch (error) {
    showError(error);
  }
}

// The timer (Task; Sally, 2026-10-07): "If nobody acts within [h] h [min] min, take [action]", in hours
// and minutes (user decision: not days; a minute is the smallest unit); quick times fill it. Without a timer only
// "+ Add timer" shows; an opened one is saved once an action is chosen (no automatic action by accident).
let timerOpenFor: string | null = null; // the step whose new timer is being set (not saved yet)

function renderTimer(form: HTMLFormElement, step: FlowNodeDto, waits: boolean): void {
  element("timer-row").hidden = !waits;
  const has = step.timerMinutes != null && step.timerActionId != null;
  const open = has || timerOpenFor === step.templateStepId;
  element("timer-add").hidden = open;
  element("timer-setting").hidden = !open;
  const action = form.elements.namedItem("timerActionId") as HTMLSelectElement;
  action.replaceChildren(new Option(t("designer.chooseAction"), ""), ...(step.actions ?? []).map((a) => new Option(a.name ?? "", a.actionId ?? "")));
  action.value = step.timerActionId ?? "";
  const minutes = step.timerMinutes ?? 24 * 60;
  field(form, "timerHours").value = String(Math.floor(minutes / 60));
  field(form, "timerMinutes").value = String(minutes % 60);
  (form.elements.namedItem("timerCounts") as HTMLSelectElement).value = step.timerCounts ?? "Clock";
}

// The timer as the request sends it: both set or both empty (the backend checks the same), and what it counts (the clock
// or the business calendar's working time); undefined while it is not complete yet (no action chosen, no time) - nothing
// changes then.
function timerOf(form: HTMLFormElement): { timerMinutes: number | null; timerActionId: string | null; timerCounts: string | null } | undefined {
  if (element("timer-setting").hidden) return { timerMinutes: null, timerActionId: null, timerCounts: null };
  const action = (form.elements.namedItem("timerActionId") as HTMLSelectElement).value;
  const hours = Number(field(form, "timerHours").value || 0);
  const minutes = Number(field(form, "timerMinutes").value || 0);
  const total = hours * 60 + minutes;
  if (action === "" || !Number.isInteger(hours) || !Number.isInteger(minutes) || hours < 0 || minutes < 0 || total < 1) return undefined;
  return { timerMinutes: total, timerActionId: action, timerCounts: (form.elements.namedItem("timerCounts") as HTMLSelectElement).value };
}

async function saveStepPanel(): Promise<void> {
  if (selection?.kind !== "step") return;
  const form = element<HTMLFormElement>("panel-step");
  const stepId = selection.id;
  const current = design?.nodes?.find((n) => n.templateStepId === stepId);
  const timer = (element("timer-row").hidden ? null : timerOf(form))
    ?? { timerMinutes: current?.timerMinutes ?? null, timerActionId: current?.timerActionId ?? null, timerCounts: current?.timerCounts ?? null };
  await save(() =>
    saveStep(stepId, {
      name: field(form, "name").value.trim(),
      assignees: element<AssigneePicker>("step-assignees").request,
      ...timer,
      watchers: element<AssigneePicker>("step-watchers").request,
    }),
  );
}

// ---- Scheduled starts (the start step; Sally, 2026-10-07) --------------------------------------
// One row each: the phrase ("Monthly · day 1 at 09:00 · as Gul Mudur · Send"), when it runs next, × asking first; a
// stopped one in red with why and "Try again". "+ Add schedule" opens one sentence: "Start [every month] from [day]
// [time] as [person] taking [action]". The backend checks everything (who may be named, the start action).
let scheduleAsking: string | null = null; // the row asking "Remove?"

function renderSchedules(form: HTMLFormElement, step: FlowNodeDto, start: boolean): void {
  element("schedule-row").hidden = !start;
  if (!start) return;
  const actions = step.actions ?? [];
  element("schedule-needs-action").hidden = actions.length > 0;
  element("schedule-add").hidden = actions.length === 0 || !element("schedule-form").hidden;
  element("schedule-list").replaceChildren(...(step.schedules ?? []).map((s) => {
    const item = document.createElement("li");
    item.className = `schedule-item${s.problem ? " is-stopped" : ""}`;
    if (scheduleAsking === s.id) {
      const yes = textElement("button", t("common.remove"), "picker-confirm-yes") as HTMLButtonElement;
      yes.type = "button";
      yes.addEventListener("click", () => {
        scheduleAsking = null;
        void save(() => deleteSchedule(s.id ?? ""), t("designer.scheduleRemoved"));
      });
      const no = textElement("button", t("common.cancel"), "picker-confirm-no") as HTMLButtonElement;
      no.type = "button";
      no.addEventListener("click", () => {
        scheduleAsking = null;
        renderPanel();
      });
      item.append(textElement("span", t("designer.removeScheduleAsk", { schedule: schedulePhrase(s) })), yes, no);
      queueMicrotask(() => yes.focus());
      return item;
    }
    item.append(textElement("span", schedulePhrase(s)));
    if (s.problem) {
      const retry = textElement("button", t("designer.tryAgain"), "btn-link") as HTMLButtonElement;
      retry.type = "button";
      retry.addEventListener("click", () => void save(() => retrySchedule(s.id ?? ""), t("designer.runsAgain")));
      const line = textElement("span", `${t("designer.stopped", { problem: s.problem })} `, "form-text schedule-problem");
      line.append(retry);
      item.append(line);
    } else {
      const next = s.nextRunAt ? t("designer.nextRun", { moment: formatDate(s.nextRunAt) }) : t("designer.ranOnce");
      const last = s.lastRunAt ? t("designer.lastRun", { moment: formatDate(s.lastRunAt) }) : null;
      item.append(textElement("span", [next, last].filter(Boolean).join(" · "), "form-text"));
    }
    const remove = textElement("button", "×", "picker-remove") as HTMLButtonElement;
    remove.type = "button";
    remove.title = t("designer.removeSchedule");
    remove.setAttribute("aria-label", t("designer.removeNamed", { name: schedulePhrase(s) }));
    remove.addEventListener("click", () => {
      scheduleAsking = s.id ?? null;
      renderPanel();
    });
    item.append(remove);
    return item;
  }));
  // The form's choices: who may start it today, the start's actions (no choice when it has one).
  const as = form.elements.namedItem("scheduleAs") as HTMLSelectElement;
  const keep = as.value;
  as.replaceChildren(new Option(t("designer.choosePerson"), ""), ...(design?.starters ?? []).map((p) => new Option(p.name ?? "", p.id ?? "")));
  as.value = keep;
  const action = form.elements.namedItem("scheduleAction") as HTMLSelectElement;
  action.replaceChildren(...actions.map((a) => new Option(a.name ?? "", a.actionId ?? "")));
  action.hidden = actions.length <= 1;
  element("schedule-action-label").hidden = actions.length <= 1;
}

function openScheduleForm(): void {
  const form = element<HTMLFormElement>("panel-step");
  const tomorrow = new Date(Date.now() + 24 * 60 * 60 * 1000);
  field(form, "scheduleDate").value = `${tomorrow.getFullYear()}-${String(tomorrow.getMonth() + 1).padStart(2, "0")}-${String(tomorrow.getDate()).padStart(2, "0")}`;
  field(form, "scheduleTime").value = "09:00";
  (form.elements.namedItem("scheduleDayOff") as HTMLSelectElement).value = "Run";
  element("schedule-form").hidden = false;
  element("schedule-add").hidden = true;
  (form.elements.namedItem("scheduleRepeat") as HTMLSelectElement).focus();
}

function closeScheduleForm(): void {
  element("schedule-form").hidden = true;
  if (selection?.kind === "step") renderPanel();
}

async function saveSchedule(): Promise<void> {
  if (selection?.kind !== "step") return;
  const form = element<HTMLFormElement>("panel-step");
  const day = field(form, "scheduleDate").value;
  const time = field(form, "scheduleTime").value;
  const [y, m, d] = day.split("-").map(Number);
  const [h, min] = time.split(":").map(Number);
  // The chosen day and time are local; the backend keeps the moment.
  const startsAt = day && time ? new Date(y!, m! - 1, d!, h!, min!).toISOString() : "";
  const action = form.elements.namedItem("scheduleAction") as HTMLSelectElement;
  const stepId = selection.id;
  await save(() => addSchedule(stepId, {
    repeat: (form.elements.namedItem("scheduleRepeat") as HTMLSelectElement).value,
    startsAt,
    onBehalfOfUserId: (form.elements.namedItem("scheduleAs") as HTMLSelectElement).value || "00000000-0000-0000-0000-000000000000",
    actionId: action.value || null,
    onNonWorkingDay: (form.elements.namedItem("scheduleDayOff") as HTMLSelectElement).value,
  }), t("designer.scheduleAdded"));
  if (element("error").hidden) closeScheduleForm();
}

// A setting tab under a card (watchers, timer, the start's schedules): the step is selected and that setting is
// brought into view.
function openStepSetting(stepId: string, setting: string): void {
  select({ kind: "step", id: stepId });
  if (setting === "subprocesses") {
    element("sub-process-row").scrollIntoView({ block: "nearest" });
    element("sub-process-row").querySelector<HTMLElement>("select")?.focus();
    return;
  }
  if (setting === "schedules") {
    element("schedule-row").scrollIntoView({ block: "nearest" });
    if (element("schedule-form").hidden && !element("schedule-add").hidden && (stepById(stepId)?.schedules ?? []).length === 0) openScheduleForm();
    else element("schedule-row").querySelector<HTMLElement>("button")?.focus();
    return;
  }
  const row = element(setting === "timer" ? "timer-row" : "watcher-row");
  row.scrollIntoView({ block: "nearest" });
  if (setting === "timer" && element("timer-setting").hidden) {
    timerOpenFor = stepId;
    renderPanel();
  }
  const target = setting === "timer"
    ? row.querySelector<HTMLElement>("input[name=timerHours]")
    : element("step-watchers").querySelector<HTMLElement>("input");
  target?.focus();
}

// ---- Action panel --------------------------------------------------------------------------

function renderActionPanel(actionId: string): void {
  const { step, action } = actionById(actionId)!;
  const form = element<HTMLFormElement>("panel-action");
  element("action-step").textContent = t("designer.onStep", { step: step.name ?? "" });
  field(form, "name").value = action.name ?? "";
  checkbox(form, "hideOnFirstVisit").checked = Boolean(action.hideOnFirstVisit);
  checkbox(form, "hideOnRevisit").checked = Boolean(action.hideOnRevisit);
  exclusiveVisibility(form);
  // Its own C# ([Action]): what runs, and a link that opens it (or adds it), as a step's code row.
  element("action-code-state").textContent = t("designer.codeStateOf", { name: action.name ?? "", state: codeState(action.hasCode, action.codeFile) });
  const code = element<HTMLButtonElement>("action-code");
  code.textContent = action.codeFile || action.hasCode ? t("common.open") : t("common.add");
  code.hidden = !action.codeFile && !action.hasCode && !design?.canWriteConditions;
  code.onclick = () => void openTheActionCode(actionId);

  const paths = (design?.edges ?? []).filter((e) => e.actionId === actionId);
  element("action-paths").replaceChildren(
    ...paths.map((path) => {
      const item = document.createElement("li");
      const target = textElement("button", `→ ${stepById(path.toStepId ?? "")?.name ?? ""}`, "design-action-name");
      target.type = "button";
      target.title = t("designer.openPath");
      target.addEventListener("click", () => select({ kind: "path", id: path.transitionId ?? "" }));
      item.append(target);
      if (path.hasCondition || path.conditionFile) {
        item.append(textElement("span", "C#", "design-condition-mark"));
      }
      item.append(linkButton(t("common.remove"), () => void save(() => deletePath(path.transitionId ?? ""))));
      return item;
    }),
  );
  element("action-paths").hidden = paths.length === 0;
  element("action-no-paths").hidden = paths.length > 0;
  // The same choices as its right-click menu.
  element("action-add").replaceChildren(
    ...pathChoices(actionId, step.templateStepId ?? "").map((choice) => {
      const button = textElement("button", `+ ${choice.label}`, "btn-link");
      button.type = "button";
      button.addEventListener("click", choice.run);
      return button;
    }),
  );
}

// Where an action can lead: a new step or a step it does not lead to yet. The start is one of them:
// going back there gives the requester a task to revise and send again. So is the action's own step
// (2026-12-01): taking the action opens the step again, for its next round. The right-click menu and
// the action panel both offer these.
function pathChoices(actionId: string, stepId: string): MenuEntry[] {
  const already = new Set((design?.edges ?? []).filter((e) => e.actionId === actionId).map((e) => e.toStepId));
  const existing = (design?.nodes ?? []).filter((n) => !already.has(n.templateStepId));
  return [
    { label: t("designer.newStepMenu"), run: () => void addNewStep(actionId) },
    ...existing.map((n) => ({
      label: n.templateStepId === stepId ? t("designer.backToThisStep")
        : n.stepType === "Start" ? t("designer.backToInitiator", { step: n.name ?? "" }) : t("designer.toStep", { step: n.name ?? "" }),
      run: () => void save(() => addPath(actionId, { toStepId: n.templateStepId ?? null, newStepName: null, newStepType: null })),
    })),
  ];
}

// ---- Path panel ----------------------------------------------------------------------------

function renderPathPanel(path: FlowEdgeDto): void {
  const from = stepById(path.fromStepId ?? "")?.name ?? "";
  const to = stepById(path.toStepId ?? "")?.name ?? "";
  element("path-summary").textContent = route(from, path.actionName, to);

  const add = element<HTMLButtonElement>("add-condition");
  add.hidden = Boolean(path.hasCondition || path.conditionFile);
  renderConditionFile(path.conditionFile ?? null);
  // A condition only decides whether the path is followed; what the action does is the action's own code.
  const action = path.actionName ? t("designer.actionDoesWhat", { action: path.actionName }) : null;
  const sentences = (...parts: (string | null)[]): string => parts.filter(Boolean).join(" ");
  if (path.hasCondition) {
    element("path-condition").textContent = sentences(t("designer.conditionRuns"), action);
  } else if (path.conditionFile) {
    element("path-condition").textContent = sentences(t("designer.conditionWritten"), action);
  } else {
    const when = path.actionName ? t("designer.alwaysWhen", { action: path.actionName }) : t("designer.always");
    element("path-condition").textContent = design?.canWriteConditions
      ? sentences(when, t("designer.addConditionHint"), action)
      : sentences(when, t("designer.conditionsDevOnly"));
    add.hidden = !design?.canWriteConditions;
  }
  // "Remove condition" only while the file is the designer's untouched skeleton; changed by hand, it is removed in the editor.
  const file = Boolean(path.conditionFile);
  const removable = file && path.canRemoveCondition === true;
  element("remove-condition").hidden = !removable || removingCondition === path.transitionId;
  element("remove-condition-ask").hidden = !removable || removingCondition !== path.transitionId;
  element("condition-changed").hidden = !file || path.canRemoveCondition !== false;
}

async function removeTheCondition(): Promise<void> {
  if (selection?.kind !== "path") return;
  const pathId = selection.id;
  removingCondition = null;
  // The path is followed every time once the code compiles again: <bpm-code-state> says when, and the design is read again.
  await save(() => removeCondition(pathId), t("designer.conditionRemoved"));
  if (selection?.kind === "path") renderPanel(); // refused: the question closes, the error says why
}

// The file's full path (to copy) and the editors found on this machine; the choice is remembered in
// this browser (a convenience: it only preselects the list).
const EDITOR_KEY = "bpm.designer.editor";

function renderConditionFile(file: string | null): void {
  const editors = design?.editors ?? [];
  element("path-file").hidden = file === null;
  element("path-file-name").textContent = file ?? "";
  const select = element<HTMLSelectElement>("path-editor");
  select.replaceChildren(...editors.map((editor) => new Option(editor, editor)));
  select.value = editors.includes(remembered() ?? "") ? remembered()! : (editors[0] ?? "");
  select.hidden = editors.length === 0;
  element("path-open").hidden = editors.length === 0;
}

function remembered(): string | null {
  try {
    return localStorage.getItem(EDITOR_KEY);
  } catch {
    return null;
  }
}

async function openTheCondition(): Promise<void> {
  if (selection?.kind !== "path") return;
  const editor = element<HTMLSelectElement>("path-editor").value;
  try {
    localStorage.setItem(EDITOR_KEY, editor);
  } catch {
    // not remembered; the list still works
  }
  hideError();
  try {
    await openCondition(selection.id, editor);
    setStatus(t("designer.openedIn", { editor }));
  } catch (error) {
    showError(error);
  }
}

// A path's condition, asked first: the dialog says what it is and where it goes; on OK it is written
// (Paths/GoTo<To>After<From><Action>.cs) when there is none, then opened. It runs as soon as it is saved.
async function openThePathCondition(pathId: string): Promise<void> {
  const path = pathById(pathId);
  if (path === undefined) return;
  const from = stepById(path.fromStepId ?? "")?.name ?? "";
  const to = stepById(path.toStepId ?? "")?.name ?? "";
  const way = route(from, path.actionName, to);
  const exists = Boolean(path.conditionFile);
  // A condition only decides; what the action does is the action's own code (2026-12-02).
  const elsewhere = path.actionName ? t("designer.actionDoesWhatNotHere", { action: path.actionName }) : null;
  const editor = await askCode({
    title: exists ? t("designer.openConditionTitle") : t("designer.addConditionTitle"),
    text: [exists ? t("designer.conditionOpenText", { route: way }) : t("designer.conditionAddText", { route: way }), elsewhere].filter(Boolean).join(" "),
    where: path.conditionFile ?? t("designer.writtenToPaths"),
    ok: exists ? t("common.open") : t("designer.addAndOpen"),
    canWrite: exists || Boolean(design?.canWriteConditions),
  });
  if (editor === null) return;
  hideError();
  try {
    if (!exists) await save(async () => (await addCondition(pathId)).design!, t("designer.conditionFileWritten"));
    if (editor && pathById(pathId)?.conditionFile) {
      await openCondition(pathId, editor);
      setStatus(t("designer.openedIn", { editor }));
    }
  } catch (error) {
    showError(error);
  }
}

// ---- Step code (SDK 1.10) ---------------------------------------------------------------------

// A step's enter / exit code, asked first like a path's condition: written on OK when there is none
// (Steps/On<Step>Enter|Exit.cs), then opened. It runs as soon as it is saved and compiled.
async function openTheStepCode(stepId: string, kind: StepCodeKind): Promise<void> {
  const node = stepById(stepId);
  if (node === undefined) return;
  const file = kind === "enter" ? node.enterCodeFile : node.exitCodeFile;
  const when = kind === "enter"
    ? t("designer.whenArrives", { step: node.name ?? "" })
    : t("designer.whenLeaves", { step: node.name ?? "" });
  const editor = await askCode({
    title: file
      ? kind === "enter" ? t("designer.openPreWorkTitle") : t("designer.openPostWorkTitle")
      : kind === "enter" ? t("designer.addPreWorkTitle") : t("designer.addPostWorkTitle"),
    text: file
      ? t("designer.stepCodeOpenText", { when })
      : t("designer.stepCodeAddText", { when }),
    where: file ?? t("designer.writtenToSteps"),
    ok: file ? t("common.open") : t("designer.addAndOpen"),
    canWrite: Boolean(file) || Boolean(design?.canWriteConditions),
  });
  if (editor === null) return;
  hideError();
  try {
    if (!file) await save(async () => (await addStepCode(stepId, kind)).design!, kind === "enter" ? t("designer.preWorkWritten") : t("designer.postWorkWritten"));
    const written = kind === "enter" ? stepById(stepId)?.enterCodeFile : stepById(stepId)?.exitCodeFile;
    if (editor && written) {
      await openStepCode(stepId, kind, editor);
      setStatus(t("designer.openedIn", { editor }));
    }
  } catch (error) {
    showError(error);
  }
}

// An action's own code ([Action], 2026-12-01; its tab's ⚡ since 2026-12-02), asked first like a step's: written on OK when
// there is none (Saves/On<Step><Action>.cs; with a record file it comes ready to write this process's row), then opened:
// what a button does goes in the button's code - e.g. "Accept" sets IsAccepted on the process's row.
async function openTheActionCode(actionId: string): Promise<void> {
  const found = actionById(actionId);
  if (found === undefined) return;
  const { step, action } = found;
  const file = action.codeFile;
  const editor = await askCode({
    title: file ? t("designer.openActionCodeTitle") : t("designer.addActionCodeTitle"),
    text: file
      ? t("designer.actionCodeOpenText", { action: action.name ?? "", step: step.name ?? "" })
      : t("designer.actionCodeAddText", { action: action.name ?? "", step: step.name ?? "" }),
    where: file ?? t("designer.writtenToSaves"),
    ok: file ? t("common.open") : t("designer.addAndOpen"),
    canWrite: Boolean(file) || Boolean(design?.canWriteConditions),
  });
  if (editor === null) return;
  hideError();
  try {
    if (!file) await save(async () => (await addActionCode(actionId)).design!, t("designer.actionCodeWritten"));
    const written = actionById(actionId)?.action.codeFile;
    if (editor && written) {
      await openActionCode(actionId, editor);
      setStatus(t("designer.openedIn", { editor }));
    }
  } catch (error) {
    showError(error);
  }
}

// The confirmation before code is written or opened. Answers the chosen editor ("" when none is found:
// the file is still written), or null when cancelled. Not on a development machine: says so, nothing else.
function askCode(ask: { title: string; text: string; where: string; ok: string; canWrite: boolean }): Promise<string | null> {
  const dialog = element<HTMLDialogElement>("code-dialog");
  const form = dialog.querySelector("form")!;
  const editors = design?.editors ?? [];
  dialog.querySelector("[data-title]")!.textContent = ask.title;
  dialog.querySelector("[data-text]")!.textContent = ask.canWrite ? ask.text : t("designer.devOnlyCode");
  dialog.querySelector("[data-where]")!.textContent = ask.where;
  const select = form.querySelector("select")!;
  select.replaceChildren(...editors.map((e) => new Option(e, e)));
  select.value = editors.includes(remembered() ?? "") ? remembered()! : (editors[0] ?? "");
  form.querySelector<HTMLElement>("[data-editor-row]")!.hidden = editors.length === 0;
  const ok = form.querySelector<HTMLButtonElement>("[data-ok]")!;
  ok.textContent = ask.ok;
  ok.hidden = !ask.canWrite;
  return new Promise((resolve) => {
    let answered: string | null = null;
    form.onsubmit = (event) => {
      event.preventDefault();
      answered = select.value;
      try {
        if (answered) localStorage.setItem(EDITOR_KEY, answered);
      } catch {
        // not remembered; the list still works
      }
      dialog.close();
    };
    (form.querySelector("[data-close]") as HTMLButtonElement).onclick = () => dialog.close();
    dialog.onclose = () => {
      form.onsubmit = null;
      resolve(answered);
    };
    dialog.showModal();
  });
}

// The step panel's Code rows: what runs, and a link that opens it (or adds it).
function renderStepCode(step: FlowNodeDto): void {
  const row = element("step-code-row");
  for (const kind of ["enter", "exit"] as const) {
    const running = kind === "enter" ? step.hasEnterCode : step.hasExitCode;
    const file = kind === "enter" ? step.enterCodeFile : step.exitCodeFile;
    // The card's words (Pre-work / Post-work) and when each runs.
    const when = kind === "enter" ? t("designer.preWorkOnArriving") : t("designer.postWorkOnLeaving");
    element(`step-code-${kind}-state`).textContent = t("designer.codeStateLine", { when, state: codeState(running, file) });
    const link = row.querySelector<HTMLButtonElement>(`[data-step-code="${kind}"]`)!;
    link.textContent = file || running ? t("common.open") : t("common.add");
    link.hidden = !file && !running && !design?.canWriteConditions;
    link.onclick = () => void openTheStepCode(step.templateStepId ?? "", kind);
  }
}

async function addTheCondition(): Promise<void> {
  if (selection?.kind !== "path") return;
  const pathId = selection.id;
  await save(async () => {
    const written = await addCondition(pathId);
    return written.design!;
  }, t("designer.conditionFileWritten"));
}

// ---- Canvas events and menus ----------------------------------------------------------------

function wireCanvas(): void {
  const flow = element<FlowDiagram>("design");

  flow.addEventListener("path-select", (event) => select({ kind: "path", id: detail(event).transitionId }));
  // An "if": the path's condition is opened (written first when there is none).
  flow.addEventListener("path-code", (event) => {
    const pathId = detail(event).transitionId;
    select({ kind: "path", id: pathId });
    void openThePathCondition(pathId);
  });
  flow.addEventListener("select-none", () => select(null));
  // Left click selects (the panel opens); right click also opens the menu at the pointer.
  flow.addEventListener("step-select", (event) => select({ kind: "step", id: detail(event).stepId }));
  // A bolt: the step's enter / exit code is opened (written first when there is none).
  flow.addEventListener("step-code", (event) => {
    const { stepId, kind } = (event as CustomEvent).detail as { stepId: string; kind: StepCodeKind };
    select({ kind: "step", id: stepId });
    void openTheStepCode(stepId, kind);
  });
  flow.addEventListener("step-setting", (event) => {
    const { stepId, setting } = (event as CustomEvent).detail as { stepId: string; setting: string };
    openStepSetting(stepId, setting);
  });
  flow.addEventListener("port-select", (event) => select({ kind: "action", id: detail(event).actionId }));
  // An action tab's ⚡: the action's own code is opened (written first when there is none), as its panel's Code link does.
  flow.addEventListener("action-code", (event) => {
    const actionId = detail(event).actionId;
    select({ kind: "action", id: actionId });
    void openTheActionCode(actionId);
  });
  // Dragging: an action onto a step adds a path; a path's end onto a step moves it there.
  flow.addEventListener("port-drop", (event) => {
    const { actionId, toStepId } = (event as CustomEvent).detail;
    void save(() => addPath(actionId, { toStepId, newStepName: null, newStepType: null }));
  });
  flow.addEventListener("path-drop", (event) => {
    const { transitionId, toStepId } = (event as CustomEvent).detail;
    void save(() => movePath(transitionId, toStepId));
  });
  flow.addEventListener("step-menu", (event) => {
    const { stepId, x, y } = detail(event);
    const step = stepById(stepId);
    if (!step) return;
    select({ kind: "step", id: stepId });
    showMenu(x, y, [
      // A report has only its start step: no actions (ReportRules on the backend).
      ...(design?.isReport ? [] : [{ label: t("designer.addActionMenu"), run: () => void addTheAction(stepId) }]),
      { label: t("designer.renameMenu"), run: () => void renameTheStep(step) },
      ...(step.stepType === "Start" ? [] : [{ label: t("designer.deleteStep"), run: () => void save(() => deleteStep(stepId)) }]),
    ]);
  });
  // An action: where it leads - a new step, an end, or a step that is already there.
  flow.addEventListener("port-menu", (event) => {
    const { stepId, actionId, x, y } = detail(event);
    if (!actionId) return;
    select({ kind: "action", id: actionId });
    const action = actionById(actionId)?.action;
    const name = action?.name ?? "";
    showMenu(x, y, [
      ...pathChoices(actionId, stepId),
      null,
      // Its own code: what taking it does (the same as its tab's ⚡ and its panel's Code link).
      ...(action?.codeFile || action?.hasCode || design?.canWriteConditions ? [{ label: t("designer.codeMenu"), run: () => void openTheActionCode(actionId) }] : []),
      { label: t("designer.renameActionMenu"), run: () => void renameTheAction(actionId, name) },
      { label: t("designer.deleteAction"), run: () => void save(() => deleteAction(actionId)) },
    ]);
  });

  const menu = element("designer-menu");
  document.addEventListener("pointerdown", (event) => {
    if (!(event.target instanceof Node && menu.contains(event.target))) menu.hidden = true;
  });
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape") menu.hidden = true;
  });
}

function wirePanels(): void {
  element("panel-step").addEventListener("submit", (event) => {
    event.preventDefault();
    void saveStepPanel();
  });
  // Who does it, who watches it and its timer are saved at once (a refused change shows the saved values again);
  // the name waits for Save.
  for (const id of ["step-assignees", "step-watchers"]) {
    element(id).addEventListener("change", (event) => {
      if (event.target !== event.currentTarget) return; // the picker's own search box also says "change"
      event.stopPropagation();
      void saveStepPanel().then(() => renderPanel());
    });
  }
  // The timer: saved at once when complete; quick times fill hours and minutes.
  const saveTimer = (): void => {
    if (timerOf(element<HTMLFormElement>("panel-step")) !== undefined) void saveStepPanel().then(() => renderPanel());
  };
  for (const name of ["timerActionId", "timerHours", "timerMinutes", "timerCounts"]) {
    (element<HTMLFormElement>("panel-step").elements.namedItem(name) as HTMLElement).addEventListener("change", saveTimer);
  }
  for (const preset of element("timer-setting").querySelectorAll<HTMLButtonElement>("[data-timer-hours]")) {
    preset.addEventListener("click", () => {
      const form = element<HTMLFormElement>("panel-step");
      field(form, "timerHours").value = preset.dataset["timerHours"] ?? "0";
      field(form, "timerMinutes").value = "0";
      saveTimer();
    });
  }
  element("schedule-add").addEventListener("click", openScheduleForm);
  element("sub-process-add").addEventListener("click", () => void addTheSubProcess());
  (element<HTMLFormElement>("panel-step").elements.namedItem("subProcessesDone") as HTMLSelectElement).addEventListener("change", (event) => {
    if (selection?.kind !== "step") return;
    const stepId = selection.id;
    const actionId = (event.target as HTMLSelectElement).value || null;
    void save(() => setSubProcessesDone(stepId, { actionId }), t("designer.saved"));
  });
  element("schedule-cancel").addEventListener("click", closeScheduleForm);
  element("schedule-save").addEventListener("click", () => void saveSchedule());
  element("timer-add").addEventListener("click", () => {
    if (selection?.kind !== "step") return;
    timerOpenFor = selection.id;
    renderPanel();
    element("timer-setting").querySelector<HTMLElement>("input[name=timerHours]")?.focus();
  });
  element("timer-remove").addEventListener("click", () => {
    timerOpenFor = null;
    element("timer-setting").hidden = true;
    void saveStepPanel().then(() => renderPanel());
  });
  element("add-action").addEventListener("click", () => {
    if (selection?.kind === "step" && !design?.isReport) void addTheAction(selection.id);
  });
  element("delete-step").addEventListener("click", () => {
    if (selection?.kind === "step") {
      const stepId = selection.id;
      void save(() => deleteStep(stepId));
    }
  });
  element("delete-path").addEventListener("click", () => {
    if (selection?.kind === "path") {
      const pathId = selection.id;
      void save(() => deletePath(pathId));
    }
  });
  element("add-condition").addEventListener("click", () => void addTheCondition());
  // "Remove condition": asks in place first.
  element("remove-condition").addEventListener("click", () => {
    if (selection?.kind !== "path") return;
    removingCondition = selection.id;
    renderPanel();
    element("remove-condition-yes").focus();
  });
  element("remove-condition-no").addEventListener("click", () => {
    removingCondition = null;
    renderPanel();
  });
  element("remove-condition-yes").addEventListener("click", () => void removeTheCondition());
  element("path-open").addEventListener("click", () => void openTheCondition());
  element("path-file-copy").addEventListener("click", () => {
    void navigator.clipboard.writeText(element("path-file-name").textContent ?? "").then(() => setStatus(t("designer.pathCopied")));
  });
  element("panel-action").addEventListener("submit", (event) => {
    event.preventDefault();
    if (selection?.kind === "action") {
      const actionId = selection.id;
      const form = element<HTMLFormElement>("panel-action");
      void save(() =>
        renameAction(actionId, {
          name: field(form, "name").value.trim(),
          hideOnFirstVisit: checkbox(form, "hideOnFirstVisit").checked,
          hideOnRevisit: checkbox(form, "hideOnRevisit").checked,
        }),
      );
    }
  });
  // Both ticked would never offer the action: ticking one locks the other (the backend refuses it too).
  element("panel-action").addEventListener("change", () => exclusiveVisibility(element<HTMLFormElement>("panel-action")));
  // The two choices' words sit between their box and their example: a span round them would take the example's muted look
  // (designer.css), so they are put in the screens' language here.
  for (const [name, key] of [["hideOnFirstVisit", "designer.hideFirstTime"], ["hideOnRevisit", "designer.hideOnReturn"]] as const) {
    const words = checkbox(element<HTMLFormElement>("panel-action"), name).nextSibling;
    if (words !== null) words.textContent = ` ${t(key)} `;
  }
  element("delete-action").addEventListener("click", () => {
    if (selection?.kind === "action") {
      const actionId = selection.id;
      void save(() => deleteAction(actionId));
    }
  });
}

// null in the entries draws a separator line.
function showMenu(x: number, y: number, entries: (MenuEntry | null)[]): void {
  const menu = element("designer-menu");
  menu.replaceChildren(
    ...entries.map((entry) => {
      if (entry === null) {
        return document.createElement("hr");
      }
      const button = textElement("button", entry.label);
      button.type = "button";
      button.setAttribute("role", "menuitem");
      button.addEventListener("click", () => {
        menu.hidden = true;
        entry.run();
      });
      return button;
    }),
  );
  menu.hidden = false;
  menu.style.left = `${Math.min(x, window.innerWidth - menu.offsetWidth - 8)}px`;
  menu.style.top = `${Math.min(y, window.innerHeight - menu.offsetHeight - 8)}px`;
  menu.querySelector("button")?.focus();
}

// ---- Commands that ask for a name ---------------------------------------------------------------

async function addTheAction(stepId: string): Promise<void> {
  const answer = await askName(t("designer.addActionTitle"), "", false);
  if (answer) await save(() => addAction(stepId, { name: answer.name }));
}

async function addNewStep(actionId: string): Promise<void> {
  const answer = await askName(t("designer.newStepTitle"), "", true);
  if (answer) await save(() => addPath(actionId, newStep(answer.name, null, answer.assignees)));
}

// A path to a new step; with no type the backend makes a Task (its actions say what it is for).
function newStep(name: string, type: string | null, assignees: AssigneeRequest[] = []): AddPathRequest {
  return { toStepId: null, newStepName: name, newStepType: type, assignees };
}

async function renameTheStep(step: FlowNodeDto): Promise<void> {
  const answer = await askName(t("designer.renameStepTitle"), step.name ?? "", false);
  if (!answer) return;
  const stepId = step.templateStepId ?? "";
  await save(() =>
    saveStep(stepId, {
      name: answer.name,
      assignees: (step.assignees ?? []).map((a) => ({
        type: a.type ?? null,
        userId: a.userId ?? null,
        positionId: a.positionId ?? null,
        departmentId: a.departmentId ?? null,
        excluded: Boolean(a.isExcluded),
      })),
      timerMinutes: step.timerMinutes ?? null,
      timerActionId: step.timerActionId ?? null,
      timerCounts: step.timerCounts ?? null,
    }),
  );
}

async function renameTheAction(actionId: string, current: string): Promise<void> {
  const answer = await askName(t("designer.renameActionTitle"), current, false);
  if (answer) await save(() => renameAction(actionId, { name: answer.name }));
}

async function renameTheProcess(): Promise<void> {
  if (!design) return;
  const answer = await askName(t("designer.renameProcessTitle"), design.name ?? "", false);
  const id = design.id ?? "";
  if (answer) await save(() => renameProcess(id, { name: answer.name }));
}

// One small dialog for every name; a new step can also be assigned in it (optional).
function askName(title: string, value: string, withAssignees: boolean): Promise<{ name: string; assignees: AssigneeRequest[] } | null> {
  const dialog = element<HTMLDialogElement>("name-dialog");
  const form = dialog.querySelector("form")!;
  const picker = form.querySelector("bpm-assignee-picker")!;
  dialog.querySelector("[data-title]")!.textContent = title;
  field(form, "name").value = value;
  picker.value = [];
  form.querySelector<HTMLElement>("[data-assign-row]")!.hidden = !withAssignees;
  return new Promise((resolve) => {
    const finish = (answer: { name: string; assignees: AssigneeRequest[] } | null): void => {
      form.onsubmit = null;
      dialog.close();
      resolve(answer);
    };
    form.onsubmit = (event) => {
      event.preventDefault();
      const name = field(form, "name").value.trim();
      if (name !== "") finish({ name, assignees: withAssignees ? picker.request : [] });
    };
    (dialog.querySelector("[data-close]") as HTMLButtonElement).onclick = () => finish(null);
    dialog.onclose = () => resolve(null);
    dialog.showModal();
    (field(form, "name") as HTMLInputElement).select();
  });
}

// ---- Shared --------------------------------------------------------------------------------

// The design read again without a change (the code ran): one request, the selection kept; not while a change is on its way
// or something is being typed in the panel (drawing the panel again would put its saved values back).
async function readAgain(id: string): Promise<void> {
  if (saving || document.activeElement?.matches(".designer-side :is(input, select, textarea)")) return;
  try {
    render(await getDesign(id));
  } catch {
    // the next change or load reads it; the strip already said the code runs
  }
}

async function save(change: Change, done = t("designer.saved")): Promise<void> {
  if (saving) return;
  saving = true;
  hideError();
  setStatus(t("common.saving"));
  try {
    render(await change());
    setStatus(done);
  } catch (error) {
    setStatus("");
    showError(error);
  } finally {
    saving = false;
  }
}

// A path in words: "Request" — Approve → "Review" (an automatic one says so).
function route(from: string, action: string | null | undefined, to: string): string {
  return t("designer.route", { from, action: action ?? t("designer.automatic"), to });
}

// Where a piece of code is: running, written and not running yet, or none.
function codeState(running: boolean | null | undefined, file: string | null | undefined): string {
  return running ? t("designer.stateRuns") : file ? t("designer.stateWritten") : t("designer.stateNone");
}

function stepById(id: string): FlowNodeDto | undefined {
  return (design?.nodes ?? []).find((n) => n.templateStepId === id);
}

// An action and the step it belongs to.
function actionById(id: string): { step: FlowNodeDto; action: FlowActionDto } | undefined {
  for (const step of design?.nodes ?? []) {
    const action = (step.actions ?? []).find((a) => a.actionId === id);
    if (action) return { step, action };
  }
  return undefined;
}

function pathById(id: string): FlowEdgeDto | undefined {
  return (design?.edges ?? []).find((e) => e.transitionId === id);
}

function checkbox(form: HTMLFormElement, name: string): HTMLInputElement {
  return form.elements.namedItem(name) as HTMLInputElement;
}

function exclusiveVisibility(form: HTMLFormElement): void {
  const first = checkbox(form, "hideOnFirstVisit");
  const again = checkbox(form, "hideOnRevisit");
  first.disabled = again.checked;
  again.disabled = first.checked;
}

function field(form: HTMLFormElement, name: string): HTMLInputElement | HTMLSelectElement {
  return form.elements.namedItem(name) as HTMLInputElement | HTMLSelectElement;
}

function linkButton(label: string, run: () => void): HTMLButtonElement {
  const button = textElement("button", label, "btn-link");
  button.type = "button";
  button.addEventListener("click", run);
  return button;
}


function detail(event: Event): { stepId: string; actionId: string; transitionId: string; x: number; y: number } {
  return (event as CustomEvent).detail;
}

function setStatus(text: string): void {
  const status = element("save-status");
  status.textContent = text;
  status.title = text; // the toolbar cuts a long one; the whole text on hover
}
