import { cancelProcess, getProcessMonitor, type MonitorFilter, type MonitorView } from "../api/processMonitor.js";
import type { MonitoredProcessDto, ProcessMonitorDto } from "../api/types.js";
import { element, errorText, hideError, showError, textElement } from "../dom.js";
import { t } from "../i18n.js";
import { MONITOR_VIEWS, type ProcessList } from "../components/process-list.js";
import type { StepDelegations } from "../components/step-delegations.js";

// Administration → Process monitor (Sally, 2026-10-04): where an administrator follows processes. The newest
// first, by status or by trouble (stuck: nobody can act on a step), as many as chosen, of one process
// and/or for a person; a row opens the process. Everything chosen lives in the address. Cancelling asks first.

const params = new URLSearchParams(location.search);
const filter: MonitorFilter = {
  view: MONITOR_VIEWS.find((v) => v === params.get("view")) ?? "All",
  take: Number(params.get("take")) || 0,
  processId: params.get("process") ?? "",
  person: params.get("person") ?? "",
};
const view = filter.view;
let shown: ProcessMonitorDto = {};

export async function renderProcessMonitor(): Promise<void> {
  wireCancel();
  wireSettings();
  await load(() => getProcessMonitor(filter));
}

// The page with another view or count; the process and person filters stay.
function address(v: MonitorView, take: number | null | undefined): string {
  const query = new URLSearchParams({ view: v, take: String(take ?? "") });
  if (shown.processId) query.set("process", shown.processId);
  if (shown.person) query.set("person", shown.person);
  return `process-monitor.html?${query.toString()}`;
}

// The filter form shows what is in use; Clear keeps the view and the count, drops the filters.
function renderFilters(): void {
  const process = element<HTMLSelectElement>("filter-process");
  process.replaceChildren(new Option(t("processMonitor.allProcesses"), ""), ...(shown.processOptions ?? []).map((p) => new Option(p.name ?? "", p.id ?? "")));
  process.value = shown.processId ?? "";
  element<HTMLInputElement>("filter-person").value = shown.person ?? "";
  element<HTMLInputElement>("filter-view").value = shown.view ?? view;
  element<HTMLInputElement>("filter-take").value = String(shown.take ?? "");
  const clear = element<HTMLButtonElement>("filter-clear");
  clear.disabled = !shown.processId && !shown.person;
  clear.onclick = () => location.assign(`process-monitor.html?view=${shown.view ?? view}&take=${shown.take ?? ""}`);
}

async function load(send: () => Promise<ProcessMonitorDto>): Promise<void> {
  hideError();
  try {
    shown = await send();
    render();
  } catch (error) {
    showError(error);
  }
}

function render(): void {
  renderFilters();
  element<ProcessList>("list").show(shown, {
    address,
    // A running process's settings: who can act on its waiting steps, and cancelling it.
    actions: (process) => {
      if (process.status !== "Running") return [];
      const settings = textElement("button", t("common.settings"), "btn-secondary");
      settings.type = "button";
      settings.addEventListener("click", () => openSettings(process));
      return [settings];
    },
  });
}

// ---- A process's settings ----------------------------------------------------------------------
// Who can act on each waiting step (giving it to someone at the moment), and cancelling the process.

let settingsOf: MonitoredProcessDto | null = null;
let settingsChanged = false;

function openSettings(process: MonitoredProcessDto): void {
  settingsOf = process;
  settingsChanged = false;
  // "Process No. 1": the number names the process (1, 2, 3 … as they start); it is not a count.
  const no = t("processMonitor.processNo", { number: process.requestNumber ?? "" });
  element("settings-title").textContent = `${no} · ${process.processName ?? ""}`;
  element("danger-text").textContent = t("processMonitor.endsNow", { process: no });
  element("settings-cancel-process").textContent = t("processMonitor.cancelThis");
  element("settings-steps").replaceChildren(...(process.waiting ?? []).map((w) => {
    const people = document.createElement("bpm-step-delegations");
    people.setAttribute("show-name", "");
    people.className = "settings-step";
    void people.load(w.stepId ?? "");
    return people;
  }));
  element<HTMLDialogElement>("settings-dialog").showModal();
}

function wireSettings(): void {
  const dialog = element<HTMLDialogElement>("settings-dialog");
  for (const close of dialog.querySelectorAll("[data-close]")) close.addEventListener("click", () => dialog.close());
  dialog.addEventListener("delegations-changed", () => (settingsChanged = true));
  // The list shows who can act; after a change it is read again.
  dialog.addEventListener("close", () => {
    if (settingsChanged) void load(() => getProcessMonitor({ ...filter, take: shown.take ?? filter.take }));
  });
  element("settings-cancel-process").addEventListener("click", () => {
    if (settingsOf === null) return;
    dialog.close();
    askCancel(settingsOf);
  });
}

// ---- Cancelling ----------------------------------------------------------------------------

let cancelling: MonitoredProcessDto | null = null;

function askCancel(process: MonitoredProcessDto): void {
  cancelling = process;
  const dialog = element<HTMLDialogElement>("cancel-dialog");
  dialog.querySelector("[data-text]")!.textContent = t("processMonitor.endsNow", {
    process: `${t("processMonitor.processNo", { number: process.requestNumber ?? "" })} · ${process.processName ?? ""}`,
  });
  dialog.querySelector<HTMLElement>("[data-error]")!.hidden = true;
  dialog.showModal();
}

function wireCancel(): void {
  const dialog = element<HTMLDialogElement>("cancel-dialog");
  const form = dialog.querySelector("form")!;
  dialog.querySelector("[data-close]")?.addEventListener("click", () => dialog.close());
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (cancelling === null) return;
    try {
      shown = await cancelProcess(cancelling.instanceId ?? "", { ...filter, take: shown.take ?? filter.take });
      render();
      dialog.close();
    } catch (error) {
      const box = dialog.querySelector<HTMLElement>("[data-error]")!;
      box.textContent = errorText(error);
      box.hidden = false;
    }
  });
}
