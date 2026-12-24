// Draws the leave on a calendar beside its fields: the days as one band in the colour of where the leave stands (being
// written, waiting, accepted, rejected), the person's other leaves as a line under their days. While the dates can be
// changed, the first and the last day can be chosen there too. Only the look: the day count and every rule are the
// process's C# code. A step already done is drawn without this script, so page.css also stands without the calendar.

const LANGUAGE = "en-GB"; // the language this page is written in
const MONTHS = 2; // shown side by side (page.css shows one where there is no room for two)

// This function runs again each time a value changes; what follows is kept while the page is open.
let month = null; // the first month shown, "2026-12"
let lastStart = null; // the start date it was last chosen for
let otherLeaves = null; // the person's other leaves, asked for once

/** @param {import("../../../../App.Sdk/web/bpm-page").BpmPage} page */
export default function (page) {
  const place = page.root.querySelector("[data-leave-calendar]");
  const from = page.field("StartDate");
  const to = page.field("EndDate");
  if (!place || !from || !to) return;

  const canChoose = page.canAct && [from, to].every((f) => f.element.querySelector("input")?.readOnly === false);
  const state = canChoose ? "writing" : String(page.field("Outcome")?.value || "waiting").toLowerCase();
  page.root.dataset.leave = state; // page.css: the colour of the band and of the outcome

  let others = [];
  const months = element("div", "leave-months");
  const notes = element("div", "leave-notes");
  place.replaceChildren(turnButton(-1, "Previous month", draw), turnButton(1, "Next month", draw), months, notes);
  page.on("change", draw);
  draw();

  otherLeaves ??= page.command("myLeaves").catch(() => []); // the list below says why it could not be read
  void otherLeaves.then((rows) => {
    others = rows.filter((leave) => leave.outcome.tone !== "stopped"); // rejected and cancelled ones take no days
    draw();
  });

  function draw() {
    const start = dayOf(from);
    const end = dayOf(to);
    const leave = { start, end: end ?? start };
    showMonthOf(start);
    const shown = Array.from({ length: MONTHS }, (_, i) => addMonths(month, i));
    months.replaceChildren(...shown.map((m) => drawMonth(m, leave, others, canChoose ? choose : null)));
    const inSight = others.filter((o) => o.start.slice(0, 7) <= shown.at(-1) && o.end.slice(0, 7) >= shown[0]);
    notes.replaceChildren(...drawNotes(canChoose, start, end, inSight));
  }

  // The first click is the first day, the next one the last; a click before the first day, or once both are there, starts again.
  function choose(day) {
    const start = dayOf(from);
    if (start && !dayOf(to) && day >= start) {
      to.value = day;
      return;
    }
    to.value = null;
    lastStart = day; // chosen in sight: the months stay
    from.value = day;
  }
}

// A start date typed in its box brings its month (first, since a phone shows one); otherwise the months stay where the
// person left them.
function showMonthOf(start) {
  if (month === null || (start && start !== lastStart)) month = (start ?? today()).slice(0, 7);
  lastStart = start;
}

function turnButton(by, name, draw) {
  const button = element("button", `leave-turn ${by < 0 ? "is-back" : "is-on"}`, by < 0 ? "\u2039" : "\u203a");
  button.type = "button";
  button.setAttribute("aria-label", name);
  button.addEventListener("click", () => {
    month = addMonths(month, by);
    draw();
  });
  return button;
}

// choose: what a click on a day does (null: the dates cannot be changed here). The date boxes are the keyboard's way, so the
// days are not stops for the Tab key.
function drawMonth(shown, leave, others, choose) {
  const box = element("div", "leave-month");
  box.append(element("p", "leave-month-name", say(`${shown}-01`, { month: "long", year: "numeric" })));
  const days = element("div", "leave-days");
  for (let i = 1; i <= 7; i++) days.append(element("span", "leave-weekday", say(`2024-01-0${i}`, { weekday: "short" }))); // 1 January 2024 was a Monday

  const [year, monthNumber] = shown.split("-").map(Number);
  const length = new Date(Date.UTC(year, monthNumber, 0)).getUTCDate();
  for (let number = 1; number <= length; number++) {
    const day = `${shown}-${String(number).padStart(2, "0")}`;
    const other = others.find((o) => o.start <= day && day <= o.end);
    const cell = element(choose ? "button" : "span", "leave-day", String(number));
    const weekday = (dateOf(day).getUTCDay() + 6) % 7; // Monday 0
    if (number === 1) cell.style.gridColumnStart = String(weekday + 1);
    cell.classList.toggle("is-weekend", weekday > 4);
    cell.classList.toggle("is-today", day === today());
    cell.classList.toggle("is-taken", Boolean(leave.start) && leave.start <= day && day <= leave.end);
    cell.classList.toggle("is-first", day === leave.start && leave.start <= leave.end);
    cell.classList.toggle("is-last", day === leave.end && leave.start <= leave.end);
    if (other) {
      cell.dataset.other = other.outcome.tone;
      cell.title = `${other.type}, ${other.outcome.text.toLowerCase()} (No. ${other.no})`;
    }
    if (choose) {
      cell.type = "button";
      cell.tabIndex = -1;
      cell.setAttribute("aria-label", say(day, { weekday: "long", day: "numeric", month: "long", year: "numeric" }));
      cell.addEventListener("click", () => choose(day));
    }
    days.append(cell);
  }
  box.append(days);
  return box;
}

// Under the months: what to choose next, and what the lines under the days are (only the kinds in sight).
function drawNotes(canChoose, start, end, others) {
  const notes = [];
  if (canChoose && !start) notes.push(element("p", "leave-hint", "Choose the first day of the leave."));
  else if (canChoose && !end) notes.push(element("p", "leave-hint", "Now choose the last day."));
  for (const [tone, words] of [["done", "Other leave, accepted"], ["waiting", "Other leave, waiting"]]) {
    if (!others.some((o) => o.outcome.tone === tone)) continue;
    const note = element("p", "leave-key", words);
    note.dataset.other = tone;
    notes.push(note);
  }
  return notes;
}

// Days are "yyyy-MM-dd" and months "yyyy-MM", as the date fields hold them: in that shape they compare in order. A year still
// being typed ("0002-...") is no day yet.
function dayOf(field) {
  return /^[12]\d{3}-\d\d-\d\d$/.test(field.value ?? "") ? field.value : null;
}

function dateOf(day) {
  return new Date(`${day}T00:00:00Z`);
}

function addMonths(shown, count) {
  const [year, number] = shown.split("-").map(Number);
  return new Date(Date.UTC(year, number - 1 + count, 1)).toISOString().slice(0, 7);
}

function today() {
  const now = new Date();
  return new Date(Date.UTC(now.getFullYear(), now.getMonth(), now.getDate())).toISOString().slice(0, 10);
}

function say(day, parts) {
  return dateOf(day).toLocaleDateString(LANGUAGE, { ...parts, timeZone: "UTC" });
}

function element(tag, className, text = "") {
  const node = document.createElement(tag);
  node.className = className;
  node.textContent = text;
  return node;
}
