// The alerts on every page (user decisions 2026-10-15 and 2026-10-27): the menu's badges and, once the person allowed
// them, browser notifications. Chat: the backend counts the unread direct messages and messages that mention the
// person, and says whether anything else is unread (GET api/Chat/Badge); a notification for each message the backend
// says is for them ("notify": a direct message, a mention, a reply in their thread), unless that conversation is on the
// screen. Notifications (the work tracker; no page of their own): how many came since the person last looked (GET
// api/Notifications/Badge), on the person's picture at the top right; the list its menu's Notifications row opens
// (<bpm-notices>, under the picture, on every page; user decision 2026-10-31); and each new
// one ("notice": a ticket given to them, a mention, a comment on their ticket) - a note in the screen's corner while the
// page is in front, the browser's notification while it is not. All follow the live connection; nothing is decided here.
import { getChatBadge, getNotice } from "./api/chat.js";
import { getNotificationBadge } from "./api/notifications.js";
import { onNews, onReopened } from "./api/realtime.js";
import type { News } from "./api/realtime.js";
import type { ChatNoticeDto } from "./api/types.js";
import type { AppSidebar } from "./components/app-sidebar.js";
import type { UserMenu } from "./components/user-menu.js";
import { channelLabel, isOneToOne } from "./components/message-list.js";
import { noticeLink, noticeText, noticeTitle } from "./components/notice-panel.js";
import type { NoticePanel } from "./components/notice-panel.js";
import { getCurrentUserId } from "./session.js";
import { t } from "./i18n.js";

// Several news in a row ask for a badge once.
const BADGE_AFTER_MS = 800;
// The news after which the chat's badge may be different.
const BADGE_NEWS = ["message.added", "message.changed", "channel.read", "channel.changed"];

let menu: AppSidebar | null = null;
let account: UserMenu | null = null;
let notices: NoticePanel | null = null;
let watching = false;
let badgeTimer = 0;
let noticeTimer = 0;
let onScreen: string | null = null;
let lastNotice: string | null = null; // the notification this tab told of last

/** Starts the badges and the notifications for the signed-in person. */
export function watchAlerts(sidebar: AppSidebar | null, userMenu: UserMenu): void {
  menu = sidebar;
  account = userMenu;
  // The user menu's Notifications row opens the list over whatever page this is.
  account.addEventListener("notices", () => panel().toggle());
  showLeftNote();
  // Back on a page the browser kept as it was (its lists from before): read again, so what was saved shows, and the note.
  window.addEventListener("pageshow", (event) => {
    if (event.persisted && takeNote(false) !== null) location.reload();
  });
  start();
}

// A short word one page leaves for the next this tab opens ("Saved." when a record form went back to its list; task.ts).
const NOTE_KEY = "bpm.note";

/** Leaves a word for the next page this tab shows, in its corner (once). */
export function leaveNote(text: string): void {
  try {
    sessionStorage.setItem(NOTE_KEY, text);
  } catch {
    // storage unavailable: the page goes on without the word
  }
}

function takeNote(remove = true): string | null {
  try {
    const text = sessionStorage.getItem(NOTE_KEY);
    if (remove) sessionStorage.removeItem(NOTE_KEY);
    return text;
  } catch {
    return null;
  }
}

function showLeftNote(): void {
  const text = takeNote();
  if (text) panel().say(text);
}

/** The chat page says which conversation is on the screen (null: none): its messages notify nobody while it is seen. */
export function showingConversation(channelId: string | null): void {
  onScreen = channelId;
}

/** Whether the browser can still be asked to allow notifications. */
export function canAskForNotifications(): boolean {
  return "Notification" in window && Notification.permission === "default";
}

/** Asks the browser (only a click may ask). */
export async function askForNotifications(): Promise<void> {
  if ("Notification" in window) await Notification.requestPermission();
}

// The notifications' panel, made the first time it is needed (one per page).
function panel(): NoticePanel {
  if (notices === null) {
    notices = document.createElement("bpm-notices");
    notices.askable = canAskForNotifications;
    notices.ask = askForNotifications;
    document.body.append(notices);
  }
  return notices;
}

function start(): void {
  if (watching || getCurrentUserId() === null) return;
  watching = true;
  for (const type of BADGE_NEWS) onNews(type, refreshBadgeSoon);
  onNews("notify", (data) => void notify(data));
  onNews("notice", () => {
    window.clearTimeout(noticeTimer);
    noticeTimer = window.setTimeout(() => void refreshNotices(true), BADGE_AFTER_MS);
  });
  onNews("notice.read", () => void refreshNotices(false));
  onReopened(() => {
    refreshBadgeSoon();
    void refreshNotices(false);
  });
  void refreshBadge();
  void refreshNotices(false);
}

async function refreshBadge(): Promise<void> {
  if (menu === null || getCurrentUserId() === null) return;
  try {
    menu.chatBadge = await getChatBadge();
  } catch {
    // the next news asks again
  }
}

function refreshBadgeSoon(): void {
  window.clearTimeout(badgeTimer);
  badgeTimer = window.setTimeout(() => void refreshBadge(), BADGE_AFTER_MS);
}

// The Notifications badge; after a "notice", the latest unread one told of once by this tab: on the screen while the
// page is in front, by the browser while it is not.
async function refreshNotices(alert: boolean): Promise<void> {
  if (getCurrentUserId() === null) return;
  try {
    const badge = await getNotificationBadge();
    if (account !== null) account.noticeBadge = badge;
    const latest = badge.latest;
    if (!alert || !latest?.id || latest.id === lastNotice) return;
    lastNotice = latest.id;
    if (document.visibilityState === "visible") {
      panel().arrived(latest);
      return;
    }
    if (!canNotify()) return;
    // One notification for each, however many tabs are open (the same tag replaces it).
    const note = new Notification(noticeTitle(latest), { body: noticeText(latest), tag: latest.id });
    note.addEventListener("click", () => {
      window.focus();
      note.close();
      location.href = noticeLink(latest);
    });
  } catch {
    // the next news asks again
  }
}

function canNotify(): boolean {
  return "Notification" in window && Notification.permission === "granted";
}

async function notify(data: News): Promise<void> {
  const id = data["id"];
  if (typeof id !== "string" || !canNotify()) return;
  if (document.visibilityState === "visible" && data["channelId"] === onScreen) return; // it is on the screen
  try {
    const notice = await getNotice(id);
    // One notification per message, however many tabs are open (the same tag replaces it).
    const note = new Notification(titleOf(notice), { body: notice.text ?? "", tag: id });
    note.addEventListener("click", () => {
      window.focus();
      note.close();
      location.href = linkOf(notice);
    });
  } catch {
    // removed meanwhile, or no longer theirs to see
  }
}

function titleOf(notice: ChatNoticeDto): string {
  const author = notice.authorName ?? "";
  const title = isOneToOne(notice.channelKind) ? author
    : t("alerts.authorIn", { author, channel: channelLabel(notice.channelKind, notice.channelName) });
  return notice.parentId ? t("alerts.inThread", { title }) : title;
}

// The chat opened at the message (a reply: its thread open, at the reply).
function linkOf(notice: ChatNoticeDto): string {
  const query = new URLSearchParams({ channel: notice.channelId ?? "", around: String(notice.openAt ?? 0) });
  if (notice.parentId) {
    query.set("thread", notice.parentId);
    query.set("reply", String(notice.number ?? 0));
  }
  return `chat.html?${query.toString()}`;
}
