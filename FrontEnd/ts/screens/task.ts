import { ApiError } from "../api/http.js";
import { callStart, exportReport, getStartForm, lookupStart, previewStart, startProcess } from "../api/processes.js";
import { actOnTask, callTask, getProcessPage, getTask, lookupTask, previewTask } from "../api/tasks.js";
import type { DataListActionDto, LookupItemDto, PageActionDto, PageDto, PageFieldDto, PagePreviewDto, TaskDto } from "../api/types.js";
import { leaveNote } from "../alerts.js";
import { processKey } from "../components/app-sidebar.js";
import type { FormField, LookupEventDetail } from "../components/form-field.js";
import type { PageApi, PageModel } from "../components/page-view.js";
import type { ProcessId } from "../components/process-id.js";
import { inApp, onApp, tellApp } from "../app-bridge.js";
import { element, errorText, formatDate, requestNo, showError, showTimer, textElement } from "../dom.js";
import { startHref } from "../page-data.js";
import { locale, t, tParts, type TextKey } from "../i18n.js";

// One page for starting a process (?template=<id>, &fill=<values> from a list's button, &ticket=<key> from a ticket,
// &back=1 when a page's button opened it: a process that ends at its start goes back there, "Saved."), for a
// task (?step=<id>) and for a process (?no=<number> or ?process=<id>: what opening a process from any list shows - its page,
// the step the backend picks; its flow is "View flow", user decision 2026-11-15). The page's buttons that start another
// process (SDK 1.17 [StartButton]) sit in the header, filled from the page's values. It draws the fields
// the backend sends, collects the editable values keyed by field GUID and sends the chosen action;
// who may act, validation and the next step are all decided by the backend (README decision 1).
// The layout comes from the page file (or the automatic one). When the process code has page rules,
// a changed value asks the backend for the page again (preview): fields may hide, become required or
// show computed values - the backend decides, this screen redraws.

// Where the page's preview, lookups and page.js calls go: the start page or a task page.
interface PageSource {
  preview: (values: Record<string, unknown>) => Promise<PagePreviewDto>;
  lookup: (fieldId: string, query: string, values: Record<string, unknown>) => Promise<LookupItemDto[]>;
  call: (name: string, args: Record<string, unknown>, values: Record<string, unknown>) => Promise<unknown>;
}

let source: PageSource | null = null;
let hasRules = false;
let canEditPage = false;

export async function renderTask(): Promise<void> {
  const params = new URLSearchParams(location.search);
  const templateId = params.get("template");
  const stepId = params.get("step");
  const process = { id: params.get("process"), no: params.get("no") };
  try {
    if (templateId) {
      markProcess(templateId);
      await renderStart(templateId, params.get("fill"), params.get("ticket"), params.get("back") === "1");
    } else if (stepId) {
      await renderTaskPage(await getTask(stepId));
    } else if (process.id || process.no) {
      await renderTaskPage(await getProcessPage(process));
    } else {
      showError(new Error(t("task.noneGiven")));
    }
  } catch (error) {
    showError(error);
  }
}

// The menu marks the process this page is of (its start form, its report, one of its tasks).
function markProcess(templateId: string): void {
  if (templateId) document.querySelector("bpm-sidebar")?.setAttribute("active", processKey(templateId));
}

// ---- Starting a process -----------------------------------------------------------------------

// fill: from a list's button (Stock levels → Count stock for this item): the backend fills the form with it.
// ticket: started from a ticket (ERP-12): the process keeps it (the backend checks the person may work on it).
// back: a page's button opened it (a list row's, a page's start button): a process that ends at its start (a record
// form: Item, Company) goes back to that page saying "Saved." instead of opening the ended process's page.
async function renderStart(templateId: string, fill: string | null, ticket: string | null, back: boolean): Promise<void> {
  const form = await getStartForm(templateId, fill);
  const report = Boolean(form.isReport);
  document.title = report ? `Arvord · ${form.name ?? ""}` : `Arvord · ${t("task.startTitle", { name: form.name ?? "" })}`;
  element("eyebrow").textContent = report ? t("task.report") : t("home.startProcess");
  element("title").textContent = form.name ?? "";
  source = {
    preview: (values) => previewStart(templateId, values),
    lookup: (fieldId, query, values) => lookupStart(templateId, fieldId, query, values),
    call: (name, args, values) => callStart(templateId, name, args, values),
  };
  hasRules = Boolean(form.hasRules);
  showPageProblem(form.pageProblem);
  document.querySelector("bpm-code-state")!.show(form.templateId ?? "", form.pendingCode, form.codeErrors);
  // A report's lists can be downloaded (with the values typed now); its page is drawn with them.
  downloads = report
    ? { formats: form.exportFormats ?? [], run: (command, columns, labels, format) => exportReport(templateId, { command, columns, labels, format, values: collectValues() }) }
    : undefined;
  rowActions = form.rowActions ?? undefined;
  renderPage(form.page ?? {}, form.fields ?? [], true);
  showStartButtons(form.startButtons ?? []);
  if (ticket && !report) {
    const link = element<HTMLAnchorElement>("from-ticket-link");
    link.href = `ticket.html?key=${encodeURIComponent(ticket)}`;
    link.textContent = ticket;
    element("from-ticket").replaceChildren(...tParts("task.startedFromTicket", { ticket: link }));
    element("from-ticket").hidden = false;
  }

  // A report is opened, never started: Refresh fills its lists again with the values typed now.
  if (report) {
    const refresh = textElement("button", t("common.refresh"), "btn-primary");
    refresh.type = "button";
    refresh.addEventListener("click", () => document.querySelector("bpm-page")?.refreshLists());
    offerActions([refresh]);
    return;
  }

  // The start step's actions become the buttons (e.g. "Submit"); without actions it is one "Start".
  const actions: (PageActionDto | null)[] = (form.actions ?? []).length > 0 ? (form.actions ?? []) : [null];
  offerActions(
    actions.map((action, index) => {
      const button = textElement("button", action?.name ?? t("task.start"), index === 0 ? "btn-primary" : "btn-secondary");
      button.type = "button";
      button.addEventListener("click", () =>
        void submit(button, async () => {
          const started = await startProcess(templateId, {
            values: collectValues(),
            actionId: action?.actionId ?? null,
            ticketKey: ticket,
          });
          if (inApp) tellApp({ type: "started", instanceId: started.instanceId ?? "", status: started.status ?? "" });
          else if (!(back && started.status === "Completed" && goBackSaved())) location.assign(processPage(started.instanceId));
        }),
      );
      return button;
    }),
  );
}

// ---- A task -----------------------------------------------------------------------------------

// A process's page after it was started or acted on: the step the backend picks (the next task, if it is the caller's).
function processPage(instanceId: string | null | undefined): string {
  return `task.html?process=${encodeURIComponent(instanceId ?? "")}`;
}

// A record form a page's button opened has ended at its start: back to that page (still this tab's previous one), with
// "Saved." in the screen's corner there. False: it is not known where it came from (the ended process's page opens).
function goBackSaved(): boolean {
  let from: URL;
  try {
    from = new URL(document.referrer);
  } catch {
    return false;
  }
  if (from.origin !== location.origin) return false;
  leaveNote(t("common.saved"));
  if (history.length > 1) history.back();
  else location.assign(from.href);
  return true;
}

// The page's buttons that start another process (SDK 1.17 [StartButton], only the ones this person may use), at the right
// of the header as Home's "Start new process"; each takes this page's values as they are when it is followed (its fills).
function showStartButtons(buttons: DataListActionDto[]): void {
  const box = element("start-buttons");
  box.replaceChildren(...buttons.map((button) => {
    const link = textElement("a", button.label ?? "", "btn-secondary") as HTMLAnchorElement;
    const fill = (): void => {
      link.href = startHref(button, fieldValue);
    };
    fill();
    link.addEventListener("pointerdown", fill);
    link.addEventListener("click", fill);
    return link;
  }));
  box.hidden = buttons.length === 0;
}

// A field's value on the page now, by its Id (null: the step does not show it).
function fieldValue(fieldId: string): unknown {
  const control = [...element("fields").querySelectorAll<FormField>("bpm-field")].find((f) => f.fieldId === fieldId);
  return control?.value ?? null;
}

// The page only (user decision 2026-11-15): the process's flow, its steps and its family are on "View flow".
async function renderTaskPage(task: TaskDto): Promise<void> {
  const stepId = task.stepId ?? "";
  markProcess(task.templateId ?? "");
  document.title = `Arvord · ${task.stepName ?? t("task.task")}`;
  element("eyebrow").textContent = task.workflowName ?? t("task.task");
  element<ProcessId>("process-id").show(task.requestNumber);
  element("title").textContent = task.stepName ?? "";
  renderMeta(task);

  const flowLink = element<HTMLAnchorElement>("flow-link");
  flowLink.href = `instance.html?id=${encodeURIComponent(task.instanceId ?? "")}`;
  flowLink.hidden = false;

  const problem = element("problem");
  problem.textContent = task.approverProblem ? t("task.cannotMoveOn", { problem: task.approverProblem }) : "";
  problem.hidden = !task.approverProblem;

  source = {
    preview: (values) => previewTask(stepId, values),
    lookup: (fieldId, query, values) => lookupTask(stepId, fieldId, query, values),
    call: (name, args, values) => callTask(stepId, name, args, values),
  };
  hasRules = Boolean(task.hasRules);
  showPageProblem(task.pageProblem);
  document.querySelector("bpm-code-state")!.show(task.templateId ?? "", task.pendingCode, task.codeErrors);
  // A step whose sub-processes still run takes no action yet (the backend says so: waitsFor): the page says why
  // instead of offering buttons the engine would refuse.
  const canAct = Boolean(task.canAct) && !task.waitsFor;
  renderPage(task.page ?? {}, task.fields ?? [], canAct);
  showStartButtons(task.startButtons ?? []);
  element("state-note").textContent = task.waitsFor && task.isOpen
    ? t("task.actionsComeBack", { waitsFor: task.waitsFor })
    : stateNote(task);
  element("state-note").hidden = canAct;

  offerActions((canAct ? (task.actions ?? []) : []).map((action, index) => actionButton(stepId, task, action, index === 0)));
}

function renderMeta(task: TaskDto): void {
  element("meta").hidden = false;
  element("initiator").textContent = task.initiatorName || "—";
  element("opened").textContent = formatDate(task.openedAt);
  showTimer(element("timer"), task);
}

// A step submitted before design versions is drawn with today's design and the latest values.
function stateNote(task: TaskDto): string {
  return closedNote(task) + (task.isApproximate ? ` ${t("task.approximate")}` : "");
}

// A process's status in the closed note's sentence ("This process is completed.").
const STATUS_WORDS: Readonly<Record<string, TextKey>> = {
  Running: "status.running",
  Completed: "status.completed",
  Cancelled: "status.cancelled",
};

function closedNote(task: TaskDto): string {
  if (task.isOpen) {
    return t("task.waitingForApprover");
  }
  if (task.actionName) {
    const done = [task.actionName, task.actedByName, formatDate(task.actedAt)].filter(Boolean).join(" · ");
    return t("task.done", { done });
  }
  const status = task.instanceStatus ?? "";
  const word = STATUS_WORDS[status];
  return t("task.processIs", { status: word ? t(word).toLocaleLowerCase(locale()) : status.toLowerCase() });
}

function actionButton(stepId: string, task: TaskDto, action: PageActionDto, primary: boolean): HTMLButtonElement {
  const button = textElement("button", action.name ?? "", primary ? "btn-primary" : "btn-secondary");
  button.type = "button";
  button.addEventListener("click", () =>
    void submit(button, async () => {
      const acted = await actOnTask(stepId, { actionId: action.actionId ?? "", values: collectValues() });
      if (inApp) tellApp({ type: "acted", instanceId: task.instanceId ?? "", stepId, status: acted.status ?? "" });
      else location.assign(processPage(task.instanceId));
    }),
  );
  return button;
}

// ---- Shared -----------------------------------------------------------------------------------

// The page's actions: its buttons on the web; inside the mobile app the app draws them in its own bar and says which
// one was tapped ("act" { id }: the button's place), and the same button runs.
let offered: HTMLButtonElement[] = [];
function offerActions(buttons: HTMLButtonElement[]): void {
  offered = buttons;
  element("actions").replaceChildren(...buttons);
  tellApp({ type: "actions", actions: buttons.map((button, index) => ({ id: String(index), name: button.textContent ?? "" })) });
}
onApp("act", (message) => offered[Number(message["id"])]?.click());

// The page (sections, grid) comes from the backend with only the fields this step shows; when the
// person cannot act, every field is shown read-only.
function renderPage(page: PageDto, fields: PageFieldDto[], canEdit: boolean): void {
  canEditPage = canEdit;
  // Keep the focus (and caret) on the field being worked on across a redraw.
  const active = document.activeElement instanceof HTMLInputElement ? document.activeElement : null;
  const focus = active?.name ?? null;
  const caret = active !== null && active.type === "text" ? active.selectionStart : null;

  const view = document.createElement("bpm-page");
  view.model = { page, fields, canEdit, api: pageApi, downloads, rowActions };
  element("fields").replaceChildren(view);
  element("no-fields").hidden = fields.length > 0;
  wirePage();

  const again = focus ? element("fields").querySelector<HTMLInputElement>(`input[name="${CSS.escape(focus)}"]`) : null;
  if (again !== null) {
    again.focus();
    if (caret !== null && again.type === "text") again.setSelectionRange(caret, caret);
  }
}

// A report's downloads (set when its page is opened; none for a process or a task).
let downloads: PageModel["downloads"];
// The buttons on the rows of its trees (set when a start page or a report is opened; none for a task).
let rowActions: PageModel["rowActions"];

// page.js's named commands, sent with the values typed so far.
const pageApi: PageApi = {
  command: (name, args) => (source ? source.call(name, args, collectValues()) : Promise.reject(new Error(t("task.noPage")))),
};

// The page's events, wired once: a changed value asks for a preview (only when the process code has
// page rules), a lookup field asks for its choices, a choice fills other fields.
let wired = false;
let previewTimer = 0;
function wirePage(): void {
  if (wired) return;
  wired = true;
  const fields = element("fields");
  fields.addEventListener("change", () => {
    if (!hasRules || !canEditPage || source === null) return;
    window.clearTimeout(previewTimer);
    previewTimer = window.setTimeout(() => void refresh(), 150);
  });
  fields.addEventListener("bpm-lookup", (event) => {
    const detail = (event as CustomEvent<LookupEventDetail>).detail;
    source
      ?.lookup(detail.fieldId, detail.query, collectValues())
      .then(detail.show)
      .catch((error: unknown) => showPageProblem(errorText(error)));
  });
  fields.addEventListener("bpm-fill", (event) => {
    const fills = (event as CustomEvent<{ fills: Record<string, unknown> }>).detail.fills;
    for (const control of fields.querySelectorAll<FormField>("bpm-field")) {
      if (control.editable && control.fieldId in fills) control.value = fills[control.fieldId];
    }
  });
}

async function refresh(): Promise<void> {
  try {
    const preview = await source!.preview(collectValues());
    showPageProblem(preview.pageProblem);
    renderPage(preview.page ?? {}, preview.fields ?? [], canEditPage);
  } catch (error) {
    showPageProblem(errorText(error));
  }
}

// The process code failed on this page (its own settings are used): the user is told, the page works.
function showPageProblem(message: string | null | undefined): void {
  const box = element("page-problem");
  box.textContent = message ?? "";
  box.hidden = !message;
}

/** The values of the editable fields, keyed by field GUID; read-only ones are not sent. */
function collectValues(): Record<string, unknown> {
  const values: Record<string, unknown> = {};
  for (const control of element("fields").querySelectorAll<FormField>("bpm-field")) {
    if (control.editable) {
      values[control.fieldId] = control.value;
    }
  }
  return values;
}

// One request at a time; the backend's message (English) is shown in the form.
async function submit(button: HTMLButtonElement, send: () => Promise<void>): Promise<void> {
  const buttons = element("actions").querySelectorAll("button");
  const errorBox = element("form-error");
  buttons.forEach((b) => (b.disabled = true));
  errorBox.hidden = true;
  tellApp({ type: "busy", busy: true });
  try {
    await send();
  } catch (error) {
    errorBox.textContent = errorText(error);
    errorBox.hidden = false;
    buttons.forEach((b) => (b.disabled = false));
    // The app shows it too (someone else did it: 409 - it leaves the page).
    tellApp({ type: "failed", message: errorText(error), conflict: error instanceof ApiError && error.status === 409 });
  }
  tellApp({ type: "busy", busy: false });
  button.blur();
}
