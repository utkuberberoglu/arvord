// A work tracking screen follows its project's changes (2026-11-06): when a ticket, a sprint or the board of the project
// on the screen changes - on another screen, by someone else - the backend tells it ("ticket.changed" { projectId,
// ticketId }) and the screen reads its data again through the API, as it always does. Never in the middle of something:
// while the person types in a field, drags, or a change of theirs is on its way, it waits and reads afterwards.
import { onNews, onReopened } from "./api/realtime.js";

/** The news a project's change sends (TicketNewsTypes.Changed in the backend). */
export const TICKET_CHANGED = "ticket.changed";

// Changes made together (a sprint completed moves many tickets) are read once.
const GATHER_MS = 300;
// While the person is busy, how often to look again.
const BUSY_RETRY_MS = 1_500;

/**
 * Calls reload after a change of the project the screen shows (projectId: read when the news comes, the screen knows it
 * once loaded), and after the live connection opened again (what came meanwhile is read). busy: the screen's own reasons
 * to wait (a drag, a save on its way); a focused field is always one.
 */
export function followProject(projectId: () => string | undefined, reload: () => Promise<void> | void, busy: () => boolean): void {
  let timer = 0;
  const later = (wait: number): void => {
    window.clearTimeout(timer);
    timer = window.setTimeout(() => {
      if (busy() || typing()) {
        later(BUSY_RETRY_MS);
        return;
      }
      void reload();
    }, wait);
  };
  onNews(TICKET_CHANGED, (data) => {
    const id = projectId();
    if (id !== undefined && data["projectId"] === id) later(GATHER_MS);
  });
  onReopened(() => later(GATHER_MS));
}

// A field has the focus: what the person is writing or choosing would be redrawn under them.
function typing(): boolean {
  const active = document.activeElement;
  return active instanceof HTMLInputElement || active instanceof HTMLTextAreaElement || active instanceof HTMLSelectElement
    || (active instanceof HTMLElement && active.isContentEditable);
}
