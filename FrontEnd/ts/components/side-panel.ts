import { t } from "../i18n.js";

// <bpm-side-panel side="left|right" label="Settings"> - a designer's side panel that folds away where it is
// (Sally, 2026-10-04). A small round button on its inner border (the side facing the page), at the top, hides
// it; folded, only the border and the same button stay, the arrow turned back. Panels open open. The panel
// itself is the child, untouched: screens keep filling it as before. The label is the page's (data-i18n-attr turns it
// into the screens' language after the element was made: the button's words follow it).

export class SidePanel extends HTMLElement {
  static observedAttributes = ["label"];
  readonly #handle = document.createElement("button");

  connectedCallback(): void {
    if (this.#handle.isConnected) return;
    this.#handle.type = "button";
    this.#handle.className = "side-toggle";
    this.#handle.addEventListener("click", () => this.#show(this.classList.contains("is-collapsed")));
    if (this.#right) this.prepend(this.#handle);
    else this.append(this.#handle);
    this.#show(true);
  }

  attributeChangedCallback(): void {
    if (this.#handle.isConnected) this.#show(!this.classList.contains("is-collapsed"));
  }

  get #right(): boolean {
    return this.getAttribute("side") === "right";
  }

  #show(open: boolean): void {
    const label = this.getAttribute("label") ?? t("sidePanel.panel");
    this.classList.toggle("is-collapsed", !open);
    // The arrow points where the panel goes: away to its own side when open, back toward the page when folded.
    const arrow = open === this.#right ? "›" : "‹";
    this.#handle.textContent = arrow;
    this.#handle.title = open ? t("sidePanel.hide", { label }) : t("sidePanel.show", { label });
    this.#handle.setAttribute("aria-label", this.#handle.title);
    this.#handle.setAttribute("aria-expanded", String(open));
  }
}

customElements.define("bpm-side-panel", SidePanel);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-side-panel": SidePanel;
  }
}
