import {
  downloadTimeReport, getComponentReport, getFlowReport, getPerformanceReport, getSprintReports, getTimeReport, getVersionReport,
  type WorkReportPeriod,
} from "../api/projects.js";
import type {
  ComponentReportDto, FlowReportDto, PerformanceReportDto, ProjectHeaderDto, ReportTicketDto, SprintBurndownDto, SprintReportDto,
  SprintVelocityDto, TimeReportDto, VersionReportDto,
} from "../api/types.js";
import type { ProjectTabs } from "../components/project-tabs.js";
import type { TicketCreate } from "../components/ticket-create.js";
import { durationText, element, errorText, formatDay, hideError, showError, textElement } from "../dom.js";
import { locale, t, type TextKey } from "../i18n.js";
import { followProject } from "../live.js";

// A project's reports (reports.html?project=ERP&report=<kind>). The sprint's (2026-11-06; &sprint=<id>): a sprint's burndown
// - its story points still open at the end of each day, a step line, against a straight guide from its start to 0 on its end
// day - and the velocity of the last closed sprints, committed and completed side by side; a project without Sprints or
// Estimation gets the backend's reason. The work reports (2026-12-10, README "To do" 6 C-F): a version's page (&version=:
// its tickets, what it shipped, its burndown), the components, the time logged (&group= &person=; downloaded as a file), each
// person's work and the flow (created against resolved, the cumulative flow, the cycle time) over a period (&from= &to=,
// UTC days; none: the last 30 days). The numbers are the backend's (SprintReportService, ProjectReportsService - from the
// tickets' history); the page only draws them as our own SVG (a viewBox, the card's width) and lists the same numbers.

const query = new URLSearchParams(location.search);
const code = query.get("project") ?? "";
const KINDS = ["sprint", "version", "components", "time", "performance", "flow"] as const;
type Kind = (typeof KINDS)[number];
let kind: Kind = (KINDS as readonly string[]).includes(query.get("report") ?? "") ? query.get("report") as Kind : "sprint";
let shown: SprintReportDto = {};
let project: ProjectHeaderDto | undefined;

// The charts' drawing (the viewBox; the SVG takes the card's width): the room for the axes' words on the left and below.
const SVG = "http://www.w3.org/2000/svg";
const W = 420;
const H = 220;
const LEFT = 36;
const RIGHT = 12;
const TOP = 12;
const BOTTOM = 28;
const DAY = 86_400_000;
// Numbers and days in the screens' language (made when drawn: the language's file is loaded by then).
const number = { format: (value: number): string => new Intl.NumberFormat(locale(), { maximumFractionDigits: 1 }).format(value) };
const shortDay = { format: (day: Date): string => new Intl.DateTimeFormat(locale(), { day: "numeric", month: "short", timeZone: "UTC" }).format(day) };

export async function renderReports(): Promise<void> {
  element("project-tabs").addEventListener("create-ticket", () => void element<TicketCreate>("ticket-create").open(code));
  const kindPick = element<HTMLSelectElement>("reports-kind");
  kindPick.value = kind;
  kindPick.addEventListener("change", () => {
    kind = kindPick.value as Kind;
    setParams({ report: kind });
  });
  const pick = (id: string, name: string): void =>
    element<HTMLInputElement | HTMLSelectElement>(id).addEventListener("change", (event) => setParams({ [name]: (event.target as HTMLInputElement).value }));
  pick("reports-sprint", "sprint");
  pick("reports-version", "version");
  pick("reports-from", "from");
  pick("reports-to", "to");
  pick("reports-group", "group");
  pick("reports-person", "person");
  await load();
  // Someone's change on the project's tickets changes the numbers: they are read again.
  followProject(() => project?.id, load, () => false);
}

// The address keeps what is chosen (a report can be sent as a link); the report is read again.
function setParams(values: Record<string, string>): void {
  const params = new URLSearchParams(location.search);
  for (const [name, value] of Object.entries(values)) {
    if (value) params.set(name, value);
    else params.delete(name);
  }
  history.replaceState(null, "", `${location.pathname}?${params.toString()}`);
  void load();
}

function param(name: string): string {
  return new URLSearchParams(location.search).get(name) ?? "";
}

function period(): WorkReportPeriod {
  return { from: param("from"), to: param("to"), group: param("group"), person: param("person") };
}

async function load(): Promise<void> {
  // The controls the report chosen takes.
  const uses = (id: string, kinds: readonly Kind[]): void => void (element(id).hidden = !kinds.includes(kind));
  uses("reports-sprint-pick", ["sprint"]);
  uses("reports-version-pick", ["version"]);
  uses("reports-from-pick", ["time", "performance", "flow"]);
  uses("reports-to-pick", ["time", "performance", "flow"]);
  uses("reports-group-pick", ["time"]);
  uses("reports-person-pick", ["time"]);
  uses("reports-downloads", ["time"]);
  element("reports").hidden = kind !== "sprint";
  element("report-other").hidden = kind === "sprint";
  element("reports-empty").hidden = true;
  hideError();
  try {
    if (kind === "sprint") {
      try {
        shown = await getSprintReports(code, param("sprint"));
      } catch (error) {
        // No Sprints or Estimation (or the project cannot be seen): the backend's reason - the other reports stay a choice away.
        element("reports").hidden = true;
        element("reports-sprint-pick").hidden = true;
        element("reports-empty").hidden = false;
        element("reports-empty-text").textContent = errorText(error);
        const back = element<HTMLAnchorElement>("reports-back");
        back.href = `board.html?project=${encodeURIComponent(code)}`;
        back.hidden = false;
        return;
      }
      showProject(shown.project);
      drawSprint();
    } else if (kind === "version") {
      const report = await getVersionReport(code, param("version"));
      showProject(report.project);
      drawVersion(report);
    } else if (kind === "components") {
      const report = await getComponentReport(code);
      showProject(report.project);
      drawComponents(report);
    } else if (kind === "time") {
      const report = await getTimeReport(code, period());
      showProject(report.project);
      showPeriod(report.from, report.to);
      drawTime(report);
    } else if (kind === "performance") {
      const report = await getPerformanceReport(code, period());
      showProject(report.project);
      showPeriod(report.from, report.to);
      drawPerformance(report);
    } else {
      const report = await getFlowReport(code, period());
      showProject(report.project);
      showPeriod(report.from, report.to);
      drawFlow(report);
    }
  } catch (error) {
    // A period refused, or the project cannot be seen: the reason, and no numbers of the report shown before.
    other();
    showError(error);
  }
}

function showProject(header: ProjectHeaderDto | undefined): void {
  project = header;
  element<ProjectTabs>("project-tabs").project = header;
  if (header?.code) document.title = t("reportsPage.docTitle", { code: header.code });
}

// The period the backend counted (its default when none was asked).
function showPeriod(from: string | null | undefined, to: string | null | undefined): void {
  element<HTMLInputElement>("reports-from").value = from ?? "";
  element<HTMLInputElement>("reports-to").value = to ?? "";
}

// ---- Sprint ---------------------------------------------------------------------------------

function drawSprint(): void {
  const sprints = shown.sprints ?? [];
  const select = element<HTMLSelectElement>("reports-sprint");
  select.replaceChildren(...sprints.map((s) => new Option(s.state === "Active" ? t("ticketCreate.running", { name: s.name ?? "" }) : s.name ?? "", s.id ?? "")));
  select.value = shown.burndown?.sprintId ?? "";
  element("reports-sprint-pick").hidden = sprints.length === 0;
  element("reports").hidden = false;
  drawBurndown(shown.burndown ?? null);
  drawVelocity(shown.velocity ?? []);
}

function drawBurndown(b: SprintBurndownDto | null): void {
  element("burndown-none").hidden = b !== null;
  element("burndown-shown").hidden = b === null;
  if (b === null) return;
  const days = b.days ?? [];
  const start = b.start ?? 0;
  element("burndown-meta").textContent = `${b.name ?? ""} · ${formatDay(b.startDay)} – ${formatDay(b.endDay)}${b.isClosed ? t("reportsPage.isCompleted") : t("reportsPage.isRunning")}`;

  // The days from its start to the later of its end day and the last day counted; a day's slot holds its value.
  const first = dayNumber(b.startDay);
  const end = b.endDay ? dayNumber(b.endDay) - first + 1 : 0;
  const slots = Math.max(days.length, end, 1);
  const s = scale(Math.max(start, ...days.map((d) => d.remaining ?? 0)));
  const x = (slot: number): number => LEFT + (slot / slots) * (W - LEFT - RIGHT);
  const y = (points: number): number => TOP + (1 - points / s.max) * (H - TOP - BOTTOM);
  const last = days[days.length - 1];
  const svg = chart(last
    ? t("reportsPage.burndownOfLast", { name: b.name ?? "", start: number.format(start), last: number.format(last.remaining ?? 0), day: formatDay(last.day) })
    : t("reportsPage.burndownOf", { name: b.name ?? "", start: number.format(start) }));
  grid(svg, s, y);
  dayNames(svg, first, slots, x);
  if (end > 0) svg.append(shape("line", { x1: x(0), y1: y(start), x2: x(end), y2: y(0), class: "chart-guide" }));
  // The points held through each day, then what was still open at its end.
  svg.append(shape("path", { d: days.reduce((path, d, i) => `${path} H${x(i + 1)} V${y(d.remaining ?? 0)}`, `M${x(0)},${y(start)}`), class: "chart-remaining" }));
  days.forEach((d, i) => svg.append(shape("circle", { cx: x(i + 1), cy: y(d.remaining ?? 0), r: 4, class: "chart-dot" },
    t("reportsPage.dayOpen", { day: formatDay(d.day), points: number.format(d.remaining ?? 0) }))));
  element("burndown-chart").replaceChildren(svg);
  element("burndown-rows").replaceChildren(row([t("reportsPage.atStart"), number.format(start)]), ...days.map((d) => row([formatDay(d.day), number.format(d.remaining ?? 0)])));
}

function drawVelocity(sprints: readonly SprintVelocityDto[]): void {
  element("velocity-none").hidden = sprints.length > 0;
  element("velocity-shown").hidden = sprints.length === 0;
  if (sprints.length === 0) return;
  const s = scale(Math.max(...sprints.flatMap((v) => [v.committed ?? 0, v.completed ?? 0])));
  const y = (points: number): number => TOP + (1 - points / s.max) * (H - TOP - BOTTOM);
  const svg = chart(t("reportsPage.velocityOf", { count: sprints.length }));
  grid(svg, s, y);
  pairs(svg, sprints.map((v) => ({
    name: v.name ?? "",
    first: v.committed ?? 0, firstClass: "chart-committed", firstTip: t("reportsPage.sprintCommitted", { name: v.name ?? "", points: number.format(v.committed ?? 0) }),
    second: v.completed ?? 0, secondClass: "chart-completed", secondTip: t("reportsPage.sprintCompleted", { name: v.name ?? "", points: number.format(v.completed ?? 0) }),
  })), y);
  element("velocity-chart").replaceChildren(svg);
  element("velocity-rows").replaceChildren(...sprints.map((v) => row([v.name ?? "", number.format(v.committed ?? 0), number.format(v.completed ?? 0)])));
}

// ---- A version ------------------------------------------------------------------------------

function drawVersion(r: VersionReportDto): void {
  const versions = r.versions ?? [];
  const select = element<HTMLSelectElement>("reports-version");
  select.replaceChildren(...versions.map((v) => new Option(v.isReleased ? t("reportsPage.released", { name: v.name ?? "" }) : v.name ?? "", v.id ?? "")));
  select.value = r.versionId ?? "";
  element("reports-version-pick").hidden = versions.length === 0;
  if (!r.versionId) {
    other(card("reportsPage.kindVersion", null, [note(t("reportsPage.noVersions"))]));
    return;
  }
  const total = (r.toDo ?? 0) + (r.inProgress ?? 0) + (r.done ?? 0);
  const days = [r.startDay ? formatDay(r.startDay) : null, r.releaseDay ? formatDay(r.releaseDay) : null].filter(Boolean).join(" – ");
  const summary = [
    note([r.isReleased ? t("reportsPage.releasedOn") : t("reportsPage.planned"), days].filter(Boolean).join(" ")),
    progress(r.done ?? 0, total, t("reportsPage.versionProgress", { done: r.done ?? 0, progress: r.inProgress ?? 0, todo: r.toDo ?? 0 })),
  ];
  if (r.description) summary.unshift(note(r.description));
  // What the code host told of its tickets (none: no line).
  const d = r.development;
  if (d) summary.push(note(t("reportsPage.developmentSummary", { commits: d.commits ?? 0, branches: d.branches ?? 0, open: d.openRequests ?? 0, merged: d.mergedRequests ?? 0, closed: d.closedRequests ?? 0 })));

  // Its burndown: its tickets (today's) still open at the end of each day, and the planned release day as a guide.
  const burndown = r.burndown ?? [];
  const parts: Element[] = [];
  if (burndown.length > 0) {
    const first = dayNumber(burndown[0]?.day);
    const release = r.releaseDay && !r.isReleased ? dayNumber(r.releaseDay) - first + 1 : 0;
    const slots = Math.max(burndown.length, release, 1);
    const s = scale(Math.max(...burndown.map((d) => d.open ?? 0)));
    const x = (slot: number): number => LEFT + (slot / slots) * (W - LEFT - RIGHT);
    const y = (count: number): number => TOP + (1 - count / s.max) * (H - TOP - BOTTOM);
    const svg = chart(t("reportsPage.versionBurndownOf", { name: r.name ?? "" }));
    grid(svg, s, y);
    dayNames(svg, first, slots, x);
    if (release > 0) svg.append(shape("line", { x1: x(0), y1: y(burndown[0]?.open ?? 0), x2: x(release), y2: y(0), class: "chart-guide" }));
    svg.append(shape("path", { d: line(burndown.map((d, i) => [x(i + 1), y(d.open ?? 0)])), class: "chart-remaining" }));
    burndown.forEach((d, i) => svg.append(shape("circle", { cx: x(i + 1), cy: y(d.open ?? 0), r: 3, class: "chart-dot" },
      t("reportsPage.dayOpenTickets", { day: formatDay(d.day), count: d.open ?? 0, points: number.format(d.openPoints ?? 0) }))));
    parts.push(legend([["is-remaining", "reportsPage.ticketsStillOpen"], ...(release > 0 ? [["is-guide", "reportsPage.guideRelease"] as [string, TextKey]] : [])]), svg,
      numbers([t("ticketPage.day"), t("reportsPage.open"), t("reportsPage.openPoints")], burndown.map((d) => [formatDay(d.day), String(d.open ?? 0), number.format(d.openPoints ?? 0)])));
  } else {
    parts.push(note(t("reportsPage.noTickets")));
  }

  const shipped = (r.shipped ?? []).map((group) => {
    const list = document.createElement("ul");
    list.className = "reports-shipped";
    list.append(...(group.tickets ?? []).map((ticket) => {
      const item = document.createElement("li");
      item.append(ticketLink(ticket), ` ${ticket.title ?? ""}`);
      return item;
    }));
    return [textElement("h3", group.type ?? "", "reports-subhead"), list];
  }).flat();

  other(
    card("reportsPage.kindVersion", r.name ?? "", summary),
    card("reportsPage.versionBurndown", t("reportsPage.versionBurndownText"), parts),
    card("reportsPage.shipped", t("reportsPage.shippedText"), shipped.length > 0 ? shipped : [note(t("reportsPage.nothingShipped"))]),
    card("reportsPage.versionTickets", null, [ticketTable(r.tickets ?? [])]),
  );
}

// ---- Components -----------------------------------------------------------------------------

function drawComponents(r: ComponentReportDto): void {
  const rows = r.rows ?? [];
  if (rows.length === 0) {
    other(card("reportsPage.kindComponents", null, [note(t("reportsPage.noComponents"))]));
    return;
  }
  const s = scale(Math.max(...rows.flatMap((c) => [c.open ?? 0, c.done ?? 0])));
  const y = (count: number): number => TOP + (1 - count / s.max) * (H - TOP - BOTTOM);
  const svg = chart(t("reportsPage.componentsOf", { count: rows.length }));
  grid(svg, s, y);
  pairs(svg, rows.map((c) => ({
    name: c.name ?? "",
    first: c.open ?? 0, firstClass: "chart-committed", firstTip: t("reportsPage.componentOpen", { name: c.name ?? "", count: c.open ?? 0 }),
    second: c.done ?? 0, secondClass: "chart-completed", secondTip: t("reportsPage.componentDone", { name: c.name ?? "", count: c.done ?? 0 }),
  })), y);
  other(card("reportsPage.kindComponents", t("reportsPage.componentsText"), [
    legend([["is-committed", "reportsPage.open"], ["is-completed", "reportsPage.done"]]),
    svg,
    table([t("reportsPage.component"), t("reportsPage.lead"), t("reportsPage.tickets"), t("reportsPage.open"), t("reportsPage.done"),
      t("reportsPage.openPoints"), t("ticketPage.estimate"), t("reportsPage.timeSpent")],
    rows.map((c) => [c.name ?? "", c.lead ?? "—", String(c.total ?? 0), String(c.open ?? 0), String(c.done ?? 0), number.format(c.openPoints ?? 0),
      minutes(c.estimateMinutes), minutes(c.spentMinutes)]), 2),
  ]));
}

// ---- Time -----------------------------------------------------------------------------------

function drawTime(r: TimeReportDto): void {
  element<HTMLSelectElement>("reports-group").value = r.group ?? "person";
  const people = element<HTMLSelectElement>("reports-person");
  people.replaceChildren(new Option(t("reportsPage.everyone"), ""), ...(r.people ?? []).map((p) => new Option(p.name ?? "", p.id ?? "")));
  people.value = r.personId ?? "";
  // One button per format the backend writes.
  element("reports-downloads").replaceChildren(...(r.formats ?? []).map((format) => {
    const button = textElement("button", t("reportsPage.download", { format }), "btn-secondary");
    button.type = "button";
    button.addEventListener("click", () => void downloadTimeReport(code, period(), format).catch(showError));
    return button;
  }));
  const rows = r.rows ?? [];
  const byTicket = r.group === "ticket";
  const parts: Element[] = [note(t("reportsPage.timeTotal", { time: minutes(r.totalMinutes), from: formatDay(r.from), to: formatDay(r.to) }))];
  if (rows.length > 0) {
    // The largest groups as columns (at most twelve; the table has them all).
    const top = rows.slice(0, 12);
    const hours = (value: number | null | undefined): number => (value ?? 0) / 60;
    const s = scale(Math.max(...top.map((g) => hours(g.minutes))));
    const y = (value: number): number => TOP + (1 - value / s.max) * (H - TOP - BOTTOM);
    const svg = chart(t("reportsPage.timeOf", { count: rows.length }));
    grid(svg, s, y);
    singles(svg, top.map((g) => ({ name: g.name ?? "", value: hours(g.minutes), tip: `${g.name ?? ""}: ${minutes(g.minutes)}` })), y, "chart-completed");
    parts.push(svg, table(
      byTicket ? [t("reportsPage.byTicket"), t("reportsPage.timeInPeriod"), t("ticketPage.estimate"), t("reportsPage.allTimeSpent")] : [t(groupWord(r.group)), t("reportsPage.timeInPeriod")],
      rows.map((g) => byTicket ? [g.name ?? "", minutes(g.minutes), minutes(g.estimateMinutes), minutes(g.spentMinutes)] : [g.name ?? "", minutes(g.minutes)]), 1));
  } else {
    parts.push(note(t("reportsPage.noTime")));
  }
  other(card("reportsPage.kindTime", t("reportsPage.timeText"), parts));
}

function groupWord(group: string | null | undefined): TextKey {
  return ({ ticket: "reportsPage.byTicket", component: "reportsPage.byComponent", version: "reportsPage.byVersion", day: "reportsPage.byDay", week: "reportsPage.byWeek" } as Record<string, TextKey>)[group ?? ""]
    ?? "reportsPage.byPerson";
}

// ---- Performance ----------------------------------------------------------------------------

function drawPerformance(r: PerformanceReportDto): void {
  const rows = r.rows ?? [];
  other(card("reportsPage.kindPerformance", t("reportsPage.performanceText"), rows.length === 0 ? [note(t("reportsPage.noWork"))] : [
    table([t("reportsPage.person"), t("reportsPage.doneTickets"), t("reportsPage.donePoints"), t("reportsPage.timeLogged"), t("reportsPage.accuracy"), t("reportsPage.cycle")],
      rows.map((p) => [p.name ?? "", String(p.done ?? 0), number.format(p.points ?? 0), minutes(p.loggedMinutes),
        p.accuracy === null || p.accuracy === undefined ? "—" : `${p.accuracy}%`, p.cycleDays === null || p.cycleDays === undefined ? "—" : t("reportsPage.days", { days: number.format(p.cycleDays) })]), 1),
  ]));
}

// ---- Flow: created against resolved, the cumulative flow, the cycle time --------------------

function drawFlow(r: FlowReportDto): void {
  const days = r.days ?? [];
  const first = dayNumber(days[0]?.day);
  const slots = Math.max(days.length, 1);
  const x = (slot: number): number => LEFT + ((slot + 0.5) / slots) * (W - LEFT - RIGHT);

  // Created against resolved: a line each.
  const most = scale(Math.max(...days.flatMap((d) => [d.created ?? 0, d.resolved ?? 0])));
  const yc = (count: number): number => TOP + (1 - count / most.max) * (H - TOP - BOTTOM);
  const created = chart(t("reportsPage.createdResolvedOf", { from: formatDay(r.from), to: formatDay(r.to) }));
  grid(created, most, yc);
  dayNames(created, first, slots, (slot) => x(slot - 0.5));
  for (const [key, className, word] of [["created", "chart-created", "reportsPage.createdOn"], ["resolved", "chart-resolved", "reportsPage.resolvedOn"]] as const) {
    created.append(shape("path", { d: line(days.map((d, i) => [x(i), yc(d[key] ?? 0)])), class: `chart-line ${className}` }));
    days.forEach((d, i) => created.append(shape("circle", { cx: x(i), cy: yc(d[key] ?? 0), r: 3, class: `chart-point ${className}` },
      t(word, { day: formatDay(d.day), count: d[key] ?? 0 }))));
  }

  // The cumulative flow: each day's tickets per status, stacked - done at the bottom, to do on top.
  const statuses = r.statuses ?? [];
  const order = statuses.map((_, i) => i).reverse();
  const tops = days.map((d) => (d.inStatus ?? []).reduce((sum, n) => sum + n, 0));
  const ss = scale(Math.max(...tops, 1));
  const yf = (count: number): number => TOP + (1 - count / ss.max) * (H - TOP - BOTTOM);
  const flow = chart(t("reportsPage.cumulativeOf", { count: statuses.length }));
  grid(flow, ss, yf);
  dayNames(flow, first, slots, (slot) => x(slot - 0.5));
  const below = days.map(() => 0);
  const bands: [string, string][] = [];
  order.forEach((index, layer) => {
    const status = statuses[index];
    const upper = days.map((d, i) => below[i]! + (d.inStatus?.[index] ?? 0));
    const shade = `chart-band is-${(status?.category ?? "ToDo").toLowerCase()} is-shade-${layer % 3}`;
    const path = `${line(days.map((_, i) => [x(i), yf(upper[i]!)]))} ${days.map((_, i) => `L${x(days.length - 1 - i)},${yf(below[days.length - 1 - i]!)}`).join(" ")} Z`;
    flow.append(shape("path", { d: path, class: shade }, status?.name ?? ""));
    upper.forEach((value, i) => (below[i] = value));
    bands.push([shade, status?.name ?? ""]);
  });

  // The cycle time: each ticket done in the period a dot on its day, at its days; the average as a line.
  const cycle = r.cycle ?? [];
  const sc = scale(Math.max(...cycle.map((c) => c.days ?? 0), 1));
  const yt = (value: number): number => TOP + (1 - value / sc.max) * (H - TOP - BOTTOM);
  const cycleChart = chart(t("reportsPage.cycleOf", { count: cycle.length }));
  grid(cycleChart, sc, yt);
  dayNames(cycleChart, first, slots, (slot) => x(slot - 0.5));
  if (r.averageDays !== null && r.averageDays !== undefined) {
    cycleChart.append(shape("line", { x1: LEFT, x2: W - RIGHT, y1: yt(r.averageDays), y2: yt(r.averageDays), class: "chart-guide" }));
  }
  for (const c of cycle) {
    cycleChart.append(shape("circle", { cx: x(dayNumber(c.doneDay) - first), cy: yt(c.days ?? 0), r: 4, class: "chart-dot" },
      t("reportsPage.cycleTicket", { key: c.key ?? "", title: c.title ?? "", days: number.format(c.days ?? 0) })));
  }

  other(
    card("reportsPage.createdResolved", t("reportsPage.createdResolvedText"), [
      legend([["is-created", "reportsPage.created"], ["is-resolved", "reportsPage.resolved"]]),
      created,
      numbers([t("ticketPage.day"), t("reportsPage.created"), t("reportsPage.resolved")], days.map((d) => [formatDay(d.day), String(d.created ?? 0), String(d.resolved ?? 0)])),
    ]),
    card("reportsPage.cumulativeFlow", t("reportsPage.cumulativeText"), [
      bandLegend(bands.slice().reverse()),
      flow,
      numbers([t("ticketPage.day"), ...statuses.map((s) => s.name ?? "")], days.map((d) => [formatDay(d.day), ...(d.inStatus ?? []).map(String)])),
    ]),
    card("reportsPage.cycleTime", t("reportsPage.cycleText"), cycle.length === 0 ? [note(t("reportsPage.nothingDone"))] : [
      note(t("reportsPage.cycleSummary", { average: number.format(r.averageDays ?? 0), median: number.format(r.medianDays ?? 0), count: cycle.length })),
      cycleChart,
      numbers([t("ticketsPage.ticket"), t("reportsPage.doneOn"), t("reportsPage.cycle")], cycle.map((c) => [`${c.key ?? ""} ${c.title ?? ""}`, formatDay(c.doneDay), number.format(c.days ?? 0)])),
    ]),
  );
}

// ---- The pieces of a report -----------------------------------------------------------------

// The other reports' cards in their place.
function other(...cards: HTMLElement[]): void {
  element("report-other").replaceChildren(...cards);
}

// A report card: its heading, a line under it (null: none), its body.
function card(title: TextKey, text: string | null, body: (Node | string)[]): HTMLElement {
  const section = document.createElement("section");
  section.className = "card";
  const head = document.createElement("header");
  head.append(textElement("h2", t(title)));
  if (text) head.append(textElement("p", text, "ticket-note"));
  const inner = document.createElement("div");
  inner.className = "reports-body";
  inner.append(...body);
  section.append(head, inner);
  return section;
}

function note(text: string): HTMLParagraphElement {
  return textElement("p", text, "form-text");
}

function legend(keys: readonly [string, TextKey][]): HTMLUListElement {
  const list = document.createElement("ul");
  list.className = "reports-legend";
  list.append(...keys.map(([className, word]) => {
    const item = document.createElement("li");
    item.append(textElement("span", "", `reports-key ${className}`), textElement("span", t(word)));
    return item;
  }));
  return list;
}

// The cumulative flow's legend: a status per band, in its band's shade.
function bandLegend(bands: readonly [string, string][]): HTMLUListElement {
  const list = document.createElement("ul");
  list.className = "reports-legend";
  list.append(...bands.map(([shade, name]) => {
    const item = document.createElement("li");
    const key = document.createElementNS(SVG, "svg");
    key.setAttribute("class", "reports-key-band");
    key.setAttribute("viewBox", "0 0 12 12");
    key.append(shape("rect", { width: 12, height: 12, rx: 2, class: shade }));
    item.append(key, textElement("span", name));
    return item;
  }));
  return list;
}

// The tickets done as a bar with its words: the Releases page's bar (releases.ts), the same classes.
function progress(done: number, total: number, words: string): HTMLElement {
  const bar = textElement("div", "", "ticket-time-bar");
  bar.setAttribute("role", "img");
  bar.setAttribute("aria-label", words);
  const fill = document.createElement("span");
  fill.style.width = `${total === 0 ? 0 : Math.round((done / total) * 100)}%`;
  bar.append(fill);
  const box = textElement("div", "", "release-progress");
  box.append(bar, textElement("span", words, "ticket-note"));
  return box;
}

function ticketLink(ticket: ReportTicketDto): HTMLAnchorElement {
  const link = textElement("a", ticket.key ?? "");
  link.href = `ticket.html?key=${encodeURIComponent(ticket.key ?? "")}`;
  return link;
}

function ticketTable(tickets: readonly ReportTicketDto[]): HTMLElement {
  if (tickets.length === 0) return note(t("reportsPage.noTickets"));
  const body = document.createElement("tbody");
  body.append(...tickets.map((ticket) => {
    const tr = document.createElement("tr");
    // The ticket as the Tickets list shows it: its key, then its title.
    const key = document.createElement("td");
    key.append(ticketLink(ticket), ` ${ticket.title ?? ""}`);
    const status = textElement("span", ticket.status ?? "", "ticket-status");
    status.dataset["category"] = ticket.category ?? "";
    const statusCell = document.createElement("td");
    statusCell.append(status);
    tr.append(key, textElement("td", ticket.type ?? ""), statusCell, textElement("td", ticket.owner ?? "—"),
      textElement("td", ticket.points === null || ticket.points === undefined ? "—" : number.format(ticket.points), "num"));
    return tr;
  }));
  return tableOf([t("ticketsPage.ticket"), t("common.type"), t("common.status"), t("boardPage.assignee"), t("ticketsPage.points")], body, 4);
}

// A table of words (the columns from `numbersFrom` on are numbers, right-aligned).
function table(headings: readonly string[], rows: readonly string[][], numbersFrom: number): HTMLElement {
  const body = document.createElement("tbody");
  body.append(...rows.map((cells) => {
    const tr = document.createElement("tr");
    tr.append(...cells.map((text, i) => textElement("td", text, i >= numbersFrom ? "num" : "")));
    return tr;
  }));
  return tableOf(headings, body, numbersFrom);
}

function tableOf(headings: readonly string[], body: HTMLTableSectionElement, numbersFrom: number): HTMLElement {
  const box = textElement("div", "", "reports-table");
  const tableElement = document.createElement("table");
  tableElement.className = "table";
  const head = tableElement.createTHead().insertRow();
  headings.forEach((heading, i) => {
    const th = textElement("th", heading, i >= numbersFrom ? "num" : "");
    th.scope = "col";
    head.append(th);
  });
  tableElement.append(body);
  box.append(tableElement);
  return box;
}

// The numbers under a chart, folded.
function numbers(headings: readonly string[], rows: readonly string[][]): HTMLDetailsElement {
  const details = document.createElement("details");
  details.className = "reports-numbers";
  details.append(textElement("summary", t("reportsPage.numbers")), table(headings, rows, 1));
  return details;
}

function minutes(value: number | null | undefined): string {
  return value ? durationText(value, true) : "—";
}

// ---- The pieces of a chart ------------------------------------------------------------------

// A "yyyy-MM-dd" day as a count of days (UTC), so days subtract.
function dayNumber(day: string | null | undefined): number {
  const [year, month, date] = (day ?? "").split("-").map(Number);
  return Math.round(Date.UTC(year ?? 1970, (month ?? 1) - 1, date ?? 1) / DAY);
}

// Days below, at most about seven names.
function dayNames(svg: SVGSVGElement, first: number, slots: number, x: (slot: number) => number): void {
  const every = Math.ceil(slots / 7);
  for (let i = 0; i < slots; i += every) svg.append(label(x(i + 0.5), H - 8, shortDay.format(new Date((first + i) * DAY)), "middle"));
}

function line(points: readonly number[][]): string {
  return points.map(([px, py], i) => `${i === 0 ? "M" : "L"}${px},${py}`).join(" ");
}

// Two columns side by side per band (velocity's committed and completed, a component's open and done), its name under them.
function pairs(svg: SVGSVGElement, bands: readonly { name: string; first: number; firstClass: string; firstTip: string; second: number; secondClass: string; secondTip: string }[],
  y: (value: number) => number): void {
  const band = (W - LEFT - RIGHT) / Math.max(bands.length, 1);
  const width = Math.min(24, band / 3);
  const fits = Math.max(4, Math.floor(band / 7));
  bands.forEach((b, i) => {
    const middle = LEFT + band * (i + 0.5);
    svg.append(
      column(middle - width - 1, width, b.first, y, b.firstClass, b.firstTip),
      column(middle + 1, width, b.second, y, b.secondClass, b.secondTip),
      label(middle, H - 8, b.name.length > fits ? `${b.name.slice(0, fits - 1)}…` : b.name, "middle", b.name),
    );
  });
}

// One column per band, its name under it.
function singles(svg: SVGSVGElement, bands: readonly { name: string; value: number; tip: string }[], y: (value: number) => number, className: string): void {
  const band = (W - LEFT - RIGHT) / Math.max(bands.length, 1);
  const width = Math.min(28, band * 0.6);
  const fits = Math.max(4, Math.floor(band / 7));
  bands.forEach((b, i) => {
    const middle = LEFT + band * (i + 0.5);
    svg.append(column(middle - width / 2, width, b.value, y, className, b.tip),
      label(middle, H - 8, b.name.length > fits ? `${b.name.slice(0, fits - 1)}…` : b.name, "middle", b.name));
  });
}

// A column from the base line up to its value, its top corners rounded (a value of 0 draws nothing).
function column(x: number, width: number, value: number, y: (points: number) => number, className: string, tip: string): SVGPathElement {
  const base = y(0);
  const top = y(value);
  const r = Math.min(4, width / 2, base - top);
  return shape("path", {
    d: `M${x},${base} V${top + r} Q${x},${top} ${x + r},${top} H${x + width - r} Q${x + width},${top} ${x + width},${top + r} V${base} Z`,
    class: className,
  }, tip);
}

// A y axis of clean steps (1, 2 or 5 times a power of ten) that reaches the largest value - one point at least.
function scale(largest: number): { max: number; step: number } {
  const top = Math.max(largest, 1);
  const power = 10 ** Math.floor(Math.log10(top / 4));
  const step = ([1, 2, 5, 10].find((m) => m * power >= top / 4) ?? 10) * power;
  return { max: Math.ceil(top / step) * step, step };
}

function chart(name: string): SVGSVGElement {
  return shape("svg", { viewBox: `0 0 ${W} ${H}`, role: "img", "aria-label": name, class: "reports-chart" });
}

// The value lines across, with their numbers on the left.
function grid(svg: SVGSVGElement, s: { max: number; step: number }, y: (points: number) => number): void {
  for (let i = 0; i * s.step <= s.max + s.step / 1000; i++) {
    const value = i * s.step;
    svg.append(shape("line", { x1: LEFT, x2: W - RIGHT, y1: y(value), y2: y(value), class: "chart-grid" }), label(LEFT - 6, y(value) + 4, number.format(value), "end"));
  }
}

function label(x: number, y: number, text: string, anchor: "start" | "middle" | "end", tip?: string): SVGTextElement {
  const node = shape("text", { x, y, "text-anchor": anchor, class: "chart-label" }, tip);
  node.prepend(text);
  return node;
}

// An SVG element with its attributes; a tip shows on hover (its title).
function shape<K extends keyof SVGElementTagNameMap>(tag: K, attributes: Record<string, string | number>, tip?: string): SVGElementTagNameMap[K] {
  const node = document.createElementNS(SVG, tag);
  for (const [name, value] of Object.entries(attributes)) node.setAttribute(name, String(value));
  if (tip !== undefined) {
    const title = document.createElementNS(SVG, "title");
    title.textContent = tip;
    node.append(title);
  }
  return node;
}

function row(cells: readonly string[]): HTMLTableRowElement {
  const tr = document.createElement("tr");
  tr.append(...cells.map((text, i) => textElement("td", text, i === 0 ? "" : "num")));
  return tr;
}
