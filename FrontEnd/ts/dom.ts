// Small DOM helpers shared by screens. User-facing text is written in English and shown in the screens' language (i18n.ts).
import { ApiError } from "./api/http.js";
import { locale, t, translate, type TextKey } from "./i18n.js";
import type { ProcessStateDto } from "./api/types.js";

const dateFormat = new Intl.DateTimeFormat(locale(), { dateStyle: "short", timeStyle: "short" });
const dayFormat = new Intl.DateTimeFormat(locale(), { day: "numeric", month: "short", year: "numeric" });
const dayTimeFormat = new Intl.DateTimeFormat(locale(), { day: "numeric", month: "short", year: "numeric", hour: "2-digit", minute: "2-digit" });
const timeOfDay = new Intl.DateTimeFormat(locale(), { hour: "2-digit", minute: "2-digit" });

export function element<T extends HTMLElement = HTMLElement>(id: string): T {
  const found = document.getElementById(id);
  if (found === null) {
    throw new Error(`#${id} element not found`);
  }
  return found as T;
}

/** A link to another page of the app (its text is plain text). */
export function pageLink(href: string, name: string | null | undefined): HTMLAnchorElement {
  const link = document.createElement("a");
  link.href = href;
  link.textContent = name ?? "";
  return link;
}

export function textElement<K extends keyof HTMLElementTagNameMap>(
  tag: K,
  text: string,
  className = "",
): HTMLElementTagNameMap[K] {
  const el = document.createElement(tag);
  el.textContent = text;
  if (className !== "") {
    el.className = className;
  }
  return el;
}

/**
 * Plain text with its web addresses as links: text nodes and anchors only (nothing is read as HTML); the line breaks
 * stay for the element's white-space to show. A sentence's last mark after an address is not part of it.
 */
export function linkedText(text: string): DocumentFragment {
  const fragment = document.createDocumentFragment();
  let last = 0;
  for (const match of text.matchAll(/\bhttps?:\/\/[^\s<>"']+/gi)) {
    const start = match.index ?? 0;
    const address = match[0].replace(/[.,;:!?)\]]+$/, "");
    fragment.append(text.slice(last, start));
    const link = document.createElement("a");
    link.href = address;
    link.textContent = address;
    link.target = "_blank";
    link.rel = "noopener noreferrer";
    fragment.append(link);
    last = start + address.length;
  }
  fragment.append(text.slice(last));
  return fragment;
}

/** The element marked data-cell="name" in a cloned template (a table row's cell, a block's part). */
export function cell<T extends HTMLElement = HTMLTableCellElement>(row: ParentNode, name: string): T {
  const found = row.querySelector<T>(`[data-cell="${name}"]`);
  if (found === null) {
    throw new Error(`Row template is missing cell "${name}"`);
  }
  return found;
}

export function cloneRow(templateId: string): HTMLTableRowElement {
  const template = element<HTMLTemplateElement>(templateId);
  const row = template.content.firstElementChild!.cloneNode(true) as HTMLTableRowElement;
  translate(row); // a template's marked texts (the page's translate() does not reach inside a <template>)
  return row;
}

export function formatDate(value: string | null | undefined): string {
  return value ? dateFormat.format(new Date(value)) : "—";
}

/** A moment's day in the viewer's own clock ("28 Nov 2026"), or "—"; formatDate gives its time too. */
export function formatMomentDay(value: string | null | undefined): string {
  return value ? dayFormat.format(new Date(value)) : "—";
}

/**
 * A moment in a list read top to bottom (the flow page's step history, its When column; Sally, 2026-12-02): the day once -
 * its day and time ("2 Dec 2026, 14:08") on the first row of a day, then the time alone ("14:11") while the rows stay on the
 * day of the row above (above: that row's moment). The viewer's own clock; "—" without one.
 */
export function listMoment(value: string | null | undefined, above?: string | null): string {
  if (!value) return "—";
  const when = new Date(value);
  return above && new Date(above).toDateString() === when.toDateString() ? timeOfDay.format(when) : dayTimeFormat.format(when);
}

/** A day without a time ("20 Oct 2026") from a "yyyy-MM-dd" value, or "—". */
export function formatDay(value: string | null | undefined): string {
  if (!value) return "—";
  const [year, month, day] = value.slice(0, 10).split("-").map(Number);
  return dayFormat.format(new Date(year ?? 0, (month ?? 1) - 1, day ?? 1));
}

/**
 * A stored moment (a "Date & time" field: UTC, "2026-11-28T06:30:00Z") as a date-and-time box takes it: the viewer's own
 * clock, "2026-11-28T09:30" (user request 2026-11-28, hourly leave); "" when there is none or it cannot be read.
 */
export function toLocalInput(value: unknown): string {
  if (typeof value !== "string" || value.trim() === "") return "";
  const when = new Date(value);
  if (Number.isNaN(when.getTime())) return "";
  const two = (n: number): string => String(n).padStart(2, "0");
  return `${when.getFullYear()}-${two(when.getMonth() + 1)}-${two(when.getDate())}T${two(when.getHours())}:${two(when.getMinutes())}`;
}

/** What a date-and-time box holds (the viewer's own clock) as the moment stored: UTC, "2026-11-28T06:30:00Z"; null when empty. */
export function fromLocalInput(value: string): string | null {
  if (value.trim() === "") return null;
  const when = new Date(value); // a date and time without a zone is the viewer's own clock
  return Number.isNaN(when.getTime()) ? null : when.toISOString().replace(/\.\d{3}Z$/, "Z");
}

/** A person shown as their initials (first and last name's first letters): "Ayşe Kaya" → "AK". */
export function initials(name: string | null | undefined): string {
  const words = (name ?? "").trim().split(/\s+/).filter((w) => w !== "");
  const first = words[0]?.[0] ?? "";
  const last = words.length > 1 ? words[words.length - 1]?.[0] ?? "" : "";
  return (first + last).toLocaleUpperCase();
}

// Puts a person's picture on their avatar - main.ts gives it (api/people.ts → paintPhoto); none until then.
let paintPhoto: (badge: HTMLElement) => void = () => {};

/** How avatars get their pictures (main.ts, once). */
export function usePhotos(paint: (badge: HTMLElement) => void): void {
  paintPhoto = paint;
}

// The boxes with a calendar or a clock of the browser's own.
const PICKER_TYPES = new Set(["date", "time", "datetime-local", "month", "week"]);

/**
 * A click anywhere on a date or time box opens its calendar (or clock), not only its small icon at the end - Chrome
 * opens it only from the icon (user decision 2026-11-15). One listener for the whole page, so every such box is covered,
 * also the ones a screen or a process page makes later (main.ts, once).
 */
export function openPickersOnClick(): void {
  document.addEventListener("click", (event) => {
    const input = event.target;
    if (!(input instanceof HTMLInputElement) || !PICKER_TYPES.has(input.type)) return;
    try {
      input.showPicker();
    } catch {
      // Read-only, disabled, or no picker in this browser: the box stays as it is and still takes typing.
    }
  });
}

/**
 * A round badge with a person's initials - their picture over them when they have one (userId: who; user decision
 * 2026-10-29) -; the full name is its title. Nobody: a dash.
 */
export function avatar(name: string | null | undefined, userId?: string | null): HTMLElement {
  const badge = textElement("span", name ? initials(name) : "—", name ? "avatar" : "avatar is-nobody");
  badge.title = name ?? t("dom.nobody");
  if (name) badge.dataset["tone"] = toneOf(userId ?? name);
  if (userId) {
    badge.dataset["user"] = userId;
    paintPhoto(badge);
  }
  return badge;
}

/** A ticket's priority: its name (the company's), coloured by its level - 1 the most important … 5 (the backend's PriorityLevel). */
export function priorityChip(name: string, level: number | null | undefined): HTMLElement {
  const chip = textElement("span", name, "ticket-priority");
  if (level) chip.dataset["level"] = String(level);
  return chip;
}

// One of the avatars' colours (--avatar-1 … --avatar-6 in tokens.css), always the same for the same person.
const AVATAR_TONES = 6;

function toneOf(key: string): string {
  let hash = 0;
  for (const c of key) hash = (hash * 31 + c.charCodeAt(0)) | 0;
  return String((Math.abs(hash) % AVATAR_TONES) + 1);
}

// A person's status as people read it (the user menu's words); another value is shown as it came.
const STATUS_WORDS: Readonly<Record<string, TextKey>> = {
  Available: "userMenu.available",
  Busy: "userMenu.busy",
  Away: "userMenu.away",
};

/** The person's status as a dot on their initials (Available, Busy, Away; nothing or "Offline": no dot). */
export function withStatus(badge: HTMLElement, status: string | null | undefined): HTMLElement {
  if (status && status !== "Offline") {
    badge.dataset["status"] = status;
    const word = STATUS_WORDS[status];
    badge.title = `${badge.title} · ${word ? t(word) : status}`;
  }
  return badge;
}

/**
 * People to filter by, each a button with their initials; the chosen one is pressed, and choosing it again clears
 * it (choose gets "" then). The board and the backlog show the same row.
 */
export function personFilter(
  people: readonly { id?: string; name?: string | null }[],
  chosen: string,
  choose: (id: string) => void,
): HTMLButtonElement[] {
  return people.map((p) => {
    const id = p.id ?? "";
    const button = document.createElement("button");
    button.type = "button";
    button.setAttribute("aria-pressed", String(chosen === id));
    button.setAttribute("aria-label", t("dom.onlyTickets", { name: p.name ?? "" }));
    button.append(avatar(p.name, id));
    button.addEventListener("click", () => choose(chosen === id ? "" : id));
    return button;
  });
}

/** Where something dragged lands in a list: between two of its items (either may be missing). */
export interface DropSpot {
  above: HTMLElement | null;
  below: HTMLElement | null;
}

/**
 * The spot under the pointer in a top-to-bottom list (its items as they are seen, without the dragged one): before
 * the first item whose middle is under the pointer, else after the last.
 */
export function dropSpot(items: readonly HTMLElement[], y: number): DropSpot {
  const index = items.findIndex((item) => {
    const box = item.getBoundingClientRect();
    return y < box.top + box.height / 2;
  });
  return index === -1
    ? { above: items[items.length - 1] ?? null, below: null }
    : { above: items[index - 1] ?? null, below: items[index] ?? null };
}

/** An entry of a pop-up menu: what it says and what choosing it does. */
export interface MenuEntry {
  label: string;
  run: () => void;
}

/**
 * Shows a pop-up menu (a hidden .context-menu element of the page) at a point, kept inside the window. Choosing an
 * entry closes the menu and runs it; a click outside it or Escape closes it (wired once per menu).
 */
export function showMenu(menu: HTMLElement, x: number, y: number, entries: readonly MenuEntry[]): void {
  if (menu.dataset["wired"] === undefined) {
    menu.dataset["wired"] = "";
    document.addEventListener("pointerdown", (event) => {
      if (!menu.hidden && !(event.target instanceof Node && menu.contains(event.target))) menu.hidden = true;
    });
    document.addEventListener("keydown", (event) => {
      if (event.key === "Escape") menu.hidden = true;
    });
  }
  menu.replaceChildren(...entries.map((entry) => {
    const button = textElement("button", entry.label);
    button.type = "button";
    button.setAttribute("role", "menuitem");
    button.addEventListener("click", () => {
      menu.hidden = true;
      entry.run();
    });
    return button;
  }));
  menu.hidden = false;
  const box = menu.getBoundingClientRect();
  menu.style.left = `${Math.max(0, Math.min(x, window.innerWidth - box.width - 8))}px`;
  menu.style.top = `${Math.max(0, Math.min(y, window.innerHeight - box.height - 8))}px`;
  menu.querySelector("button")?.focus();
}

/** A waiting step's timer (the backend's StepTimer): its fields on every DTO that shows a waiting step. */
export interface StepTimerFields {
  timerAt?: string | null;
  timerAction?: string | null;
  timerProblem?: string | null;
}

/**
 * A waiting step's timer as one phrase, the one place for it (user decision 2026-10-07: it replaced "due" and
 * "overdue"): "⏱ Approve at 12 Oct 2026, 14:00", why it could not act, or "—". Red when it could not act.
 */
export function showTimer(target: HTMLElement, step: StepTimerFields): void {
  target.textContent = timerPhrase(step) ?? "—";
  target.classList.toggle("is-overdue", Boolean(step.timerProblem));
}

/** The timer phrase alone (null: the step has no timer). */
export function timerPhrase(step: StepTimerFields): string | null {
  return step.timerProblem
    ? `⏱ ${t("timer.couldNotAct", { problem: step.timerProblem })}`
    : step.timerAt ? `⏱ ${t("timer.actionAt", { action: step.timerAction ?? t("timer.auto"), moment: formatDate(step.timerAt) })}` : null;
}

/**
 * A waiting step's timer as a chip (none without a timer): amber while it counts, red when it could not act. Home's rows
 * and the flow page's step history (its Timer column).
 */
export function timerChip(step: StepTimerFields): HTMLElement | null {
  const phrase = timerPhrase(step);
  if (!phrase) return null;
  const chip = textElement("span", phrase, "list-row-timer");
  chip.classList.toggle("is-overdue", Boolean(step.timerProblem));
  return chip;
}

/**
 * One row of a list of rows (`ul.list-rows`: Home's lists; components.css "List rows"): the whole row is a link to its
 * page; what it is on the first line (title), the facts on the lines under it, at its end what tells its state - a timer
 * or a status.
 */
export function listRow(href: string, lead: HTMLElement | null, title: (Node | string)[], facts: HTMLElement[],
  end: HTMLElement | null): HTMLLIElement {
  const item = document.createElement("li");
  const link = document.createElement("a");
  link.className = "list-row";
  link.href = href;
  const body = textElement("span", "", "list-row-body");
  const first = textElement("span", "", "list-row-title");
  first.append(...title);
  body.append(first, ...facts);
  link.append(...(lead ? [lead] : []), body, ...(end ? [end] : []));
  item.append(link);
  return item;
}

/** A line of facts under a list row's title: its parts apart by " · " (empty parts left out). */
export function listFacts(...parts: (string | null | undefined)[]): HTMLElement {
  return textElement("span", parts.filter(Boolean).join(" · "), "list-row-meta");
}

/**
 * A timer's time in hours and minutes - the one way it is set and read (user decision 2026-10-07: hours, not days;
 * the smallest unit is a minute, the time is stored as minutes). Short "24h", "1h 30m", "45m"; long "24 hours",
 * "1 hour 30 minutes".
 */
export function durationText(minutes: number, short = false): string {
  const hours = Math.floor(minutes / 60);
  const rest = minutes % 60;
  const part = (n: number, one: TextKey, many: TextKey, s: TextKey): string | null =>
    n === 0 ? null : t(short ? s : n === 1 ? one : many, { n });
  return [part(hours, "dom.hourOne", "dom.hourMany", "dom.hoursShort"), part(rest, "dom.minuteOne", "dom.minuteMany", "dom.minutesShort")]
    .filter(Boolean).join(" ") || t(short ? "dom.minutesShort" : "dom.minuteMany", { n: 0 });
}

/** A file's size as people read it: "820 B", "14 KB", "2.3 MB" (an attachment in chat or on a ticket). */
export function sizeText(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${Math.round(bytes / 1024)} KB`;
  return `${(bytes / 1024 / 1024).toFixed(1)} MB`;
}

/** The mark on a file's card: its extension in capitals ("PDF", "XLSX"), or "FILE" (a ticket's attachment, a form's file). */
export function fileMark(name: string | null | undefined): string {
  const dot = (name ?? "").lastIndexOf(".");
  const extension = dot > 0 ? (name ?? "").slice(dot + 1) : "";
  return extension.length > 0 && extension.length <= 5 ? extension.toUpperCase() : t("dom.fileMark");
}

/** A scheduled start's fields (FlowScheduleDto) the phrase needs. */
export interface ScheduleFields {
  repeat?: string | null;
  startsAt?: string;
  onBehalfOfName?: string | null;
  actionName?: string | null;
  onNonWorkingDay?: string | null;
}

const weekday = new Intl.DateTimeFormat(locale(), { weekday: "long" });

/**
 * A scheduled start as one phrase, the one place for it (Sally, 2026-10-07): "Monthly · day 1 at 09:00 · as Gul Mudur ·
 * Send", "Weekly · Monday at 09:00 …", "Daily at 08:30 …", "Once · 1 Nov 2026, 09:00 …"; local time.
 */
export function schedulePhrase(s: ScheduleFields): string {
  const at = s.startsAt ? new Date(s.startsAt) : null;
  const time = at ? timeOfDay.format(at) : "";
  const when = !at ? s.repeat ?? ""
    : s.repeat === "Daily" ? t("dom.daily", { time })
    : s.repeat === "Weekly" ? t("dom.weekly", { day: weekday.format(at), time })
    : s.repeat === "Monthly" ? t("dom.monthly", { day: at.getDate(), time })
    : t("dom.once", { moment: formatDate(s.startsAt) });
  // A run on a day off (the business calendar): said only when it is not "at its time anyway".
  const dayOff = s.onNonWorkingDay === "NextWorkday" ? t("dom.nextWorkday")
    : s.onNonWorkingDay === "Skip" ? t("dom.skippedOnDayOff") : null;
  return [when, s.onBehalfOfName ? t("dom.as", { name: s.onBehalfOfName }) : null, s.actionName, dayOff].filter(Boolean).join(" · ");
}

/** A process's status as people read it (TemplateStatus): OnDesign, Active, Passive. */
export function statusName(status: string | null | undefined): string {
  return status === "Active" ? t("dom.active") : status === "Passive" ? t("dom.stopped") : t("dom.onDesign");
}

/**
 * A process's state as both designers show it next to its name: on design / the version new requests start
 * on / stopped; then a newer saved version an administrator has not chosen yet, and changes not saved as a
 * version. Tone: ondesign | active | passive | changed.
 */
export function designState(state: ProcessStateDto | null | undefined): { text: string; tone: string; hint: string } {
  const current = state?.currentVersion ?? "";
  const latest = state?.latestVersion;
  const status = state?.status;
  const parts = [status === "Active" ? t("dom.versionActive", { version: current })
    : status === "Passive" ? t("dom.stoppedVersion", { version: current }) : statusName(status)];
  const hints = [
    status === "Active" ? t("dom.newStartOn", { version: current })
    : status === "Passive" ? t("dom.newStopped", { version: current })
    : t("dom.notLive"),
  ];
  let tone = status === "Active" ? "active" : status === "Passive" ? "passive" : "ondesign";
  if (latest && latest !== state?.currentVersion) {
    parts.push(t("dom.versionSaved", { version: latest }));
    hints.push(t("dom.versionSavedHint", { version: latest }));
  }
  if (state?.hasUnversionedChanges) {
    parts.push(t("dom.newChanges"));
    hints.push(t("dom.newChangesHint"));
    tone = "changed";
  }
  return { text: parts.join(" · "), tone, hint: hints.join(" ") };
}

/** How a request number is written on every page ("No. 100023"); the number itself is digits only. */
export function requestNo(value: number | null | undefined): string {
  return value ? t("common.number", { number: value }) : "";
}

// A table body's click handler: a click anywhere on a row opens the row's link. The link stays the
// real target: keyboard focus, middle-click and Ctrl+click on it work as usual.
export function openRowLink(event: MouseEvent): void {
  const target = event.target instanceof Element ? event.target : null;
  if (target === null || target.closest("a") !== null) {
    return;
  }
  const link = target.closest("tr")?.querySelector("a");
  if (!link) {
    return;
  }
  // Inside the mobile app the link is the app's (app-bridge.ts handLinksToApp catches the click).
  if (document.documentElement.classList.contains("in-app")) {
    link.click();
  } else if (event.ctrlKey || event.metaKey) {
    window.open(link.href, "_blank");
  } else {
    window.location.assign(link.href);
  }
}

// Text shown to the user for a failed operation. Validation and not-found messages from the
// backend are already written for users; only server faults get a prefix.
export function errorText(error: unknown): string {
  if (error instanceof ApiError) {
    return error.status >= 500 ? t("errors.server", { status: error.status, message: error.message }) : error.message;
  }
  if (error instanceof TypeError) {
    return t("errors.unreachable");
  }
  return error instanceof Error && error.message !== "" ? error.message : t("errors.unexpected");
}

export function showError(error: unknown): void {
  const box = element("error");
  box.textContent = errorText(error);
  box.hidden = false;
}

export function hideError(): void {
  element("error").hidden = true;
}

/** A 16 px line drawing from an SVG path on a 24 grid (the menu's icons; our own, no icon library); the text beside it says what it is. */
export function lineDrawing(path: string, className: string): SVGSVGElement {
  const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
  svg.setAttribute("viewBox", "0 0 24 24");
  svg.setAttribute("class", className);
  svg.setAttribute("aria-hidden", "true");
  const line = document.createElementNS("http://www.w3.org/2000/svg", "path");
  line.setAttribute("d", path);
  svg.append(line);
  return svg;
}
