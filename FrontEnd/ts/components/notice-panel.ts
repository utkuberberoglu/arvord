// <bpm-notices> - the notifications on the screen the person is on (user decision 2026-10-27: no page of their own;
// Sally): a panel that opens under the person's picture at the top right (its menu's Notifications row; 2026-10-31) - the
// latest first, each one who, what happened,
// on which ticket, the start of the text and when, the ones since the last look standing out; "Show older" - and, when
// a new one comes while the page is in front, a short note in the screen's corner (a click opens the ticket; it goes by
// itself). Opening the panel reads them (PUT Read), so the menu's badge goes. What they are is the backend's; how one is
// worded is here, once, for the panel, the note and the browser's notification (alerts.ts).
import { getNotifications, readNotifications } from "../api/notifications.js";
import type { NotificationDto } from "../api/types.js";
import { avatar, errorText, formatDate, textElement } from "../dom.js";
import { t } from "../i18n.js";

// How long a note stays in the corner.
const TOAST_MS = 6000;

/** What a notification says happened: "Ayşe Kaya assigned you ERP-12". */
export function noticeTitle(notice: NotificationDto): string {
  const who = notice.actorName ?? t("noticePanel.someone");
  const key = notice.ticketKey ?? "";
  switch (notice.kind) {
    case "Assigned": return t("noticePanel.assigned", { who, key });
    case "Mentioned": return t("noticePanel.mentioned", { who, key });
    case "Moved": return t("noticePanel.moved", { who, key });
    case "Changed": return t("noticePanel.changed", { who, key });
    default: return t("noticePanel.commented", { who, key });
  }
}

/** Under the title: the ticket and the start of the text. */
export function noticeText(notice: NotificationDto): string {
  return [notice.ticketTitle, notice.text].filter(Boolean).join(" — ");
}

/** Where a notification opens: the ticket, at the comment it is about. */
export function noticeLink(notice: NotificationDto): string {
  const page = `ticket.html?key=${encodeURIComponent(notice.ticketKey ?? "")}`;
  return notice.commentId ? `${page}#comment-${notice.commentId}` : page;
}

export class NoticePanel extends HTMLElement {
  #shown: NotificationDto[] = [];
  #hasOlder = false;
  #loading = false;
  readonly #panel = part("section", "notice-panel");
  readonly #list = part("ul", "notice-list");
  readonly #empty = textElement("p", t("noticePanel.empty"), "notice-empty");
  readonly #older = textElement("button", t("noticePanel.showOlder"), "btn-secondary");
  readonly #note = textElement("p", "", "notice-problem");
  readonly #ask = textElement("button", t("noticePanel.turnOn"), "btn-link");
  readonly #toasts = part("div", "notice-toasts");
  /** Whether the browser may still be asked, and how (alerts.ts: only a click may ask). */
  askable: () => boolean = () => false;
  ask: () => Promise<void> = async () => {};

  connectedCallback(): void {
    if (this.childElementCount > 0) return;
    this.#panel.hidden = true;
    this.#panel.setAttribute("role", "dialog");
    this.#panel.setAttribute("aria-label", t("userMenu.notifications"));
    const head = part("header", "notice-head");
    const close = textElement("button", "×", "notice-close");
    close.type = "button";
    close.setAttribute("aria-label", t("noticePanel.close"));
    close.addEventListener("click", () => this.close());
    head.append(textElement("h2", t("userMenu.notifications")), close);
    this.#ask.type = "button";
    this.#ask.addEventListener("click", async () => {
      await this.ask();
      this.#ask.hidden = !this.askable();
    });
    this.#older.type = "button";
    this.#older.addEventListener("click", () => void this.loadOlder());
    const more = part("div", "notice-more");
    more.append(this.#older);
    this.#panel.append(head, this.#ask, this.#note, this.#list, this.#empty, more);
    this.#toasts.setAttribute("role", "status");
    this.#toasts.setAttribute("aria-live", "polite");
    this.append(this.#panel, this.#toasts);
    this.#panel.addEventListener("keydown", (event) => {
      if (event.key === "Escape") this.close();
    });
    // A click anywhere else closes it (the Notifications row toggles it itself).
    document.addEventListener("click", (event) => {
      if (this.isOpen && event.target instanceof Node && !this.contains(event.target) && !(event.target instanceof Element && event.target.closest("[data-notices]"))) {
        this.close();
      }
    });
  }

  get isOpen(): boolean {
    return !this.#panel.hidden;
  }

  toggle(): void {
    if (this.isOpen) this.close();
    else void this.open();
  }

  async open(): Promise<void> {
    this.#panel.hidden = false;
    this.#ask.hidden = !this.askable();
    this.#toasts.replaceChildren(); // what the notes said is in the list now
    await this.load();
    this.#panel.querySelector<HTMLElement>(".notice-link, .notice-close")?.focus();
  }

  close(): void {
    this.#panel.hidden = true;
  }

  /** A new one came: the list again when it is open (and read), else a note in the corner. */
  arrived(latest: NotificationDto): void {
    if (this.isOpen) void this.load();
    else this.toast(latest);
  }

  /** A short word of the page's own in the same corner ("Saved."), gone by itself. */
  say(text: string): void {
    const note = part("div", "notice-toast");
    const close = textElement("button", "×", "notice-close");
    close.type = "button";
    close.setAttribute("aria-label", t("noticePanel.dismiss"));
    close.addEventListener("click", () => note.remove());
    note.append(textElement("p", text, "notice-toast-text"), close);
    this.#toasts.append(note);
    window.setTimeout(() => note.remove(), TOAST_MS);
  }

  private async load(): Promise<void> {
    if (this.#loading) return;
    this.#loading = true;
    this.#note.hidden = true;
    try {
      const page = await getNotifications();
      this.#shown = page.items ?? [];
      this.#hasOlder = page.hasOlder ?? false;
      this.draw();
      if (this.#shown.some((n) => n.isUnread)) await readNotifications();
    } catch (error) {
      this.#note.textContent = errorText(error);
      this.#note.hidden = false;
    } finally {
      this.#loading = false;
    }
  }

  private async loadOlder(): Promise<void> {
    const last = this.#shown.at(-1);
    if (!last?.at) return;
    this.#older.disabled = true;
    try {
      const page = await getNotifications(last.at);
      this.#shown = [...this.#shown, ...(page.items ?? [])];
      this.#hasOlder = page.hasOlder ?? false;
      this.draw();
    } catch (error) {
      this.#note.textContent = errorText(error);
      this.#note.hidden = false;
    } finally {
      this.#older.disabled = false;
    }
  }

  private draw(): void {
    this.#list.replaceChildren(...this.#shown.map(row));
    this.#list.hidden = this.#shown.length === 0;
    this.#empty.hidden = this.#shown.length > 0;
    this.#older.hidden = !this.#hasOlder;
  }

  private toast(notice: NotificationDto): void {
    const note = part("div", "notice-toast");
    const link = document.createElement("a");
    link.className = "notice-toast-link";
    link.href = noticeLink(notice);
    const body = part("div", "notice-body");
    body.append(textElement("p", noticeTitle(notice), "notice-title"), textElement("p", noticeText(notice), "notice-text"));
    link.append(avatar(notice.actorName, notice.actorId), body);
    const close = textElement("button", "×", "notice-close");
    close.type = "button";
    close.setAttribute("aria-label", t("noticePanel.dismiss"));
    close.addEventListener("click", () => note.remove());
    note.append(link, close);
    this.#toasts.append(note);
    window.setTimeout(() => note.remove(), TOAST_MS);
  }
}

// One notification in the panel: the row is the ticket's link.
function row(notice: NotificationDto): HTMLLIElement {
  const item = document.createElement("li");
  item.className = "notice";
  item.dataset["kind"] = notice.kind ?? "";
  if (notice.isUnread) item.classList.add("is-unread");
  const link = document.createElement("a");
  link.className = "notice-link";
  link.href = noticeLink(notice);
  const body = part("div", "notice-body");
  const title = textElement("p", noticeTitle(notice), "notice-title");
  if (notice.isUnread) title.prepend(textElement("span", `${t("noticePanel.new")}: `, "visually-hidden"));
  body.append(title, textElement("p", [notice.ticketTitle, notice.projectName].filter(Boolean).join(" · "), "notice-ticket"));
  if (notice.text) body.append(textElement("p", notice.text, "notice-text"));
  const when = textElement("time", formatDate(notice.at), "notice-when");
  when.dateTime = notice.at ?? "";
  link.append(avatar(notice.actorName, notice.actorId), body, when);
  item.append(link);
  return item;
}

function part<K extends keyof HTMLElementTagNameMap>(tag: K, className: string): HTMLElementTagNameMap[K] {
  const element = document.createElement(tag);
  element.className = className;
  return element;
}

customElements.define("bpm-notices", NoticePanel);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-notices": NoticePanel;
  }
}
