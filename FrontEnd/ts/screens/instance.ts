import { getInstanceFlow, getRequestFlow } from "../api/instances.js";
import type { FlowHistoryDto, FlowNodeDto, InstanceFlowDto } from "../api/types.js";
import { assigneeLabel, type FlowDiagram } from "../components/flow-diagram.js";
import { processKey } from "../components/app-sidebar.js";
import type { ProcessId } from "../components/process-id.js";
import type { ProcessFamily } from "../components/process-family.js";
import { wireZoomButtons, type ZoomView } from "../components/zoom-view.js";
import {
  cell, cloneRow, element, formatDate, listMoment, openRowLink, pageLink, showError, textElement, timerChip,
} from "../dom.js";
import { t } from "../i18n.js";

// "View flow" of a process (opening a process shows its page, task.html; user decision 2026-11-15): header, family, the
// whole flow fitted in sight, the step history - every time the process was at a step, the done ones in the order they
// were done, the waiting ones last (the backend's InstanceFlowDto.History). Each row opens its step's page (a closed one
// shows read-only); a step the viewer can act on now also says "Open task" (the backend decides: FlowNodeDto.CanAct).
// Everything comes from a single backend call.

export async function renderInstance(): Promise<void> {
  // instance.html?id=<guid> (links) or instance.html?no=<request number> (typed).
  const query = new URLSearchParams(location.search);
  const instanceId = query.get("id");
  const requestNumber = query.get("no");
  if (!instanceId && !requestNumber) {
    showError(new Error(t("instance.noId")));
    return;
  }

  try {
    const flow = instanceId ? await getInstanceFlow(instanceId) : await getRequestFlow(requestNumber!);
    renderHeader(flow);
    // The menu marks the process this is a run of.
    document.querySelector("bpm-sidebar")?.setAttribute("active", processKey(flow.templateId ?? ""));
    // Its parents and its sub-processes, when it has any (the backend's list; a row opens what the viewer may open).
    element("family-card").hidden = !element<ProcessFamily>("family").show(flow.family,
      { requestNumber: flow.requestNumber, name: flow.workflowName, status: flow.status });
    const view = element<ZoomView>("flow-view");
    wireZoomButtons(view, element("flow-zoom"), element("flow-zoom-level"));
    element<FlowDiagram>("flow").data = flow;
    requestAnimationFrame(() => view.fit());
    renderHistory(flow.history ?? [], flow.nodes ?? [], flow);
  } catch (error) {
    showError(error);
  }
}

function renderHeader(flow: InstanceFlowDto): void {
  document.title = `Arvord · ${flow.workflowName ?? t("common.process")}`;
  element("title").textContent = flow.workflowName ?? "";
  element<ProcessId>("process-id").show(flow.requestNumber);
  element("status").setAttribute("status", flow.status ?? "");
  element("initiator").textContent = flow.initiatorName ?? "—";
  element("started").textContent = formatDate(flow.startedAt);
  // The ticket it was started from (only for someone who can see that ticket's project).
  element("ticket-meta").hidden = !flow.ticket;
  if (flow.ticket) element("ticket").replaceChildren(pageLink(`ticket.html?key=${encodeURIComponent(flow.ticket.key ?? "")}`, `${flow.ticket.key ?? ""} ${flow.ticket.title ?? ""}`));
  const current = element("current-step");
  current.textContent = flow.currentStepName
    ?? (flow.completedAt ? t("instance.finished", { moment: formatDate(flow.completedAt) }) : "—");
  for (const node of (flow.nodes ?? []).filter((n) => n.canAct)) {
    current.append(" · ", taskLink(node));
  }
}

// The task page of a step the viewer can act on.
function taskLink(node: FlowNodeDto): HTMLAnchorElement {
  return pageLink(`task.html?step=${encodeURIComponent(node.stepId ?? "")}`, t("instance.openTaskNamed", { name: node.name ?? "" }));
}

// The step history (owner 2026-12-02: "The list must be in COLUMNS"; Sally): the product's table, one line a visit and only
// the columns that say something - Step · Action · By · Timer (only when a row has a timer) · When. A click anywhere on a
// row opens the step's page (open to act on it, closed read only); the step's name is the link the keyboard reaches.
// - done: the action taken (a start passed by itself: "Started"), who took it - a person, the Timer, a schedule, the
//   sub-processes -, when it was done; no "Completed" pill, the action says it;
// - waiting: the Pending pill and "Open task" when the viewer can act, "Waiting for <who can act now>" (delegates for whom,
//   else the design's targets), since when it opened; nobody can act: "Nobody can act" and, on a second line in red, why -
//   the only row that takes two lines;
// - stopped (the process ended before anyone acted): the Stopped pill, why, when the process ended.
// When writes the day and the time on every row (owner, 2026-12-02: a row with only a time read as a missing date).
// Who it is assigned to, a waiting row's whole "Waiting for" list, when it opened and was done and what it waits for
// (sub-processes): on hover (the row's title; a name or list cut with "…" shows whole there too) and, with "Show details",
// on a quiet line under every row - a phone has no hover.
// rows: the backend's history, in its order; nodes: the design's steps - who a waiting row waits for, its timer;
// flow: the process (why a step stopped, when it ended); detailed: the details lines shown.
function renderHistory(rows: FlowHistoryDto[], nodes: FlowNodeDto[], flow: InstanceFlowDto, detailed = false): void {
  const nodeOf = new Map(nodes.map((n) => [n.templateStepId, n]));
  // The node speaks for the row it is about now (the open one, or the latest): who can act, its timer, "Open task".
  const currentOf = (visit: FlowHistoryDto) => {
    const node = nodeOf.get(visit.templateStepId);
    return node?.stepId === visit.stepId ? node : undefined;
  };
  const timerOf = (visit: FlowHistoryDto) => {
    const current = visit.state === "Pending" ? currentOf(visit) : undefined;
    return current ? timerChip(current) : null;
  };
  const timed = rows.some((visit) => timerOf(visit) !== null); // no Timer column of empty cells

  const body = element<HTMLTableSectionElement>("history-body");
  body.onclick = openVisit;
  body.replaceChildren(...rows.flatMap((visit) => {
    const node = nodeOf.get(visit.templateStepId);
    const current = currentOf(visit);
    const href = `task.html?step=${encodeURIComponent(visit.stepId ?? "")}`;
    const row = cloneRow("history-row");
    const action = cell(row, "action");
    let by: string;
    let why: string | null = null;
    let waitingFor: string | null = null; // who can act now, whole in the details too: a phone has no hover
    let moment = visit.actedAt ?? visit.openedAt ?? null;
    let since = false;
    if (visit.state === "Pending") {
      action.append(statusPill(visit.state));
      if (current?.canAct) action.append(" ", pageLink(href, t("instance.openTask")));
      const now = (current?.approvers ?? []).map((a) =>
        a.onBehalfOf ? t("instance.forWhom", { name: a.name ?? "", other: a.onBehalfOf })
        : a.delegated ? t("instance.delegatedName", { name: a.name ?? "" }) : a.name ?? "");
      const targets = node ? assigneeLabel(node) : null;
      waitingFor = now.length > 0 ? t("instance.waitingFor", { who: now.join(", ") }) : null;
      why = now.length === 0 ? current?.approverProblem ?? null : null;
      by = waitingFor ?? (why ? t("instance.nobodyCanAct") : targets ? t("instance.waitingFor", { who: targets }) : "—");
      since = true;
    } else if (visit.state === "Stopped") {
      action.append(statusPill(visit.state));
      by = flow.status === "Cancelled" ? t("instance.wasCancelled") : t("instance.endedFirst");
      moment = flow.completedAt ?? moment;
    } else {
      action.textContent = visit.actionName ?? (visit.stepType === "Start" ? t("instance.startedAction") : "—");
      by = visit.actedByName ?? "—";
    }

    const details = detailsOf(visit, node, waitingFor);
    const whole = (text: string) => `${text}\n${details}`; // a cut text's hover: itself whole, then the details
    row.title = details;
    const step = pageLink(href, visit.name);
    step.title = whole(visit.name ?? "");
    cell(row, "step").append(step);
    const who = textElement("span", by, "history-by-text");
    who.title = whole(by);
    cell(row, "by").append(who, ...(why ? [textElement("span", why, "history-note is-error")] : []));
    const timer = timerOf(visit);
    if (timer) timer.title = whole(timer.textContent ?? "");
    if (!timed) cell(row, "timer").remove();
    else if (timer) cell(row, "timer").append(timer);
    cell(row, "when").textContent = since ? t("home.since", { moment: listMoment(moment) }) : listMoment(moment);
    if (!detailed) return [row];

    const more = cloneRow("history-more");
    cell<HTMLTableCellElement>(more, "details").colSpan = row.cells.length;
    more.querySelector(".history-note")!.textContent = details;
    return [row, more];
  }));

  element("history-timer-head").hidden = !timed;
  const toggle = element<HTMLButtonElement>("history-details");
  toggle.hidden = rows.length === 0;
  toggle.textContent = detailed ? t("instance.hideDetails") : t("instance.showDetails");
  toggle.setAttribute("aria-expanded", String(detailed));
  toggle.onclick = () => renderHistory(rows, nodes, flow, !detailed);
  element("history-table").hidden = rows.length === 0;
  element("history-empty").hidden = rows.length !== 0;
}

// A click on a row opens its step (openRowLink); on a details line, the step of the row above it.
function openVisit(event: MouseEvent): void {
  const more = event.target instanceof Element ? event.target.closest(".history-more") : null;
  const link = more?.previousElementSibling?.querySelector("a");
  if (link) link.click();
  else openRowLink(event);
}

// A row's details: who the step is assigned to (the design's targets), a waiting one's "Waiting for" list whole (By may cut
// it), when it opened and was done, what a waiting one waits for (its sub-processes).
function detailsOf(visit: FlowHistoryDto, node: FlowNodeDto | undefined, waitingFor: string | null): string {
  const targets = node ? assigneeLabel(node) : null;
  return [
    targets ? t("instance.assignedTo", { who: targets }) : null,
    waitingFor,
    t("home.opened", { moment: formatDate(visit.openedAt) }),
    visit.actedAt ? t("instance.doneAt", { moment: formatDate(visit.actedAt) }) : null,
    visit.waitsFor,
  ].filter(Boolean).join(" · ");
}

function statusPill(status: string): HTMLElement {
  const pill = document.createElement("bpm-status");
  pill.setAttribute("status", status);
  return pill;
}
