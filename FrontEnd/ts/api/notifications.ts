// The caller's notifications (api/Notifications): a ticket given to them, a mention, a comment on their ticket - the
// latest first -, the menu's badge, and "read" (the page was opened). What they are is the backend's.
import { get, put } from "./http.js";
import type { NotificationBadgeDto, NotificationsDto } from "./types.js";

/** A page of them; before: the ones older than that moment (the last one's at). */
export function getNotifications(before?: string | null): Promise<NotificationsDto> {
  return get<NotificationsDto>(before ? `Notifications?before=${encodeURIComponent(before)}` : "Notifications");
}

export function getNotificationBadge(): Promise<NotificationBadgeDto> {
  return get<NotificationBadgeDto>("Notifications/Badge");
}

/** The ones until now are read. */
export function readNotifications(): Promise<NotificationBadgeDto> {
  return put<NotificationBadgeDto>("Notifications/Read", {});
}
