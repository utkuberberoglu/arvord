import { addHoliday, deleteHoliday, getBusinessCalendar, saveWeek, tryWorkingTime, updateHoliday } from "../api/businessCalendar.js";
import type { BusinessCalendarDto, CalendarDayDto, CalendarHolidayDto, SaveHolidayRequest } from "../api/types.js";
import { element, errorText, hideError, showError, textElement } from "../dom.js";
import { locale, t } from "../i18n.js";

// Administration → Business calendar (user decisions 2026-11-15, Sally; FrontEnd/CLAUDE.md "Administration"): the
// company's one calendar. The working week - a row a day: its box (a working day or not), its bar on the day's clock, its
// ranges (several: a lunch break is the gap between two) -, saved whole with the time zone; the holidays on a year of
// small months (a day's colour is the backend's: CalendarDayDto.state) and the year's list, added and changed in a dialog,
// deleted after asking; "Try it" - when a timer counting working time would end, the backend's answer. Every rule is the
// backend's (Calendar/WorkingTime); the page draws the answer and keeps the week being edited until it is saved.

const DAYS = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];
const MINUTES_IN_DAY = 24 * 60;

interface Range {
  start: string;
  end: string;
}

let shown: BusinessCalendarDto | null = null;
let week: Record<string, Range[]> = {};          // the week being edited, by day
let zone = "";                                    // the time zone being edited
let dirty = false;                                // the week has changes not saved yet
let editing: CalendarHolidayDto | null = null;    // the holiday the dialog changes (null: a new one)
let confirming: string | null = null;             // "<id>|<from>": the holiday whose deletion asks first
let tryTimer = 0;

const monthName = new Intl.DateTimeFormat(locale(), { month: "long", timeZone: "UTC" });
const shortDay = new Intl.DateTimeFormat(locale(), { day: "numeric", month: "short", timeZone: "UTC" });
const fullDay = new Intl.DateTimeFormat(locale(), { weekday: "short", day: "numeric", month: "short", year: "numeric", timeZone: "UTC" });
const hours = new Intl.NumberFormat(locale(), { maximumFractionDigits: 2 });
// A day of the week in words (DAYS are the backend's names): 1 Jan 2024 was a Monday.
const weekdayName = new Intl.DateTimeFormat(locale(), { weekday: "long", timeZone: "UTC" });
const weekdayLetter = new Intl.DateTimeFormat(locale(), { weekday: "narrow", timeZone: "UTC" });
const dayName = (day: string): string => weekdayName.format(new Date(Date.UTC(2024, 0, 1 + DAYS.indexOf(day))));

export async function renderBusinessCalendar(): Promise<void> {
  wireWeek();
  wireHolidays();
  wireTry();
  await load(() => getBusinessCalendar(), false);
  runTry();
}

// Every answer is the whole page; the week being edited stays when only the holidays or the year changed.
async function load(send: () => Promise<BusinessCalendarDto>, keepWeek: boolean): Promise<boolean> {
  hideError();
  try {
    take(await send(), keepWeek);
    return true;
  } catch (error) {
    showError(error);
    return false;
  }
}

function take(answer: BusinessCalendarDto, keepWeek: boolean): void {
  shown = answer;
  if (!keepWeek || !dirty) {
    week = Object.fromEntries(DAYS.map((day) => [day,
      (answer.week ?? []).filter((r) => r.weekday === day).map((r) => ({ start: r.start ?? "", end: r.end ?? "" }))]));
    zone = answer.timeZone ?? "";
    dirty = false;
    element("week-status").textContent = "";
  }
  drawWeek();
  drawYear();
  drawHolidays();
}

// ---- The working week ---------------------------------------------------------------------------------------------

function wireWeek(): void {
  element<HTMLSelectElement>("zone").addEventListener("change", (event) => {
    zone = (event.target as HTMLSelectElement).value;
    changed();
  });
  element("copy-monday").addEventListener("click", () => {
    const monday = week["Monday"] ?? [];
    for (const day of DAYS.slice(1))
      if ((week[day] ?? []).length > 0) week[day] = monday.map((r) => ({ ...r }));
    changed();
    drawWeek();
  });
  element("save-week").addEventListener("click", () => void save());
}

function drawWeek(): void {
  const select = element<HTMLSelectElement>("zone");
  select.replaceChildren(...(shown?.timeZones ?? []).map((z) => new Option(z.label ?? z.id ?? "", z.id ?? "")));
  select.value = zone;
  element("week").replaceChildren(...DAYS.map(dayRow));
  element<HTMLButtonElement>("copy-monday").disabled = (week["Monday"] ?? []).length === 0;
  paintTotal();
}

function dayRow(day: string): HTMLElement {
  const ranges = week[day] ?? [];
  const row = textElement("div", "", `week-day${ranges.length === 0 ? " is-off" : ""}`);
  const name = textElement("label", "", "week-name");
  const box = document.createElement("input");
  box.type = "checkbox";
  box.checked = ranges.length > 0;
  box.title = t("businessCalendar.aWorkingDay");
  box.addEventListener("change", () => {
    week[day] = box.checked ? [{ start: "09:00", end: "18:00" }] : [];
    changed();
    drawWeek();
  });
  name.append(box, dayName(day));

  const track = textElement("div", "", "week-track");
  paintTrack(track, ranges);

  const edit = textElement("div", "", "week-ranges");
  if (ranges.length === 0) edit.append(textElement("span", t("businessCalendar.notWorkingDay"), "week-off"));
  ranges.forEach((range, index) => edit.append(rangeEditor(day, index, range, track)));
  const last = ranges[ranges.length - 1];
  if (last && last.end !== "00:00") {
    edit.append(button(t("businessCalendar.addRange"), "btn-link", () => {
      week[day] = [...ranges, { start: last.end, end: later(last.end, 60) }];
      changed();
      drawWeek();
    }));
  }
  row.append(name, track, edit);
  return row;
}

function rangeEditor(day: string, index: number, range: Range, track: HTMLElement): HTMLElement {
  const wrap = textElement("span", "", "week-range");
  const start = timeInput(range.start, t("businessCalendar.fromLabel", { day: dayName(day) }));
  const end = timeInput(range.end, t("businessCalendar.untilLabel", { day: dayName(day) }));
  const update = (): void => {
    const ranges = week[day] ?? [];
    ranges[index] = { start: start.value, end: end.value };
    changed();
    paintTrack(track, ranges);
    paintTotal();
  };
  start.addEventListener("input", update);
  end.addEventListener("input", update);
  const remove = button("×", "week-remove", () => {
    week[day] = (week[day] ?? []).filter((_, i) => i !== index);
    changed();
    drawWeek();
  });
  remove.title = t("businessCalendar.removeRange");
  remove.setAttribute("aria-label", t("businessCalendar.removeRangeLabel", { day: dayName(day), range: `${range.start}–${range.end}` }));
  wrap.append(start, "–", end, remove);
  return wrap;
}

// The day's ranges as bars on its clock (an end of 00:00 is midnight).
function paintTrack(track: HTMLElement, ranges: Range[]): void {
  track.replaceChildren(...ranges.flatMap((range) => {
    const minutes = minutesOf(range);
    if (!minutes || minutes[1] <= minutes[0]) return [];
    const bar = textElement("span", "", "week-bar");
    bar.style.setProperty("--from", String((minutes[0] / MINUTES_IN_DAY) * 100));
    bar.style.setProperty("--to", String((minutes[1] / MINUTES_IN_DAY) * 100));
    bar.title = `${range.start}–${range.end}`;
    return [bar];
  }));
}

// The week's length: the saved one is the backend's; while it is being edited, its ranges added up.
function paintTotal(): void {
  const total = dirty
    ? DAYS.flatMap((day) => week[day] ?? []).map(minutesOf).reduce((sum, m) => sum + (m && m[1] > m[0] ? m[1] - m[0] : 0), 0) / 60
    : shown?.weekHours ?? 0;
  element("week-total").textContent = t("businessCalendar.weekHours", { hours: hours.format(total) });
}

function changed(): void {
  dirty = true;
  element("week-status").textContent = t("businessCalendar.notSaved");
  element("week-error").hidden = true;
}

async function save(): Promise<void> {
  const errorBox = element("week-error");
  errorBox.hidden = true;
  const saveButton = element<HTMLButtonElement>("save-week");
  saveButton.disabled = true;
  try {
    const ranges = DAYS.flatMap((day) => (week[day] ?? []).map((r) => ({ weekday: day, start: r.start, end: r.end })));
    const answer = await saveWeek({ timeZone: zone, ranges }, shown?.year ?? undefined);
    dirty = false;
    take(answer, false);
    element("week-status").textContent = t("pages.saved");
    runTry();
  } catch (error) {
    errorBox.textContent = errorText(error);
    errorBox.hidden = false;
  } finally {
    saveButton.disabled = false;
  }
}

// ---- Holidays -----------------------------------------------------------------------------------------------------

function wireHolidays(): void {
  element("year-back").addEventListener("click", () => void load(() => getBusinessCalendar((shown?.year ?? 0) - 1), true));
  element("year-next").addEventListener("click", () => void load(() => getBusinessCalendar((shown?.year ?? 0) + 1), true));
  element("add-holiday").addEventListener("click", () => openHoliday(null, null));

  const dialog = element<HTMLDialogElement>("holiday-dialog");
  const form = dialog.querySelector("form")!;
  dialog.querySelector("[data-close]")?.addEventListener("click", () => dialog.close());
  const field = (name: string): HTMLInputElement => form.elements.namedItem(name) as HTMLInputElement;
  field("isEve").addEventListener("change", () => {
    field("offFrom").disabled = !field("isEve").checked;
  });
  // The last day is never before the first: it follows the first day until it is chosen after it.
  field("firstDay").addEventListener("input", () => {
    field("lastDay").min = field("firstDay").value;
    if (!field("lastDay").value || field("lastDay").value < field("firstDay").value) field("lastDay").value = field("firstDay").value;
  });
  form.addEventListener("submit", (event) => {
    event.preventDefault();
    void submitHoliday(form, dialog);
  });
}

function drawYear(): void {
  if (!shown) return;
  const year = shown.year ?? new Date().getFullYear();
  element("year").textContent = String(year);
  const days = new Map((shown.days ?? []).map((d) => [d.day ?? "", d]));
  const today = new Intl.DateTimeFormat("en-CA", { timeZone: shown.timeZone || "UTC", year: "numeric", month: "2-digit", day: "2-digit" }).format(new Date());
  element("months").replaceChildren(...Array.from({ length: 12 }, (_, month) => monthBox(year, month, days, today)));
}

// A month: Monday first; a day's colour is its state (the backend's), a click adds a holiday on it.
function monthBox(year: number, month: number, days: Map<string, CalendarDayDto>, today: string): HTMLElement {
  const box = textElement("section", "", "month");
  box.append(textElement("h3", monthName.format(new Date(Date.UTC(year, month, 1)))));
  const grid = textElement("div", "", "month-grid");
  for (let i = 0; i < 7; i++) grid.append(textElement("span", weekdayLetter.format(new Date(Date.UTC(2024, 0, 1 + i))), "month-head"));
  const blanks = (new Date(Date.UTC(year, month, 1)).getUTCDay() + 6) % 7;
  for (let i = 0; i < blanks; i++) grid.append(document.createElement("span"));
  const count = new Date(Date.UTC(year, month + 1, 0)).getUTCDate();
  for (let d = 1; d <= count; d++) {
    const key = `${year}-${pad(month + 1)}-${pad(d)}`;
    const info = days.get(key);
    const state = info?.state ? ` is-${info.state.toLowerCase()}` : "";
    const cell = button(String(d), `month-day${state}${key === today ? " is-today" : ""}`, () => openHoliday(null, key));
    cell.title = dayTitle(key, info);
    cell.setAttribute("aria-label", cell.title);
    grid.append(cell);
  }
  box.append(grid);
  return box;
}

function dayTitle(day: string, info: CalendarDayDto | undefined): string {
  const date = fullDay.format(dateOf(day));
  switch (info?.state) {
    case "Holiday": return t("businessCalendar.dayHoliday", { date, names: info.names ?? t("businessCalendar.holidayLower") });
    case "Eve": return t("businessCalendar.dayEve", { date, names: info.names ?? t("businessCalendar.holidayLower"), time: info.offFrom ?? "" });
    case "Off": return t("businessCalendar.dayOff", { date });
    default: return t("businessCalendar.dayWorking", { date });
  }
}

function drawHolidays(): void {
  const list = shown?.holidays ?? [];
  element("holidays").replaceChildren(...list.map(holidayRow));
  const empty = element("holidays-empty");
  empty.hidden = list.length > 0;
  empty.textContent = t("businessCalendar.noHoliday", { year: shown?.year ?? "" });
}

function holidayRow(h: CalendarHolidayDto): HTMLElement {
  const key = `${h.id ?? ""}|${h.from ?? ""}`;
  const row = textElement("li", "", "holiday-row");
  const name = textElement("span", h.name ?? "");
  if (h.offFrom) name.append(textElement("span", t("businessCalendar.offFromNote", { day: shortDay.format(dateOf(h.from ?? "")), time: h.offFrom }), "holiday-note"));
  const actions = textElement("span", "", "holiday-actions");
  actions.append(
    button(t("common.edit"), "btn-link", () => openHoliday(h, null)),
    button(t("common.delete"), "btn-link", () => {
      confirming = key;
      drawHolidays();
    }),
  );
  row.append(
    textElement("span", period(h.from ?? "", h.to ?? ""), "holiday-date"),
    name,
    textElement("span", h.everyYear ? t("businessCalendar.everyYear") : t("businessCalendar.onlyTheseDates"), `holiday-chip${h.everyYear ? " is-yearly" : ""}`),
    actions,
  );
  if (confirming === key) row.append(confirmDelete(h));
  return row;
}

function confirmDelete(h: CalendarHolidayDto): HTMLElement {
  const bar = textElement("div", "", "confirm-bar");
  bar.append(textElement("p", h.everyYear
    ? t("businessCalendar.deleteYearly", { name: h.name ?? "" })
    : t("businessCalendar.deleteAsk", { name: h.name ?? "" })));
  const actions = textElement("div", "", "confirm-actions");
  actions.append(
    button(t("common.cancel"), "btn-secondary", () => {
      confirming = null;
      drawHolidays();
    }),
    button(t("common.delete"), "btn-danger", () => {
      confirming = null;
      void load(() => deleteHoliday(h.id ?? "", shown?.year ?? undefined), true).then(runTry);
    }),
  );
  bar.append(actions);
  return bar;
}

function openHoliday(holiday: CalendarHolidayDto | null, day: string | null): void {
  editing = holiday;
  const dialog = element<HTMLDialogElement>("holiday-dialog");
  const form = dialog.querySelector("form")!;
  const field = (name: string): HTMLInputElement => form.elements.namedItem(name) as HTMLInputElement;
  element("holiday-dialog-title").textContent = holiday ? t("businessCalendar.editHoliday") : t("businessCalendar.addHoliday");
  field("name").value = holiday?.name ?? "";
  field("firstDay").value = holiday?.firstDay ?? day ?? "";
  field("lastDay").value = holiday?.lastDay ?? day ?? "";
  field("lastDay").min = field("firstDay").value;
  field("isEve").checked = Boolean(holiday?.offFrom);
  field("offFrom").value = holiday?.offFrom ?? "13:00";
  field("offFrom").disabled = !holiday?.offFrom;
  const repeat = form.querySelector<HTMLInputElement>(`input[name="repeat"][value="${holiday?.everyYear ? "yearly" : "once"}"]`);
  if (repeat) repeat.checked = true;
  form.querySelector<HTMLElement>("[data-error]")!.hidden = true;
  dialog.showModal();
}

async function submitHoliday(form: HTMLFormElement, dialog: HTMLDialogElement): Promise<void> {
  if (!form.reportValidity()) return;
  const value = (name: string): string => (form.elements.namedItem(name) as HTMLInputElement).value;
  const isEve = (form.elements.namedItem("isEve") as HTMLInputElement).checked;
  const everyYear = form.querySelector<HTMLInputElement>('input[name="repeat"]:checked')?.value === "yearly";
  const request: SaveHolidayRequest = {
    name: value("name"),
    firstDay: value("firstDay"),
    lastDay: value("lastDay"),
    offFrom: isEve ? value("offFrom") : null,
    everyYear,
  };
  // The page goes to the year the holiday is in; one every year stays on the year shown.
  const year = everyYear && shown?.year ? shown.year : Number(value("firstDay").slice(0, 4)) || undefined;
  const errorBox = form.querySelector<HTMLElement>("[data-error]")!;
  try {
    const answer = editing ? await updateHoliday(editing.id ?? "", request, year) : await addHoliday(request, year);
    take(answer, true);
    dialog.close();
    runTry();
  } catch (error) {
    errorBox.textContent = errorText(error);
    errorBox.hidden = false;
  }
}

// ---- Try it -------------------------------------------------------------------------------------------------------

function wireTry(): void {
  for (const id of ["try-amount", "try-unit", "try-at"]) {
    element(id).addEventListener("input", () => {
      window.clearTimeout(tryTimer);
      tryTimer = window.setTimeout(runTry, 300);
    });
  }
  element("try").addEventListener("submit", (event) => {
    event.preventDefault();
    runTry();
  });
}

function runTry(): void {
  void tryNow();
}

// The backend counts it on the saved calendar; the answer is read on the calendar's own clock.
async function tryNow(): Promise<void> {
  const out = element("try-result");
  const amount = Number(element<HTMLInputElement>("try-amount").value);
  const unit = Number(element<HTMLSelectElement>("try-unit").value);
  const at = element<HTMLInputElement>("try-at").value || null;
  if (!(amount > 0)) {
    out.textContent = t("businessCalendar.giveLength");
    return;
  }
  try {
    const answer = await tryWorkingTime(Math.round(amount * unit), at);
    const zoneId = answer.timeZone || "UTC";
    const moment = new Intl.DateTimeFormat(locale(), {
      weekday: "short", day: "numeric", month: "short", year: "numeric", hour: "2-digit", minute: "2-digit", timeZone: zoneId,
    });
    const from = t(at ? "businessCalendar.from" : "businessCalendar.fromNow", { moment: moment.format(new Date(answer.from ?? "")), zone: zoneId });
    if (!answer.ends) {
      out.replaceChildren(t("businessCalendar.never"), textElement("span", from, "try-note"));
      return;
    }
    out.replaceChildren(textElement("strong", moment.format(new Date(answer.ends))), textElement("span", from, "try-note"));
  } catch (error) {
    out.textContent = errorText(error);
  }
}

// ---- Small helpers ------------------------------------------------------------------------------------------------

function button(label: string, className: string, run: () => void): HTMLButtonElement {
  const b = textElement("button", label, className);
  b.type = "button";
  b.addEventListener("click", run);
  return b;
}

function timeInput(value: string, label: string): HTMLInputElement {
  const input = document.createElement("input");
  input.type = "time";
  input.value = value;
  input.setAttribute("aria-label", label);
  return input;
}

// "09:00" as minutes from midnight; null when it is not a time.
function clock(time: string): number | null {
  const match = /^(\d{2}):(\d{2})$/.exec(time);
  return match ? Number(match[1]) * 60 + Number(match[2]) : null;
}

// A range's minutes, an end of 00:00 being midnight.
function minutesOf(range: Range): [number, number] | null {
  const start = clock(range.start);
  const end = clock(range.end);
  return start === null || end === null ? null : [start, end === 0 ? MINUTES_IN_DAY : end];
}

function later(time: string, minutes: number): string {
  const total = (clock(time) ?? 0) + minutes;
  return total >= MINUTES_IN_DAY ? "00:00" : `${pad(Math.floor(total / 60))}:${pad(total % 60)}`;
}

function pad(n: number): string {
  return String(n).padStart(2, "0");
}

// "2026-03-19" as that day (read in UTC, so no time zone moves it).
function dateOf(day: string): Date {
  const [y, m, d] = day.split("-").map(Number);
  return new Date(Date.UTC(y ?? 1970, (m ?? 1) - 1, d ?? 1));
}

// "29 Oct", "19–22 Mar", "31 Dec 2026 – 2 Jan 2027".
function period(from: string, to: string): string {
  if (!from) return "";
  if (from === to) return shortDay.format(dateOf(from));
  return (from.slice(0, 4) === to.slice(0, 4) ? shortDay : fullDay).formatRange(dateOf(from), dateOf(to));
}
