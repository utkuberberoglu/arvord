import { t, type TextKey } from "../i18n.js";

// <bpm-design-tabs active="flow" step="..."> - the two views of one process being designed, side by
// side in both toolbars: its flow (designer.html) and its pages (page-designer.html). Defined once
// so the two screens never drift apart. The process comes from the page address (?id=), so the tabs
// work before anything has loaded; `step` (a template step's Id) carries the page designer's step back:
// the step being edited is selected in the flow. The Pages tab always opens on All steps.
// The words are marked with their keys too: the tabs are first drawn before the screens' language is loaded, and
// translate() then gives them its words.

interface DesignTab {
  key: string;
  label: TextKey;
  page: string;
}

const TABS: readonly DesignTab[] = [
  { key: "flow", label: "designTabs.flow", page: "designer.html" },
  { key: "pages", label: "designTabs.pages", page: "page-designer.html" },
];

export class DesignTabs extends HTMLElement {
  static observedAttributes = ["active", "step"];

  connectedCallback(): void {
    this.render();
  }

  attributeChangedCallback(): void {
    if (this.isConnected) this.render();
  }

  private render(): void {
    const id = new URLSearchParams(location.search).get("id") ?? "";
    const step = this.getAttribute("step");
    const active = this.getAttribute("active");
    const nav = document.createElement("nav");
    nav.className = "design-tabs";
    nav.setAttribute("aria-label", t("designTabs.views"));
    nav.dataset["i18nAttr"] = "aria-label:designTabs.views";
    for (const tab of TABS) {
      const link = document.createElement("a");
      link.textContent = t(tab.label);
      link.dataset["i18n"] = tab.label;
      link.href = `${tab.page}?id=${encodeURIComponent(id)}${step ? `&step=${encodeURIComponent(step)}` : ""}`;
      if (tab.key === active) {
        link.classList.add("is-active");
        link.setAttribute("aria-current", "page");
      }
      nav.append(link);
    }
    this.replaceChildren(nav);
  }
}

customElements.define("bpm-design-tabs", DesignTabs);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-design-tabs": DesignTabs;
  }
}
