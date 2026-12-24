// <bpm-tone-picker> - a project's colour as a row of round swatches: "none" (the product's own look) first, then the
// tones the backend offers (ProjectTones: blue, amber, violet, ...), each drawn in its colour by CSS (data-tone). One is
// chosen, like radio buttons (they are radio buttons). value: the chosen tone's name, or null for none. The New project
// window and a project's Settings use it.

import { t, type TextKey } from "../i18n.js";

let pickers = 0; // each picker's radios form their own group

// The tones' names in the screens' language (a tone the list does not know is shown by its own name).
const TONE_NAMES: Readonly<Record<string, TextKey>> = {
  blue: "tonePicker.blue", amber: "tonePicker.amber", violet: "tonePicker.violet", green: "tonePicker.green",
  magenta: "tonePicker.magenta", teal: "tonePicker.teal", indigo: "tonePicker.indigo", sky: "tonePicker.sky",
};

function toneName(tone: string | null): string {
  if (tone === null) return t("tonePicker.none");
  const key = TONE_NAMES[tone];
  return key ? t(key) : tone.charAt(0).toUpperCase() + tone.slice(1);
}

export class TonePicker extends HTMLElement {
  readonly #group = `tone-${++pickers}`;
  #tones: string[] = [];
  #value: string | null = null;

  /** The tones to choose from, in order. */
  set tones(tones: readonly string[] | null | undefined) {
    this.#tones = [...(tones ?? [])];
    this.render();
  }

  /** The chosen tone; null: none (also for a tone that is not offered). */
  get value(): string | null {
    return this.querySelector<HTMLInputElement>("input:checked")?.value || null;
  }

  set value(value: string | null | undefined) {
    this.#value = value ?? null;
    this.render();
  }

  private render(): void {
    this.setAttribute("role", "radiogroup");
    this.replaceChildren(...[null, ...this.#tones].map((tone) => {
      const swatch = document.createElement("label");
      swatch.className = "tone-swatch";
      const name = toneName(tone);
      swatch.title = name;
      if (tone !== null) swatch.dataset["tone"] = tone;
      const radio = document.createElement("input");
      radio.type = "radio";
      radio.name = this.#group;
      radio.value = tone ?? "";
      radio.checked = tone === this.#value || (tone === null && !this.#tones.includes(this.#value ?? ""));
      radio.setAttribute("aria-label", name);
      radio.addEventListener("change", () => (this.#value = tone)); // a redraw keeps what was clicked
      swatch.append(radio);
      return swatch;
    }));
  }
}

customElements.define("bpm-tone-picker", TonePicker);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-tone-picker": TonePicker;
  }
}
