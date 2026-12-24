import { textElement } from "../dom.js";
import { t } from "../i18n.js";

// <bpm-process-id> - a process's identity at the right of its page header (task and flow pages; Sally,
// 2026-10-04): segments of one control with the header's buttons (.process-group) - its number with its name; what the
// number is for is the tooltip. Hidden until there is a number. (The version it runs on is not shown - user decision
// 2026-10-29.)

export class ProcessId extends HTMLElement {
  connectedCallback(): void {
    if (!this.hasChildNodes()) this.hidden = true;
  }

  /** The process's number (1, 2, 3 …). */
  show(number: number | null | undefined): void {
    this.hidden = !number;
    if (!number) return;
    const cell = (label: string, value: string, className: string): HTMLElement => {
      const box = document.createElement("div");
      box.className = `process-id-cell ${className}`;
      box.append(textElement("span", label, "process-id-label"), textElement("span", value, "process-id-value"));
      return box;
    };
    this.replaceChildren(cell(t("processId.label"), String(number), "is-number"));
    this.title = t("processId.hint");
  }
}

customElements.define("bpm-process-id", ProcessId);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-process-id": ProcessId;
  }
}
