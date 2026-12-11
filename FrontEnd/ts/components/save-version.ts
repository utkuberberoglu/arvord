import { saveVersion } from "../api/design.js";
import { getVersions, setProcessState } from "../api/versions.js";
import type { ProcessVersionsDto } from "../api/types.js";
import { errorText, textElement } from "../dom.js";
import { t } from "../i18n.js";

// <bpm-save-version> - the designers' main action, in both toolbars (flow and pages): the
// design as it is now becomes a version. It asks first and says what changes for users: nothing - new
// requests keep starting where they did until an administrator chooses the version (process settings). An
// administrator may save and use it at once. Announces "version-saved" ({ used }); the screen loads again.

export interface VersionSaved {
  used: boolean;
}

export class SaveVersion extends HTMLElement {
  readonly #button = document.createElement("button");
  readonly #dialog = document.createElement("dialog");
  #process = "";

  connectedCallback(): void {
    if (this.#button.isConnected) return;
    this.#button.type = "button";
    this.#button.className = this.getAttribute("button-class") ?? "btn-primary";
    this.#button.textContent = t("saveVersion.button");
    // Made before the screens' language is loaded: translate() gives it its words then.
    this.#button.dataset["i18n"] = "saveVersion.button";
    this.#button.addEventListener("click", () => void this.#ask());
    this.#dialog.className = "dialog";
    this.#dialog.setAttribute("aria-labelledby", "save-version-title");
    this.append(this.#button, this.#dialog);
  }

  /** Which process, whether there is anything to save, and why not (on hover). */
  set state(value: { process: string; canSave: boolean; why: string }) {
    this.#process = value.process;
    this.#button.disabled = !value.canSave || !value.process;
    this.#button.title = value.why;
  }

  async #ask(): Promise<void> {
    const id = this.#process;
    let now: ProcessVersionsDto;
    try {
      now = await getVersions(id);
    } catch (error) {
      this.#show([textElement("p", errorText(error), "form-error")], []);
      return;
    }
    const state = now.state;
    const current = state?.currentVersion ?? "";
    const live = state?.status !== "OnDesign";
    const consequence =
      !live ? t("saveVersion.notLive")
      : state?.status === "Passive" ? t("saveVersion.stopped", { version: current })
      : t("saveVersion.keepStarting", { version: current });
    const text = [textElement("p", consequence, "form-text")];
    if (now.canManage && live) text.push(textElement("p", t("saveVersion.startedStay"), "form-text"));

    const save = textElement("button", t("saveVersion.button"), now.canManage ? "btn-secondary" : "btn-primary");
    save.type = "button";
    save.addEventListener("click", () => void this.#save(id, false));
    const buttons = [save];
    if (now.canManage) {
      const use = textElement("button", live ? t("saveVersion.saveAndUse") : t("saveVersion.saveAndGoLive"), "btn-primary");
      use.type = "button";
      use.addEventListener("click", () => void this.#save(id, true));
      buttons.push(use);
    }
    this.#show(text, buttons);
  }

  #show(text: HTMLElement[], buttons: HTMLButtonElement[]): void {
    const form = document.createElement("div");
    form.className = "form";
    const title = textElement("h3", t("saveVersion.title"));
    title.id = "save-version-title";
    const error = textElement("p", "", "form-error");
    error.setAttribute("role", "alert");
    error.hidden = true;
    const cancel = textElement("button", t("common.cancel"), "btn-secondary");
    cancel.type = "button";
    cancel.addEventListener("click", () => this.#dialog.close());
    const actions = document.createElement("div");
    actions.className = "form-actions";
    actions.append(cancel, ...buttons);
    form.append(title, ...text, error, actions);
    this.#dialog.replaceChildren(form);
    this.#dialog.showModal();
    (buttons.at(-1) ?? cancel).focus();
  }

  // Saves; "use": then makes the newest version the one new requests start on (an administrator's, checked
  // by the backend too). A failure stays in the dialog.
  async #save(id: string, use: boolean): Promise<void> {
    const buttons = [...this.#dialog.querySelectorAll("button")];
    buttons.forEach((b) => (b.disabled = true));
    try {
      await saveVersion(id);
      if (use) {
        const newest = (await getVersions(id)).versions?.[0]?.id ?? null;
        await setProcessState(id, "Active", newest);
      }
      this.#dialog.close();
      this.dispatchEvent(new CustomEvent<VersionSaved>("version-saved", { detail: { used: use } }));
    } catch (error) {
      const box = this.#dialog.querySelector<HTMLElement>(".form-error")!;
      box.textContent = errorText(error);
      box.hidden = false;
      buttons.forEach((b) => (b.disabled = false));
    }
  }
}

customElements.define("bpm-save-version", SaveVersion);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-save-version": SaveVersion;
  }
}
