import { getCodeState } from "../api/processes.js";
import { t } from "../i18n.js";

// <bpm-code-state> - the strip above a process screen (designers, start and task pages) that says when the
// process's latest code does not run (development machine; the backend compiles the code as it is
// saved): compile errors (the last working code runs meanwhile), or files saved a moment ago. While code
// is being compiled it asks again by itself, says when it runs, then goes away - no reload needed. When the
// code it waited for runs it announces "code-ran" (bubbling): a screen that lists what the code makes (the page
// designer's tables) reads itself again; the others ignore it. While it compiles a ring turns before the words
// (`is-compiling`; the ring is decorative, the words are what the status announces).

const ASK_EVERY_MS = 800;
const GIVE_UP_AFTER = 40; // ~30 s: a compile that takes longer is reported by the next screen load
const RAN_SHOWN_MS = 2500;

export class CodeState extends HTMLElement {
  #timer: number | undefined;
  // Made once and kept: the ring keeps turning between two asks, and the words change only when they do.
  readonly #spinner = document.createElement("span");
  readonly #words = document.createElement("span");

  connectedCallback(): void {
    this.setAttribute("role", "status");
    this.hidden = true;
  }

  disconnectedCallback(): void {
    window.clearTimeout(this.#timer);
  }

  /** What the screen's own answer said; asks again while files are being compiled. */
  show(templateId: string, pending: readonly string[] | null | undefined, errors: readonly string[] | null | undefined): void {
    // An answer read just after the code ran (nothing waiting, no error) leaves "compiled and running" its moment.
    if (this.classList.contains("is-done") && (pending ?? []).length === 0 && (errors ?? []).length === 0) return;
    window.clearTimeout(this.#timer);
    this.#render(pending ?? [], errors ?? []);
    if ((errors ?? []).length === 0 && (pending ?? []).length > 0 && templateId) {
      this.#ask(templateId, 0);
    }
  }

  #ask(templateId: string, tries: number): void {
    this.#timer = window.setTimeout(async () => {
      try {
        const state = await getCodeState(templateId);
        const pending = state.pending ?? [];
        const errors = state.errors ?? [];
        if (errors.length > 0 || pending.length === 0) {
          this.#render([], errors);
          if (errors.length === 0) this.#ran();
          return;
        }
        this.#render(pending, []);
      } catch {
        // the API is restarting: try again
      }
      if (tries + 1 < GIVE_UP_AFTER) this.#ask(templateId, tries + 1);
    }, ASK_EVERY_MS);
  }

  // The saved code runs now: said for a moment, then the strip goes.
  #ran(): void {
    this.hidden = false;
    this.classList.remove("is-error", "is-compiling");
    this.classList.add("is-done");
    this.#say(t("codeState.ran"));
    this.#timer = window.setTimeout(() => {
      this.hidden = true;
      this.classList.remove("is-done");
    }, RAN_SHOWN_MS);
    this.dispatchEvent(new CustomEvent("code-ran", { bubbles: true }));
  }

  #render(pending: readonly string[], errors: readonly string[]): void {
    this.hidden = pending.length === 0 && errors.length === 0;
    this.classList.toggle("is-error", errors.length > 0);
    this.classList.toggle("is-compiling", errors.length === 0 && pending.length > 0);
    this.classList.remove("is-done");
    this.#say(errors.length > 0
      ? errors.length === 1
        ? t("codeState.errorOne", { error: errors[0] ?? "" })
        : t("codeState.errorMany", { count: errors.length, error: errors[0] ?? "", more: errors.length - 1 })
      : pending.length > 0
        ? pending.length === 1 ? t("codeState.compilingOne") : t("codeState.compilingMany", { count: pending.length })
        : "");
    this.title = [...errors, ...pending].join("\n");
  }

  // The strip's words, after the ring (shown by CSS only while compiling).
  #say(text: string): void {
    if (this.#words.parentNode !== this) {
      this.#spinner.className = "spinner code-spinner";
      this.#spinner.setAttribute("aria-hidden", "true");
      this.replaceChildren(this.#spinner, this.#words);
    }
    if (this.#words.textContent !== text) this.#words.textContent = text;
  }
}

customElements.define("bpm-code-state", CodeState);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-code-state": CodeState;
  }
}
