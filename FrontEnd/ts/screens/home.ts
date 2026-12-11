import { getDashboard } from "../api/dashboard.js";
import { getMe } from "../api/me.js";
import type { DashboardDelegationDto, DashboardDto, MyInstanceDto, MyTicketDto, PendingStepDto, WatchedStepDto } from "../api/types.js";
import {
  avatar, element, formatDate, formatDay, hideError, lineDrawing, listFacts as facts, listRow, pageLink, priorityChip, showError,
  textElement, timerChip, timerPhrase,
} from "../dom.js";
import { getCurrentUserId } from "../session.js";
import { locale, t, tParts } from "../i18n.js";

// The home screen only renders what the backend returns; it computes nothing itself. Its look (Sally, 2026-11-15): the
// delegations running now as one strip, the numbers as shortcuts, your work on the left and what you only follow on the
// right; the lists are rows that open their page (css/home.css).

export async function renderHome(): Promise<void> {
  element("start-process").addEventListener("click", () => void openStartDialog());
  element("start-dialog").querySelector("[data-close]")?.addEventListener("click", () => element<HTMLDialogElement>("start-dialog").close());

  await loadDashboard(getCurrentUserId() ?? "");
}

async function loadDashboard(userId: string): Promise<void> {
  hideError();
  try {
    const dashboard = await getDashboard(userId);
    renderStats(dashboard);
    renderPendingSteps(dashboard.pendingSteps ?? []);
    renderWatching(dashboard.watching ?? []);
    renderMyInstances(dashboard.myInstances ?? []);
    renderMyTickets(dashboard.myTickets ?? [], dashboard.myTicketCount ?? 0);
    renderDelegations(dashboard.delegations ?? []);
    const aside = element("home-aside");
    aside.hidden = element("watching").hidden && element("my-tickets").hidden;
    element("home-grid").classList.toggle("is-single", aside.hidden);
  } catch (error) {
    showError(error);
  }
}

// Two arrows passing each other: tasks handed from one person to another.
const DELEGATION_ICON = "M4 8h13 M13 4l4 4-4 4 M20 16H7 M11 12l-4 4 4 4";

// "Ali Yilmaz can act on your tasks until Fri 12 Oct." / "You act for Ayse Kaya until Fri 12 Oct: her tasks are in Waiting
// for me." - what it means for you, not only who; the last day (the end is exclusive).
function renderDelegations(delegations: DashboardDelegationDto[]): void {
  const until = (value: string | null | undefined): string =>
    value ? new Intl.DateTimeFormat(locale(), { weekday: "short", day: "numeric", month: "short" }).format(new Date(new Date(value).getTime() - 1)) : "";
  element("delegation-list").replaceChildren(...delegations.map((d) => {
    const item = document.createElement("li");
    const name = textElement("strong", d.name ?? "");
    const day = textElement("strong", until(d.until));
    const text = document.createElement("span");
    if (d.actsForMe) text.append(...tParts("home.actsForMe", { name, day }));
    else text.append(...tParts("home.iActFor", { name, day }));
    item.append(lineDrawing(DELEGATION_ICON, "home-delegation-icon"), text);
    return item;
  }));
  element("delegations").hidden = delegations.length === 0;
}

// Home's lists are rows (dom.ts → listRow, components.css "List rows"): the whole row opens its page; what it is on the
// first line, the facts on the lines under it, at its end a waiting task's timer or a process's status.

// "Process · Step", the process in bold.
function processAndStep(workflow: string | null | undefined, step: string | null | undefined): (Node | string)[] {
  return [textElement("strong", workflow ?? ""), step ? ` · ${step}` : ""];
}

function renderStats(dashboard: DashboardDto): void {
  element("stat-pending").textContent = String(dashboard.pendingCount ?? 0);
  element("stat-running").textContent = String(dashboard.runningCount ?? 0);
  element("stat-completed").textContent = String(dashboard.completedThisMonthCount ?? 0);
}

// A task waiting for me opens its task page, where I can act on it: who started it (their picture), the process and the
// step, its number and since when, its timer.
function renderPendingSteps(steps: PendingStepDto[]): void {
  element("pending-list").replaceChildren(...steps.map((step) => listRow(
    `task.html?step=${encodeURIComponent(step.stepId ?? "")}`,
    avatar(step.initiatorName, step.initiatorId),
    processAndStep(step.workflowName, step.stepName),
    [facts(t("common.number", { number: step.requestNumber ?? "" }), step.initiatorName ? t("home.startedBy", { name: step.initiatorName }) : null,
      t("home.opened", { moment: formatDate(step.createdAt) }))],
    timerChip(step),
  )));
  element("pending-list").hidden = steps.length === 0;
  element("pending-empty").hidden = steps.length > 0;
}

// Steps I watch while they wait: who they wait on (or, in red, why nobody can act), since when, the timer. A row opens the
// step's page - read only: I follow it, I do not act on it.
function renderWatching(steps: WatchedStepDto[]): void {
  element("watching").hidden = steps.length === 0;
  element("watching-list").replaceChildren(...steps.map((step) => {
    const waiting = step.problem
      ? textElement("span", step.problem, "list-row-meta is-overdue")
      : facts((step.waitingOn ?? []).length > 0 ? t("home.waitingOn", { people: (step.waitingOn ?? []).join(", ") }) : null);
    const lines = [waiting, facts(t("common.number", { number: step.requestNumber ?? "" }), t("home.since", { moment: formatDate(step.createdAt) }))];
    const timer = timerPhrase(step);
    if (timer) lines.push(textElement("span", timer, step.timerProblem ? "list-row-meta is-overdue" : "list-row-meta"));
    return listRow(`task.html?step=${encodeURIComponent(step.stepId ?? "")}`, null, processAndStep(step.workflowName, step.stepName), lines, null);
  }));
}

// The processes I started (the backend's order: waiting for me, running, ended): the process and the step it is at, its
// number and when it started (and ended), its status at the end; a row opens the process's page (its flow is "View flow").
function renderMyInstances(instances: MyInstanceDto[]): void {
  element("instances-list").replaceChildren(...instances.map((instance) => {
    const status = document.createElement("bpm-status");
    status.setAttribute("status", instance.status ?? "");
    return listRow(`task.html?process=${encodeURIComponent(instance.instanceId ?? "")}`, null,
      processAndStep(instance.workflowName, instance.currentStepName),
      [facts(t("common.number", { number: instance.requestNumber ?? "" }), t("home.started", { moment: formatDate(instance.startedAt) }),
        instance.completedAt ? t("home.ended", { moment: formatDate(instance.completedAt) }) : null)],
      status);
  }));
  element("instances-list").hidden = instances.length === 0;
  element("instances-empty").hidden = instances.length > 0;
}

// The unfinished tickets given to the caller (the backend's first ones and how many there are in all): its kind, key and
// title; its project, status, priority and due day under them.
function renderMyTickets(tickets: MyTicketDto[], count: number): void {
  element("my-tickets").hidden = count === 0;
  element("my-tickets-count").textContent = count > tickets.length
    ? t("home.shownOf", { shown: tickets.length, count })
    : t("home.open", { count });
  element("my-tickets-list").replaceChildren(...tickets.map((ticket) => {
    const type = textElement("span", "", "ticket-type");
    type.dataset["kind"] = ticket.kind ?? "";
    type.setAttribute("aria-hidden", "true");
    const status = textElement("span", ticket.status ?? "", "ticket-status");
    status.dataset["category"] = ticket.category ?? "";
    const line = facts(ticket.projectName);
    line.append(status);
    if (ticket.priority) line.append(priorityChip(ticket.priority, ticket.priorityLevel));
    if (ticket.dueDate) line.append(textElement("span", t("home.due", { day: formatDay(ticket.dueDate) })));
    return listRow(`ticket.html?key=${encodeURIComponent(ticket.key ?? "")}`, null,
      [type, " ", textElement("strong", ticket.key ?? ""), ` ${ticket.title ?? ""}`], [line], null);
  }));
}


// The list comes from the backend (permission and process availability are decided there).

// The processes the caller may start: the same list the menu's Processes group comes from (GET api/Me; who may
// start is the process's start step list, decided by the backend), the ones it marks startable.
async function openStartDialog(): Promise<void> {
  const dialog = element<HTMLDialogElement>("start-dialog");
  try {
    const processes = ((await getMe()).processes ?? []).filter((p) => p.canStart);
    element("startable-list").replaceChildren(
      ...processes.map((process) => {
        const item = document.createElement("li");
        item.append(pageLink(`task.html?template=${encodeURIComponent(process.id ?? "")}`, process.name));
        return item;
      }),
    );
    element("startable-empty").hidden = processes.length > 0;
    dialog.showModal();
  } catch (error) {
    showError(error);
  }
}
