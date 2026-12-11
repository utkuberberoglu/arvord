// Who is signed in (user decision 2026-10-27). The access token lives in this page's memory only and goes with every
// request (http.ts); the refresh token is an HttpOnly cookie the page never sees. Every page load asks for a fresh
// access token with that cookie (startSession), and asks again shortly before it expires - a page left open stays
// signed in, a browser closed without "Keep me signed in" is signed out. Signing out in one tab tells the others.
// Inside the mobile app the app is signed in, not the page: the page asks it for each access token (app-bridge.ts).
import { inApp, tellApp, tokenFromApp } from "./app-bridge.js";
import { refresh, signOut } from "./api/auth.js";
import type { SignInDto } from "./api/types.js";

const BEFORE_EXPIRY_MS = 60_000;
const channel = "BroadcastChannel" in window ? new BroadcastChannel("bpm.session") : null;

let accessToken: string | null = null;
let userId: string | null = null;
let refreshTimer = 0;
let refreshing: Promise<boolean> | null = null;

channel?.addEventListener("message", (event) => {
  if (event.data === "signed-out") goToSignIn();
});

/** The signed-in person (null before startSession, or when nobody is). */
export function getCurrentUserId(): string | null {
  return userId;
}

/** The token for the next request (http.ts). */
export function currentAccessToken(): string | null {
  return accessToken;
}

/** Keeps a session the backend opened (sign-in, refresh, a password or two-step change that renewed it). */
export function keepSession(session: SignInDto): void {
  accessToken = session.accessToken ?? null;
  userId = session.userId ?? null;
  window.clearTimeout(refreshTimer);
  const inMs = (session.expiresIn ?? 0) * 1000 - BEFORE_EXPIRY_MS;
  if (accessToken !== null && inMs > 0) refreshTimer = window.setTimeout(() => void refreshSession(), inMs);
}

/** A new access token from the cookie (in the app: from the app); false: no session (signed out, or it ended). One at a time. */
export function refreshSession(): Promise<boolean> {
  refreshing ??= (inApp ? tokenFromApp().then((token) => {
    if (token === null) throw new Error("The app has no session.");
    return token;
  }) : refresh())
    .then((session) => {
      keepSession(session);
      return true;
    })
    .catch(() => {
      accessToken = null;
      return false;
    })
    .finally(() => {
      refreshing = null;
    });
  return refreshing;
}

/** Every page, before its screen: is somebody signed in? */
export function startSession(): Promise<boolean> {
  return refreshSession();
}

/** Signs out here (and in this browser's other tabs), then shows the sign-in page. */
export async function endSession(): Promise<void> {
  if (inApp) {
    tellApp({ type: "signedOut" });
    return;
  }
  try {
    await signOut();
  } finally {
    accessToken = null;
    userId = null;
    channel?.postMessage("signed-out");
    location.assign("login.html");
  }
}

/** The sign-in page, coming back here afterwards. */
export function goToSignIn(): void {
  // The app signs in itself (its own screen).
  if (inApp) {
    tellApp({ type: "signedOut" });
    return;
  }
  const back = location.pathname + location.search + location.hash;
  location.assign(back === "/" || back.startsWith("/login.html") ? "login.html" : `login.html?return=${encodeURIComponent(back)}`);
}

/** Where to go after signing in: the page asked for (this site's only), or Home. */
export function returnAddress(): string {
  const back = new URLSearchParams(location.search).get("return") ?? "";
  return back.startsWith("/") && !back.startsWith("//") && !back.startsWith("/\\") ? back : "index.html";
}
