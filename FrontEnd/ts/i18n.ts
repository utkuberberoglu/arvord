// The screens' language (2026-12-06; the owner: an administrator chooses it in Administration → Company settings and everybody's
// screens follow it; every language its own file, English too). The code names a text by its key - t("home.startProcess"),
// with places t("home.open", { count }) - and the language's file gives its words: ts/i18n/en.ts, ts/i18n/tr.ts. A key is checked
// by the compiler (TextKey), and every language's file must have every key of en.ts. HTML pages keep their English text and mark
// it with its key - data-i18n="home.title"; an attribute data-i18n-attr="aria-label:home.summary placeholder:..." - which
// translate() changes. A new language is its file here, its line in the backend's Languages and, when its dates are not written
// as its code says, its line in LOCALES.
//
// The language is kept in the browser too (bpm.language), so a page starts in it without waiting for the server; when the server
// says another one (MeDto.language, or api/CompanySettings/Language before signing in) the page is drawn again in it.
import en from "./i18n/en.js";

/** A text's key: one of en.ts's. */
export type TextKey = keyof typeof en;

const KEY = "bpm.language";

// The locale dates and numbers are written in, by language (else the language's code).
const LOCALES: Record<string, string> = { en: "en-GB", tr: "tr-TR" };

const current = remembered();
// The language's words: its file is loaded while this module loads (a top-level await), so every module that uses t() - a
// component drawn as soon as it is defined too - runs after it. English for a key the file would lack, and when it has none.
let words: Record<string, string> = en;
if (typeof document !== "undefined" && document.documentElement) document.documentElement.lang = current;
if (current !== "en") {
  try {
    words = { ...en, ...((await import(`./i18n/${current}.js`)) as { default: Record<string, string> }).default };
  } catch {
    words = en; // no file for it: English
  }
}

function remembered(): string {
  try {
    return localStorage.getItem(KEY) || "en";
  } catch {
    return "en"; // storage unavailable: English until the server says otherwise
  }
}

function remember(code: string): void {
  try {
    localStorage.setItem(KEY, code);
  } catch {
    // storage unavailable: the next page asks again
  }
}

/** The language the screens are shown in ("en", "tr"). */
export function language(): string {
  return current;
}

/** The locale dates and numbers are written in (Intl): "en-GB", "tr-TR". */
export function locale(): string {
  return LOCALES[current] ?? current;
}

/**
 * Whether the server's language differs from the one this page was drawn in and is kept now: then the page should be drawn again
 * (a browser that keeps nothing stays in English rather than loading the page again and again).
 */
export function switchTo(code: string | null | undefined): boolean {
  if (!code || code === current) return false;
  remember(code);
  return remembered() === code;
}

/** A text in the screens' language, its {name} places filled from values ("{count} open"). */
export function t(key: TextKey, values?: Record<string, string | number>): string {
  const said = words[key] ?? key;
  return values ? said.replace(/\{(\w+)\}/g, (all, name: string) => (name in values ? String(values[name]) : all)) : said;
}

/**
 * A sentence with parts that are elements (home.actsForMe: "{name} can act on your tasks until {day}." with a bold name and day):
 * its words in the screens' language with each {place} its part, for append().
 */
export function tParts(key: TextKey, parts: Record<string, Node | string>): (Node | string)[] {
  return t(key)
    .split(/(\{\w+\})/)
    .filter((piece) => piece !== "")
    .map((piece) => {
      const name = /^\{(\w+)\}$/.exec(piece)?.[1];
      return name !== undefined && name in parts ? parts[name]! : piece;
    });
}

/**
 * The marked texts of an HTML part in the screens' language: data-i18n="key" (its text - mark an element holding only text, its
 * children would go) and data-i18n-attr="attribute:key ..." (those attributes).
 */
export function translate(root: ParentNode = document): void {
  if (current === "en") return;
  for (const element of root.querySelectorAll<HTMLElement>("[data-i18n]")) element.textContent = t(element.dataset["i18n"] as TextKey);
  for (const element of root.querySelectorAll<HTMLElement>("[data-i18n-attr]")) {
    for (const pair of (element.dataset["i18nAttr"] ?? "").split(/\s+/).filter(Boolean)) {
      const [name, key] = pair.split(":");
      if (name && key) element.setAttribute(name, t(key as TextKey));
    }
  }
}
