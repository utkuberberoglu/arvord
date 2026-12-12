import { createDelegation, endDelegation, getDelegations, removeDelegation } from "../api/delegations.js";
import type { DelegationDto, DelegationsDto, DelegationTaskDto, FlowAssigneeDto } from "../api/types.js";
import { assigneeChip, type AssigneePicker } from "../components/assignee-picker.js";
import type { StepDelegations } from "../components/step-delegations.js";
import { avatar, cell, cloneRow, element, errorText, formatDate, hideError, pageLink, showError, textElement } from "../dom.js";
import { locale, t, type TextKey } from "../i18n.js";

// Delegations: the person's own (from the user's name on Home) or, with ?all=1, everyone's (Administration →
// Delegations). The backend decides everything (who may, overlaps, the state of each); the screen shows the
// answer and sends the chosen days as moments: the start of the first day and the end of the last, local time.
// The person's own page also lists the tasks waiting for them, each to give to someone (a step delegation, Sally
// 2026-11-15: the task stays with both); everyone's page does not.

const all = new URLSearchParams(location.search).get("all") === "1";
let screen: DelegationsDto = {};

const STATE_TONES: Record<string, string> = { Upcoming: "ondesign", Running: "active", Ended: "passive" };
// A delegation's state in words (another state: as it came).
const STATE_WORDS: Readonly<Record<string, TextKey>> = { Upcoming: "delegationsPage.upcoming", Running: "status.running", Ended: "delegationsPage.ended" };

const dayFormat = new Intl.DateTimeFormat(locale(), { day: "numeric", month: "short", year: "numeric" });

export async function renderDelegations(): Promise<void> {
  if (all) {
    document.title = `Arvord · ${t("menu.administration")} · ${t("menu.delegations")}`;
    document.querySelector("bpm-sidebar")?.setAttribute("active", "delegations");
    element("back-home").hidden = true;
    element("eyebrow").textContent = t("menu.administration");
    element("eyebrow").hidden = false;
    element("title").textContent = t("menu.delegations");
    element("new-delegation").textContent = t("delegationsPage.newDelegation");
    element("intro").textContent = t("delegationsPage.introAll");
  }
  wireDialog();
  wireTaskDialog();
  await load(() => getDelegations(all));
}

async function load(send: () => Promise<DelegationsDto>): Promise<void> {
  hideError();
  try {
    screen = await send();
    render();
  } catch (error) {
    showError(error);
  }
}

function render(): void {
  renderTasks();
  const rows = screen.delegations ?? [];
  element("delegations-body").replaceChildren(...rows.map(row));
  element("delegations-table").hidden = rows.length === 0;
  element("delegations-empty").hidden = rows.length > 0;
}

// ---- One task: given to someone ----------------------------------------------------------------

function renderTasks(): void {
  const tasks = screen.tasks ?? [];
  element("tasks-card").hidden = all;
  element("tasks-body").replaceChildren(...tasks.map(taskRow));
  element("tasks-table").hidden = tasks.length === 0;
  element("tasks-empty").hidden = tasks.length > 0;
}

// A task: the process and the step (its page), its number; who started it; when it opened; who it was given to; the
// button that gives it ("Change" once it was given).
function taskRow(task: DelegationTaskDto): HTMLTableRowElement {
  const tr = document.createElement("tr");
  const what = document.createElement("td");
  what.append(
    pageLink(`task.html?step=${encodeURIComponent(task.stepId ?? "")}`, `${task.workflowName ?? ""} · ${task.stepName ?? ""}`),
    textElement("span", t("common.number", { number: task.requestNumber ?? "" }), "delegation-days"),
  );
  const by = document.createElement("td");
  const person = textElement("span", "", "delegation-person");
  person.append(avatar(task.initiatorName, task.initiatorId), textElement("span", task.initiatorName ?? ""));
  by.append(person);
  const to = document.createElement("td");
  const delegates = task.delegates ?? [];
  to.append(delegates.length > 0 ? chipsOf(delegates) : textElement("span", "—"));
  const give = document.createElement("td");
  give.className = "delegation-actions";
  give.append(action(delegates.length > 0 ? t("delegationsPage.change") : t("delegationsPage.delegate"), "btn-secondary", () => void openTaskDialog(task)));
  tr.append(what, by, textElement("td", formatDate(task.openedAt)), to, give);
  return tr;
}

async function openTaskDialog(task: DelegationTaskDto): Promise<void> {
  element("task-dialog-what").textContent = `${task.workflowName ?? ""} · ${task.stepName ?? ""} · ${t("common.number", { number: task.requestNumber ?? "" })}`;
  try {
    await element<StepDelegations>("task-delegates").load(task.stepId ?? "");
    element<HTMLDialogElement>("task-dialog").showModal();
  } catch (error) {
    showError(error);
  }
}

// Every change in the dialog is saved as it is made; closing it reads the page again (who each task was given to).
function wireTaskDialog(): void {
  const dialog = element<HTMLDialogElement>("task-dialog");
  element("task-dialog-done").addEventListener("click", () => dialog.close());
  dialog.addEventListener("close", () => void load(() => getDelegations(all)));
}

// Who something was given to: a chip each (badge and name), a denied one struck through.
function chipsOf(targets: FlowAssigneeDto[]): HTMLElement {
  const chips = document.createElement("div");
  chips.className = "assignee-chips";
  chips.append(...targets.map((target) => {
    const chip = assigneeChip(target.type, target.name, Boolean(target.isExcluded));
    if (target.isExcluded) chip.title = t("delegationsPage.deniedHint");
    return chip;
  }));
  return chips;
}

// ---- For a period -------------------------------------------------------------------------------

// A row (Sally, 2026-11-15): whose tasks - their picture and name -, the delegates as chips (badge and name, as the
// dialog chose them), when - one range and how many days -, its state, what can be done.
function row(d: DelegationDto): HTMLTableRowElement {
  const tr = cloneRow("delegation-row");
  const me = screen.userId;
  const from = textElement("span", "", "delegation-person");
  from.append(avatar(d.fromName, d.fromUserId), textElement("span", !all && d.fromUserId === me ? t("delegationsPage.you") : d.fromName ?? ""));
  cell(tr, "from").append(from);
  const delegates = d.delegates ?? [];
  const chips = chipsOf(delegates);
  if (delegates.length === 0) chips.append(d.toName ?? "");
  if (!all && d.isDelegate) chips.append(textElement("span", t("delegationsPage.youTag"), "step-person-tag"));
  cell(tr, "to").append(chips);
  cell(tr, "when").append(
    textElement("span", period(d.startDate, d.endDate), "delegation-period"),
    textElement("span", length(d.startDate, d.endDate), "delegation-days"),
  );
  const state = STATE_WORDS[d.state ?? ""];
  cell(tr, "state").append(textElement("span", state ? t(state) : d.state ?? "", `design-state is-${STATE_TONES[d.state ?? ""] ?? "passive"}`));
  const actions = cell(tr, "actions");
  if (d.canEnd) actions.append(action(t("delegationsPage.endNow"), "btn-secondary", () => void load(() => endDelegation(d.id ?? "", all))));
  if (d.canRemove) actions.append(action(t("common.remove"), "btn-link", () => void load(() => removeDelegation(d.id ?? "", all))));
  return tr;
}

function action(label: string, className: string, run: () => void): HTMLButtonElement {
  const button = textElement("button", label, className);
  button.type = "button";
  button.addEventListener("click", run);
  return button;
}

// The days a delegation covers as one range: "15–27 Nov 2026", "28 Nov – 3 Dec 2026". The end is exclusive (the
// moment it stops): the last day is the one before it.
function period(start: string | null | undefined, end: string | null | undefined): string {
  if (!start || !end) return "—";
  return dayFormat.formatRange(new Date(start), new Date(new Date(end).getTime() - 1));
}

// How many days: from the start of the first to the end of the last.
function length(start: string | null | undefined, end: string | null | undefined): string {
  if (!start || !end) return "";
  const days = Math.round((new Date(end).getTime() - new Date(start).getTime()) / 86_400_000);
  return dayCount(days);
}

// "1 day", "6 days".
function dayCount(days: number): string {
  return days === 1 ? t("delegationsPage.dayOne") : t("delegationsPage.dayMany", { count: days });
}

// ---- New delegation --------------------------------------------------------------------------

// The order (Sally, 2026-11-15): whose tasks (an admin), when, then who - the delegates' list grows downwards and moves
// nothing above it.
function wireDialog(): void {
  const dialog = element<HTMLDialogElement>("delegation-dialog");
  const form = dialog.querySelector("form")!;
  const errorBox = dialog.querySelector<HTMLElement>("[data-error]")!;
  const from = form.elements.namedItem("from") as HTMLSelectElement;
  const start = form.elements.namedItem("start") as HTMLInputElement;
  const end = form.elements.namedItem("end") as HTMLInputElement;
  const delegates = element<AssigneePicker>("delegates");
  const period = element("period");
  dialog.querySelector("[data-close]")?.addEventListener("click", () => dialog.close());

  // The last day can't be picked before the first; the line under the boxes says the period in words.
  const showPeriod = (): void => {
    period.textContent = periodText(start.value, end.value);
  };
  start.addEventListener("input", () => {
    end.min = start.value || start.min;
    showPeriod();
  });
  end.addEventListener("input", showPeriod);

  element("new-delegation").addEventListener("click", () => {
    const people = screen.people ?? [];
    const options = (exclude: string | null | undefined): HTMLOptionElement[] => [
      new Option(t("delegationsPage.choose"), ""),
      ...people.filter((p) => p.id !== exclude).map((p) => new Option(p.positionName ? `${p.name ?? ""} · ${p.positionName}` : p.name ?? "", p.id ?? "")),
    ];
    element("from-field").hidden = !all;
    from.replaceChildren(...options(null));
    delegates.forDelegates = true;
    delegates.options = screen.targets ?? [];
    delegates.value = [];
    const today = isoDay(new Date());
    start.value = today;
    start.min = today;
    end.value = "";
    end.min = today;
    showPeriod();
    // The first empty field takes the focus - never the delegates' search, whose list would open by itself.
    from.autofocus = all;
    end.autofocus = !all;
    errorBox.hidden = true;
    dialog.showModal();
  });

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (!form.reportValidity()) return;
    const value = (name: string): string => (form.elements.namedItem(name) as HTMLInputElement | HTMLSelectElement).value;
    try {
      screen = await createDelegation({
        fromUserId: all && value("from") ? value("from") : null,
        delegates: element<AssigneePicker>("delegates").request,
        startDate: startOf(value("start")),
        endDate: endOf(value("end")),
      }, all);
      dialog.close();
      render();
    } catch (error) {
      errorBox.textContent = errorText(error);
      errorBox.hidden = false;
    }
  });
}

// "2026-10-04" for a date input, local day.
function isoDay(date: Date): string {
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}-${String(date.getDate()).padStart(2, "0")}`;
}

// A date input's "2026-10-04" as year, month (0-11) and day.
function partsOf(value: string): [number, number, number] {
  const [y, m, d] = value.split("-").map(Number);
  return [y!, m! - 1, d!];
}

// The start of a chosen day, local time, as a moment.
function startOf(value: string): string {
  if (!value) return "";
  const [y, m, d] = partsOf(value);
  return new Date(y, m, d).toISOString();
}

// The end of a chosen day (the start of the next), local time, as a moment.
function endOf(value: string): string {
  if (!value) return "";
  const [y, m, d] = partsOf(value);
  return new Date(y, m, d + 1).toISOString();
}

const periodDay = new Intl.DateTimeFormat(locale(), { weekday: "short", day: "numeric", month: "short", year: "numeric" });

// The chosen days read back in words ("Sun, 15 Nov 2026 – Fri, 20 Nov 2026 · 6 days"): the boxes show the browser's own
// format. Only a reading of the choice: the backend decides whether the delegation can be made.
function periodText(start: string, end: string): string {
  if (!start) return t("delegationsPage.chooseFirst");
  const [sy, sm, sd] = partsOf(start);
  const first = periodDay.format(new Date(sy, sm, sd));
  if (!end) return t("delegationsPage.chooseLast", { first });
  const [ey, em, ed] = partsOf(end);
  const days = Math.round((Date.UTC(ey, em, ed) - Date.UTC(sy, sm, sd)) / 86_400_000) + 1;
  if (days < 1) return t("delegationsPage.lastBeforeFirst");
  return `${first} – ${periodDay.format(new Date(ey, em, ed))} · ${dayCount(days)}`;
}
