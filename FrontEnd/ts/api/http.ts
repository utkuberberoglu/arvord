// The single transport for every backend call: the API's address, JSON, ServiceResult envelope.
// Screens never call fetch directly; they use the typed functions in the api/ modules.
// Every request carries the signed-in person's access token (session.ts). A 401 means it expired: the session is
// refreshed once and the request sent again; when there is no session any more, the sign-in page opens.
import { inApp, tellApp } from "../app-bridge.js";
import { currentAccessToken, goToSignIn, refreshSession } from "../session.js";

// Where the API is: the server these pages came from - the API serves them (user decision 2026-11-05: the server has one
// address, Server:Address in its appsettings.json, and the pages need none). So every path goes to this same origin.

/**
 * A path on the API's server as the browser opens it: what the server gives ("/api/Files/...", a page's
 * "/processes/pages/.../page.js", a socket's address) or a fixed one. A full address (or data:, blob:) stays as it is.
 */
export function apiUrl(path: string): string {
  if (path === "" || /^[a-z][a-z0-9+.-]*:/i.test(path)) return path;
  return path.startsWith("/") ? path : `/${path}`;
}

export class ApiError extends Error {
  constructor(
    public readonly status: number,
    public readonly messages: string[],
  ) {
    super(messages.join("; ") || `HTTP ${status}`);
    this.name = "ApiError";
  }
}

// Shape returned by CustomBaseController (ServiceResult<T> on the backend).
interface ServiceResult<T> {
  data: T;
  errorMessage: string[] | null;
}

type Method = "GET" | "POST" | "PUT" | "DELETE";

// Identical GETs issued while one is already in flight share that one response,
// so several components asking for the same resource cost a single request.
const inFlight = new Map<string, Promise<unknown>>();

export function get<T>(path: string): Promise<T> {
  const existing = inFlight.get(path);
  if (existing !== undefined) {
    return existing as Promise<T>;
  }
  const request = send<T>("GET", path).finally(() => inFlight.delete(path));
  inFlight.set(path, request);
  return request;
}

export function post<T>(path: string, body: unknown): Promise<T> {
  return send<T>("POST", path, body);
}

export function put<T = void>(path: string, body: unknown): Promise<T> {
  return send<T>("PUT", path, body);
}

export function del<T = void>(path: string): Promise<T> {
  return send<T>("DELETE", path);
}

/** Sends one file (multipart, field "file"); the answer is the usual envelope. */
export function upload<T>(path: string, file: File): Promise<T> {
  const form = new FormData();
  form.append("file", file, file.name);
  return send<T>("POST", path, form);
}

/** Asks for a file (a report's download) and lets the browser save it under the name the backend gave. */
export async function download(method: Method, path: string, body?: unknown): Promise<void> {
  // A WebView saves no files: the app fetches it with its own token and saves or shares it.
  if (inApp) {
    tellApp({ type: "download", method, path: `/api/${path}`, body: body ?? null });
    return;
  }
  const response = await signedRequest(method, path, body);
  if (!response.ok) {
    const text = await response.text();
    throw new ApiError(response.status, parseEnvelope<unknown>(text)?.errorMessage ?? [text || response.statusText]);
  }
  const disposition = response.headers.get("Content-Disposition") ?? "";
  const encoded = /filename\*=UTF-8''([^;]+)/i.exec(disposition)?.[1];
  const plain = /filename="?([^";]+)"?/i.exec(disposition)?.[1];
  const link = document.createElement("a");
  link.href = URL.createObjectURL(await response.blob());
  link.download = encoded ? decodeURIComponent(encoded) : plain ?? "download";
  link.click();
  URL.revokeObjectURL(link.href);
}

// Every request: who is calling, JSON (or a form's multipart) body; the sign-in cookie goes along (same origin).
async function request(method: Method, path: string, body?: unknown): Promise<Response> {
  const headers: Record<string, string> = { Accept: "application/json" };
  const token = currentAccessToken();
  if (token !== null) {
    headers["Authorization"] = `Bearer ${token}`;
  }
  const isForm = body instanceof FormData; // the browser sets its multipart type itself
  if (body !== undefined && !isForm) {
    headers["Content-Type"] = "application/json";
  }
  return fetch(apiUrl(`/api/${path}`), {
    method,
    headers,
    credentials: "include",
    body: body === undefined ? undefined : isForm ? body : JSON.stringify(body),
  });
}

// Sign-in's own calls answer 401 for a wrong password: they are never retried, nor do they leave the page.
async function signedRequest(method: Method, path: string, body?: unknown): Promise<Response> {
  const response = await request(method, path, body);
  if (response.status !== 401 || path.startsWith("Auth/")) {
    return response;
  }
  if (await refreshSession()) {
    return request(method, path, body);
  }
  goToSignIn();
  return response;
}

async function send<T>(method: Method, path: string, body?: unknown): Promise<T> {
  const response = await signedRequest(method, path, body);

  if (response.status === 204) {
    return undefined as T;
  }

  const text = await response.text();
  const envelope = parseEnvelope<T>(text);

  if (!response.ok) {
    throw new ApiError(response.status, envelope?.errorMessage ?? [text || response.statusText]);
  }
  if (envelope === null) {
    throw new ApiError(response.status, ["Empty response"]);
  }
  return envelope.data;
}

function parseEnvelope<T>(text: string): ServiceResult<T> | null {
  if (text === "") {
    return null;
  }
  try {
    return JSON.parse(text) as ServiceResult<T>;
  } catch {
    return null;
  }
}
