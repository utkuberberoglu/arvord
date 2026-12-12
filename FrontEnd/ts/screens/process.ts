import { getProcessPage } from "../api/processes.js";
import type { MonitorView } from "../api/processMonitor.js";
import type { ProcessPageDto } from "../api/types.js";
import { processKey } from "../components/app-sidebar.js";
import { MONITOR_VIEWS, type ProcessList } from "../components/process-list.js";
import { element, showError } from "../dom.js";
import { t } from "../i18n.js";

// A process's own page (user decision 2026-10-04: a process is a page, listed in the menu's Processes group).
// Start a new one (who may: its start step's list), and the processes of it the caller sees - the ones they or
// the people under them in the management chain started or took part in (administrators: all). Its design is
// reached from the menu's Design. The list is the Process monitor's (<bpm-process-list>). Everything chosen lives
// in the address.

const params = new URLSearchParams(location.search);
const processId = params.get("id") ?? "";
const query = {
  view: MONITOR_VIEWS.find((v) => v === params.get("view")) ?? "All",
  take: Number(params.get("take")) || 0,
  person: params.get("person") ?? "",
};
let shown: ProcessPageDto = {};

export async function renderProcess(): Promise<void> {
  if (!processId) {
    showError(new Error(t("process.noneGiven")));
    return;
  }
  document.querySelector("bpm-sidebar")?.setAttribute("active", processKey(processId));
  try {
    shown = await getProcessPage(processId, query);
    render();
  } catch (error) {
    showError(error);
  }
}

// The page with another view or count; the person filter stays.
function address(view: MonitorView, take: number | null | undefined): string {
  const q = new URLSearchParams({ id: processId, view, take: String(take ?? "") });
  if (shown.list?.person) q.set("person", shown.list.person);
  return `process.html?${q.toString()}`;
}

function render(): void {
  const name = shown.name ?? "";
  document.title = `Arvord · ${name}`;
  element("title").textContent = name;

  const start = element<HTMLAnchorElement>("start-link");
  start.hidden = !shown.canStart;
  start.href = `task.html?template=${encodeURIComponent(processId)}`;

  const list = shown.list ?? {};
  element<HTMLInputElement>("filter-id").value = processId;
  element<HTMLInputElement>("filter-person").value = list.person ?? "";
  element<HTMLInputElement>("filter-view").value = list.view ?? "All";
  element<HTMLInputElement>("filter-take").value = String(list.take ?? "");
  const clear = element<HTMLButtonElement>("filter-clear");
  clear.disabled = !list.person;
  clear.onclick = () => location.assign(`process.html?id=${encodeURIComponent(processId)}&view=${list.view ?? "All"}&take=${list.take ?? ""}`);

  element<ProcessList>("list").show(list, { address });
}
