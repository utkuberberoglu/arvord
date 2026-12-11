// The contract between the web pages and the mobile app (user decision 2026-10-28). The app shows only the process
// pages (task.html, data.html) in a WebView and talks to them through a JavaScript channel it adds, "BpmApp". A page
// knows it runs inside the app from that channel alone - not from its address, so a page that moves on by itself stays
// in the app. The app gives only a short access token, never the refresh token, and checks the page's address on every
// message. Versioned: the server's InfoService.Bridge and Mobile/lib/web/bridge.dart say the same number; a new message
// keeps it, a changed one raises it.
//
// Page -> app: token (asks for one), page { title }, actions { actions: [{ id, name }] } (the app draws them in its own
// bar), busy { busy }, started { instanceId, status }, acted { instanceId, stepId, status }, failed { message, conflict }, download
// { method, path, body } (the app fetches it with its token and saves or shares it), open { url } (a link: the app
// decides - a process page in a new screen, the flow as its own screen, anything else in the browser), signedOut.
// App -> page: token { accessToken, userId, expiresIn } (null accessToken: no session), act { id }.

export const BRIDGE_VERSION = 1;

interface AppChannel {
  postMessage(message: string): void;
}

declare global {
  interface Window {
    BpmApp?: AppChannel;
    bpmApp?: { receive(message: string): void };
  }
}

export interface AppMessage {
  type: string;
  [key: string]: unknown;
}

type Handler = (message: AppMessage) => void;

const channel = window.BpmApp;
const handlers = new Map<string, Set<Handler>>();

/** Inside the mobile app: no menu, no sign-in page; the app's own bars and actions. */
export const inApp = typeof channel?.postMessage === "function";

if (inApp) {
  document.documentElement.classList.add("in-app");
  window.bpmApp = {
    receive(text: string): void {
      let message: AppMessage;
      try {
        message = JSON.parse(text) as AppMessage;
      } catch {
        return; // not ours
      }
      for (const handler of handlers.get(message.type) ?? []) handler(message);
    },
  };
}

/** Tells the app (nothing happens outside it). */
export function tellApp(message: AppMessage): void {
  if (inApp) channel!.postMessage(JSON.stringify({ v: BRIDGE_VERSION, ...message }));
}

/** Listens to the app; the returned function stops listening. */
export function onApp(type: string, handler: Handler): () => void {
  const set = handlers.get(type) ?? new Set<Handler>();
  set.add(handler);
  handlers.set(type, set);
  return () => set.delete(handler);
}

export interface AppToken {
  accessToken: string;
  userId: string;
  expiresIn: number;
}

// The app answers at once; a page left without one in this long is signed out.
const TOKEN_WAIT_MS = 10_000;

/** A fresh access token from the app (at the start, and when one expires); null: the app has no session. */
export function tokenFromApp(): Promise<AppToken | null> {
  return new Promise((resolve) => {
    const timer = window.setTimeout(() => {
      stop();
      resolve(null);
    }, TOKEN_WAIT_MS);
    const stop = onApp("token", (message) => {
      window.clearTimeout(timer);
      stop();
      const token = typeof message["accessToken"] === "string" ? message["accessToken"] : null;
      resolve(token === null ? null : {
        accessToken: token,
        userId: String(message["userId"] ?? ""),
        expiresIn: Number(message["expiresIn"] ?? 0),
      });
    });
    tellApp({ type: "token" });
  });
}

/** Inside the app every link is the app's to open (a process page, the flow, or the browser). */
export function handLinksToApp(): void {
  if (!inApp) return;
  document.addEventListener("click", (event) => {
    const link = (event.target as Element | null)?.closest?.("a[href]");
    if (!(link instanceof HTMLAnchorElement) || link.hasAttribute("download") || link.href.startsWith("blob:")) return;
    // A place on this same page stays here.
    if (link.origin === location.origin && link.pathname === location.pathname && link.search === location.search && link.hash !== "") return;
    event.preventDefault();
    tellApp({ type: "open", url: link.href });
  });
}
