// <bpm-status status="Running"></bpm-status>
// The only place that maps a workflow/step status to its visible label and color token.
// Status values are the backend's: WorkflowInstances.Status plus the derived step states.
// <bpm-status tone="waiting">Waiting for approval</bpm-status> - a state a process's list sends (SDK 1.17 CellState): the
// word is the element's own text (the process's), the tone picks one of the same pills (page-data.ts → toneStatus).
import { toneStatus } from "../page-data.js";
import { t, type TextKey } from "../i18n.js";

const LABELS: Readonly<Record<string, TextKey>> = {
  Running: "status.running",
  Completed: "status.completed",
  Cancelled: "status.cancelled",
  Pending: "status.pending",
  Stopped: "status.stopped", // a step that still waited when its process ended (the flow's history)
};

class StatusBadge extends HTMLElement {
  static readonly observedAttributes = ["status", "tone"];

  connectedCallback(): void {
    this.render();
  }

  attributeChangedCallback(): void {
    this.render();
  }

  private render(): void {
    const tone = this.getAttribute("tone");
    if (tone !== null) {
      this.dataset["status"] = toneStatus(tone);
      return;
    }
    const status = this.getAttribute("status") ?? "";
    this.textContent = LABELS[status] ? t(LABELS[status]) : status;
    this.dataset["status"] = status.toLowerCase();
  }
}

customElements.define("bpm-status", StatusBadge);
