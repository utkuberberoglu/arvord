// The live connection to the backend's news, one per page: an event says only what changed and where ("message.added"
// in a channel, its number); the screens fetch the content through the API, which checks who may see it. It opens with
// a short-lived ticket (POST api/Realtime/Ticket - a browser cannot send who it is when it opens a WebSocket) and, when
// it drops, opens again by itself; after every reopening the screens are told, to fetch what they may have missed.
// It also tells the backend, at most once a minute, that the person is doing something on the page ("active"): someone
// who does nothing for a while shows as Away (the backend decides when).
import { apiUrl, post } from "./http.js";
import type { RealtimeTicketDto } from "./types.js";

/** An event's data: ids and numbers only. */
export type News = Record<string, unknown>;

const handlers = new Map<string, Set<(data: News) => void>>();
const reopened = new Set<() => void>();
let socket: WebSocket | null = null;
let started = false;
let failures = 0;
let opening = 0; // the latest opening: an older one that finishes later gives way
let retryTimer = 0;
let toldActive = 0;
const ACTIVE_EVERY_MS = 60_000;

/** Calls handler with each event of this type; the connection opens with the first one asked for. */
export function onNews(type: string, handler: (data: News) => void): void {
  let set = handlers.get(type);
  if (set === undefined) {
    set = new Set();
    handlers.set(type, set);
  }
  set.add(handler);
  start();
}

/** Calls handler after the connection opened again: what came while it was closed has to be fetched. */
export function onReopened(handler: () => void): void {
  reopened.add(handler);
  start();
}

function start(): void {
  if (started) return;
  started = true;
  void open(false);
  for (const type of ["pointerdown", "keydown", "wheel", "touchstart"]) window.addEventListener(type, tellActive, { passive: true });
  document.addEventListener("visibilitychange", () => {
    if (document.visibilityState === "visible") tellActive();
  });
}

function tellActive(): void {
  const now = Date.now();
  if (socket?.readyState !== WebSocket.OPEN || now - toldActive < ACTIVE_EVERY_MS) return;
  toldActive = now;
  socket.send("active");
}

async function open(again: boolean): Promise<void> {
  const mine = ++opening;
  try {
    const ticket = await post<RealtimeTicketDto>("Realtime/Ticket", {});
    if (mine !== opening) return;
    const url = new URL(apiUrl(ticket.url ?? ""), location.href);
    url.protocol = url.protocol === "https:" ? "wss:" : "ws:";
    const ws = new WebSocket(url);
    socket = ws;
    ws.addEventListener("open", () => {
      failures = 0;
      toldActive = Date.now(); // opening counts as doing something
      if (again) reopened.forEach((handler) => handler());
    });
    ws.addEventListener("message", (event: MessageEvent) => {
      if (socket === ws) dispatch(event.data);
    });
    ws.addEventListener("close", () => {
      if (socket !== ws) return;
      socket = null;
      retry();
    });
  } catch {
    if (mine === opening) retry();
  }
}

// Waits longer after each failure (up to half a minute), so a server that is down is not asked every second.
function retry(): void {
  failures += 1;
  const wait = Math.min(30_000, 1_000 * 2 ** Math.min(failures, 5));
  window.clearTimeout(retryTimer);
  retryTimer = window.setTimeout(() => void open(true), wait);
}

function dispatch(raw: unknown): void {
  if (typeof raw !== "string") return;
  let news: { type?: unknown; data?: unknown };
  try {
    news = JSON.parse(raw) as { type?: unknown; data?: unknown };
  } catch {
    return;
  }
  if (typeof news.type !== "string") return;
  const data = (typeof news.data === "object" && news.data !== null ? news.data : {}) as News;
  handlers.get(news.type)?.forEach((handler) => handler(data));
}
