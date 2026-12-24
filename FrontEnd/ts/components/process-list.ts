import type { MonitorView } from "../api/processMonitor.js";
import type { MonitoredProcessDto, MonitoredStepDto, ProcessMonitorDto } from "../api/types.js";
import { formatDate, openRowLink, requestNo, textElement, timerPhrase } from "../dom.js";
import { locale, t, tParts, type TextKey } from "../i18n.js";

// <bpm-process-list> - a list of processes, newest first (Sally, 2026-10-04): by status (a segmented switch),
// the running ones that need attention (stuck: chip quiet at 0), how many to show, and the table -
// number, process and version, status, who started it and when, what it waits on and who can act (or, in red,
// why nobody can). A row opens the process. Process monitor and a process's own page show the same list; the
// page says where a view or a count leads (address) and what a row offers (actions).

interface ViewOf {
  key: MonitorView;
  label: TextKey;
  count: (d: ProcessMonitorDto) => number | undefined;
  empty: TextKey;
}

const STATUSES: readonly ViewOf[] = [
  { key: "All", label: "processList.all", count: (d) => d.allCount, empty: "processList.noneStarted" },
  { key: "Running", label: "status.running", count: (d) => d.runningCount, empty: "processList.noneRunning" },
  { key: "Completed", label: "status.completed", count: (d) => d.completedCount, empty: "processList.noneCompleted" },
  { key: "Cancelled", label: "status.cancelled", count: (d) => d.cancelledCount, empty: "processList.noneCancelled" },
];

const TROUBLES: readonly (ViewOf & { tone: string })[] = [
  { key: "Stuck", label: "processList.stuck", tone: "stuck", count: (d) => d.stuckCount, empty: "processList.noneStuck" },
];

export const MONITOR_VIEWS: readonly MonitorView[] = [...STATUSES, ...TROUBLES].map((v) => v.key);

export interface ProcessListOptions {
  /** Where a view or a count leads (the page keeps its own filters in it). */
  address: (view: MonitorView, take: number | null | undefined) => string;
  /** What a row offers on its right (e.g. Settings); nothing when absent. */
  actions?: (process: MonitoredProcessDto) => HTMLElement[];
}

const numberFormat = new Intl.NumberFormat(locale());

export class ProcessList extends HTMLElement {
  show(data: ProcessMonitorDto, options: ProcessListOptions): void {
    const view = (data.view ?? "All") as MonitorView;
    const link = (v: ViewOf, className: string): HTMLAnchorElement => {
      const a = document.createElement("a");
      a.href = options.address(v.key, data.take);
      a.className = className;
      a.append(t(v.label), " ", textElement("span", numberFormat.format(v.count(data) ?? 0), "monitor-count-badge"));
      if (v.key === view) {
        a.classList.add("is-active");
        a.setAttribute("aria-current", "page");
      }
      return a;
    };

    // Which processes: by status (left), the ones that need attention, how many (right).
    const toolbar = document.createElement("div");
    toolbar.className = "monitor-toolbar";
    const statuses = document.createElement("nav");
    statuses.className = "design-tabs";
    statuses.setAttribute("aria-label", t("processList.byStatus"));
    statuses.append(...STATUSES.map((v) => link(v, "")));
    const attention = document.createElement("div");
    attention.className = "monitor-attention";
    attention.setAttribute("role", "group");
    attention.setAttribute("aria-label", t("processList.needsAttention"));
    const chips = document.createElement("span");
    chips.append(...TROUBLES.map((v) => link(v, `monitor-chip is-${v.tone}${(v.count(data) ?? 0) > 0 ? " has-some" : ""}`)));
    attention.append(textElement("span", t("processList.needsAttention"), "monitor-attention-label"), chips);
    const take = document.createElement("select");
    take.setAttribute("aria-label", t("processList.howMany"));
    take.append(...(data.takeOptions ?? []).map((n) => new Option(numberFormat.format(n), String(n))));
    take.value = String(data.take ?? "");
    take.addEventListener("change", () => location.assign(options.address(view, Number(take.value))));
    const takeLabel = document.createElement("label");
    takeLabel.className = "monitor-take";
    // "Show [100] latest": the words on either side of the select, as their own text.
    takeLabel.append(...tParts("processList.showLatest", { count: take }).map((p) => (typeof p === "string" ? p.trim() : p)).filter((p) => p !== ""));
    toolbar.append(statuses, attention, takeLabel);

    const processes = data.processes ?? [];
    const count = textElement("p", processes.length === 0 ? ""
      : t("processList.showing", { shown: numberFormat.format(processes.length), total: numberFormat.format(data.total ?? processes.length) }), "form-text monitor-count");
    count.setAttribute("role", "status");

    const card = document.createElement("section");
    card.className = "card";
    if (processes.length === 0) {
      const empty = [...STATUSES, ...TROUBLES].find((v) => v.key === view)?.empty;
      card.append(textElement("p", empty ? t(empty) : t("processList.nothingHere"), "empty"));
    } else {
      const table = document.createElement("table");
      table.className = "table";
      const head = document.createElement("thead");
      const headRow = document.createElement("tr");
      const columns: readonly (readonly [string, string])[] = [[t("processList.no"), "num"], [t("common.process"), ""], [t("common.status"), ""],
        [t("pages.started"), ""], [t("processList.waitingOn"), ""], ["", ""]];
      for (const [text, className] of columns) {
        const th = textElement("th", text);
        if (className) th.className = className;
        headRow.append(th);
      }
      head.append(headRow);
      const body = document.createElement("tbody");
      body.addEventListener("click", openRowLink);
      body.append(...processes.map((p) => this.#row(p, options)));
      table.append(head, body);
      card.append(table);
    }
    this.replaceChildren(toolbar, count, card);
  }

  #row(process: MonitoredProcessDto, options: ProcessListOptions): HTMLTableRowElement {
    const tr = document.createElement("tr");
    // A stripe on the left for trouble: red when stuck.
    if (process.isStuck) tr.classList.add("is-stuck");
    const td = (): HTMLTableCellElement => document.createElement("td");

    const number = td();
    number.className = "num";
    const link = document.createElement("a");
    link.href = `task.html?no=${process.requestNumber ?? ""}`; // its page; its flow is "View flow" (2026-11-15)
    link.textContent = requestNo(process.requestNumber);
    link.className = "monitor-number";
    number.append(link);

    const name = td();
    name.append(textElement("span", process.processName ?? ""));
    if (process.version) name.append(" ", textElement("span", process.version, "version-chip"));

    const status = td();
    const badge = document.createElement("bpm-status");
    badge.setAttribute("status", process.status ?? "");
    status.append(badge);

    const started = td();
    started.append(textElement("span", process.startedBy ?? ""), textElement("span", formatDate(process.startedAt), "admin-muted"));

    const waiting = td();
    if (process.status === "Running") waiting.append(...(process.waiting ?? []).map(step));
    else waiting.append(textElement("span", t("processList.finished", { moment: formatDate(process.completedAt) }), "admin-muted"));

    const actions = td();
    for (const action of options.actions?.(process) ?? []) {
      action.addEventListener("click", (event) => event.stopPropagation()); // the row itself opens the process
      actions.append(action);
    }
    tr.append(number, name, status, started, waiting, actions);
    return tr;
  }
}

// One step it waits on: its name and since when, its timer, then who can act - or, in red, why nobody can.
function step(w: MonitoredStepDto): HTMLElement {
  const box = document.createElement("div");
  box.className = "admin-waiting";
  box.append(
    textElement("strong", w.stepName ?? ""),
    textElement("span", t("processList.since", { moment: formatDate(w.since) }), "admin-muted"),
    w.problem ? textElement("p", w.problem, "monitor-problem") : textElement("p", (w.people ?? []).join(", "), "admin-people"),
  );
  const timer = timerPhrase(w);
  if (timer) box.insertBefore(textElement("span", timer, `admin-muted${w.timerProblem ? " is-overdue" : ""}`), box.lastChild);
  return box;
}

customElements.define("bpm-process-list", ProcessList);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-process-list": ProcessList;
  }
}
