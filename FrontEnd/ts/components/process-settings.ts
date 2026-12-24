import { getProcessGroups, setProcessGroup } from "../api/processgroups.js";
import { getVersions, setProcessState } from "../api/versions.js";
import type { ProcessGroupsDto, ProcessStateDto, ProcessVersionsDto, VersionDto } from "../api/types.js";
import { errorText, formatDate, formatMomentDay, showError, textElement } from "../dom.js";
import { t } from "../i18n.js";

// <bpm-process-settings> - one process's settings in a dialog, opened from the Design list. Made plain again with Sally
// (user request 2026-11-28: "simpler"): the process's name, its state in one line - the product's state pill and the one
// action that state has -, a line only for what needs a look (a version saved and not used, design changes not saved as a
// version), its menu group in one line, then its versions in short rows (the day; how many run or finished only when there
// are any; "Use" on the others), and at the foot the Permissions link and Close. No eyebrow headings and no standing
// explanations: what a change does is said in its confirmation, in place, where it was clicked. Taking it live, choosing
// the version, stopping and resuming are an administrator's (ProcessVersionsDto.canManage); the menu group is saved as it
// is chosen. Closing after a change announces "settings-changed"; the screen reloads.

/** How many versions show before "Show N older" (the newest first). */
const SHOWN_VERSIONS = 5;

export class ProcessSettings extends HTMLElement {
  readonly #dialog = document.createElement("dialog");
  #templateId = "";
  #name = "";
  #data: ProcessVersionsDto = {};
  #changed = false;
  #showAll = false;

  connectedCallback(): void {
    if (this.#dialog.isConnected) return;
    this.#dialog.className = "dialog settings-dialog process-settings";
    this.#dialog.setAttribute("aria-labelledby", "settings-dialog-title");
    const form = document.createElement("div");
    form.className = "form";
    const title = textElement("h3", "");
    title.id = "settings-dialog-title";
    const error = textElement("p", "", "form-error");
    error.setAttribute("role", "alert");
    error.hidden = true;
    // Each change is saved as it is confirmed (in place): one button closes. The foot is made before the screens' language is
    // loaded: its words are marked with their keys, and translate() gives them its words.
    const close = textElement("button", t("common.close"), "btn-secondary");
    close.dataset["i18n"] = "common.close";
    close.type = "button";
    // Opening puts the focus here, never on "Stop new processes" (the first button, ringed as if about to happen).
    close.autofocus = true;
    close.addEventListener("click", () => this.#dialog.close());
    const permissions = textElement("a", t("processSettings.permissions"), "btn-link") as HTMLAnchorElement;
    permissions.dataset["i18n"] = "processSettings.permissions";
    permissions.dataset["part"] = "permissions";
    permissions.title = t("processSettings.permissionsHint");
    permissions.dataset["i18nAttr"] = "title:processSettings.permissionsHint";
    const foot = document.createElement("div");
    foot.className = "settings-foot";
    foot.append(permissions, close);
    form.append(title, this.#part("status", "div", "settings-status"), this.#part("group", "div", "settings-line"),
      this.#part("versions", "section", "settings-versions"), error, foot);
    this.#dialog.append(form);
    this.#dialog.addEventListener("close", () => {
      this.#dialog.querySelector(".confirm-bar")?.remove();
      if (this.#changed) this.dispatchEvent(new Event("settings-changed"));
    });
    this.append(this.#dialog);
  }

  /** Opens the dialog for one process. */
  async open(templateId: string, name: string): Promise<void> {
    this.#templateId = templateId;
    this.#name = name;
    this.#changed = false;
    this.#showAll = false;
    this.#dialog.querySelector("#settings-dialog-title")!.textContent = name;
    try {
      this.#data = await getVersions(templateId);
      this.#render();
      await this.#renderGroup();
      this.#dialog.showModal();
    } catch (error) {
      showError(error);
    }
  }

  #part(name: string, tag: "div" | "section", className: string): HTMLElement {
    const part = document.createElement(tag);
    part.className = className;
    part.dataset["part"] = name;
    return part;
  }

  #get(name: string): HTMLElement {
    return this.#dialog.querySelector<HTMLElement>(`[data-part="${name}"]`)!;
  }

  #render(): void {
    const state = this.#data.state ?? {};
    const versions = this.#data.versions ?? [];
    const canManage = Boolean(this.#data.canManage);
    this.#dialog.querySelector<HTMLElement>(".form-error")!.hidden = true;
    this.#get("status").replaceChildren(...this.#status(state, versions, canManage));
    this.#renderVersions(state, versions, canManage);
    // Who may start (its start step) and design this process: the Permissions page (administrators).
    const link = this.#get("permissions") as HTMLAnchorElement;
    link.hidden = !canManage;
    link.href = `permissions.html?process=${encodeURIComponent(this.#templateId)}`;
  }

  // The state in one line - the product's state pill (as the designers' headers show it) and the one action that state
  // has -, then a line only for what needs a look.
  #status(state: ProcessStateDto, versions: VersionDto[], canManage: boolean): HTMLElement[] {
    const name = this.#name || t("processSettings.thisProcess");
    const chosen = versions.find((v) => v.isActive);
    const latest = versions[0];
    const row = document.createElement("div");
    row.className = "settings-status-row";
    const [text, tone] = state.status === "Active" && chosen ? [t("processSettings.activeOn", { version: chosen.label ?? "" }), "active"]
      : state.status === "Passive" && chosen ? [t("processSettings.stoppedOn", { version: chosen.label ?? "" }), "passive"]
      : [t("processSettings.onDesign"), "ondesign"];
    row.append(textElement("span", text, `design-state is-${tone}`));
    const parts: HTMLElement[] = [row];

    if (canManage) {
      if (state.status === "Active" && chosen) {
        row.append(this.#action(t("processSettings.stop"), "btn-link version-stop",
          t("processSettings.stopConsequence", { name }), t("processSettings.stop"), true, "Passive", null));
      } else if (state.status === "Passive" && chosen) {
        row.append(this.#action(t("processSettings.resumeOn", { version: chosen.label ?? "" }), "btn-primary",
          t("processSettings.resumeConsequence", { version: chosen.label ?? "" }), t("processSettings.resume"), false, "Active", null));
      } else if (latest) {
        row.append(this.#action(t("processSettings.goLiveWith", { version: latest.label ?? "" }), "btn-primary",
          t("processSettings.goLiveConsequence", { name, version: latest.label ?? "" }), t("processSettings.goLive"), false, "Active", latest.id ?? null));
      }
    }
    if (!latest) {
      const none = textElement("p", `${t("processSettings.noVersion")} `, "settings-note");
      none.append(this.#designer());
      parts.push(none);
    }
    if (latest && chosen && latest.id !== chosen.id) {
      parts.push(textElement("p", t("processSettings.savedNotUsed", { version: latest.label ?? "" }), "version-changed"));
    }
    if (state.hasUnversionedChanges) {
      const changed = textElement("p", `${t("processSettings.unversioned")} `, "version-changed");
      changed.append(this.#designer());
      parts.push(changed);
    }
    if (!canManage && latest) {
      parts.push(textElement("p", t("processSettings.adminOnly"), "settings-note"));
    }
    return parts;
  }

  #designer(): HTMLAnchorElement {
    const link = document.createElement("a");
    link.href = `designer.html?id=${encodeURIComponent(this.#templateId)}`;
    link.textContent = t("processSettings.openDesigner");
    return link;
  }

  // An administrator's button that asks first, in place (its confirmation under its line).
  #action(label: string, className: string, consequence: string, ok: string, danger: boolean, status: "Active" | "Passive", versionId: string | null): HTMLButtonElement {
    const button = textElement("button", label, className);
    button.type = "button";
    button.addEventListener("click", () => this.#confirm(button, consequence, ok, danger, status, versionId));
    return button;
  }

  // The versions, newest first, in short rows; past SHOWN_VERSIONS the older ones wait behind "Show N older".
  #renderVersions(state: ProcessStateDto, versions: VersionDto[], canManage: boolean): void {
    const section = this.#get("versions");
    section.hidden = versions.length === 0;
    const shown = this.#showAll ? versions : versions.slice(0, SHOWN_VERSIONS);
    const list = document.createElement("ul");
    list.className = "version-list";
    list.append(...shown.map((v) => this.#versionRow(v, state, versions, canManage)));
    const parts: HTMLElement[] = [textElement("h4", t("processSettings.versions"), "settings-label"), list];
    const hidden = versions.length - shown.length;
    if (hidden > 0) {
      const more = textElement("button", t("processSettings.showOlder", { count: hidden }), "btn-link");
      more.type = "button";
      more.addEventListener("click", () => {
        this.#showAll = true;
        this.#renderVersions(state, versions, canManage);
      });
      parts.push(more);
    }
    section.replaceChildren(...parts);
  }

  // One version: its chip, its day (the time on hover), what its processes do when they do anything, and its mark or "Use".
  #versionRow(version: VersionDto, state: ProcessStateDto, versions: VersionDto[], canManage: boolean): HTMLLIElement {
    const chosen = versions.find((v) => v.isActive);
    const row = document.createElement("li");
    row.className = `version-row${version.isActive ? " is-active" : ""}`;
    const day = textElement("span", formatMomentDay(version.createdAt), "version-day");
    day.title = t("processSettings.savedAt", { moment: formatDate(version.createdAt) });
    row.append(
      textElement("span", version.label ?? "", `version-chip${version.isActive ? (state.status === "Active" ? " is-active" : " is-passive") : ""}`),
      day,
      textElement("span", counts(version), "version-meta"),
    );
    if (version.isActive) {
      row.append(textElement("span", state.status === "Active" ? t("processSettings.inUse") : t("processSettings.chosenStopped"), `version-active${state.status === "Active" ? "" : " is-passive"}`));
    } else if (canManage) {
      const running = chosen?.runningCount ?? 0;
      const staying = chosen && running > 0
        ? running === 1
          ? t("processSettings.stayOne", { version: chosen.label ?? "" })
          : t("processSettings.stayMany", { count: running, version: chosen.label ?? "" })
        : "";
      const resumes = state.status === "Passive" ? t("processSettings.resumed") : "";
      const live = state.status === "OnDesign" ? t("processSettings.canStartIt") : "";
      row.append(this.#action(t("processSettings.use"), "btn-link",
        [t("processSettings.willStartOn", { version: version.label ?? "" }), live, resumes, staying].filter(Boolean).join(" "),
        t("processSettings.useVersion", { version: version.label ?? "" }), false, "Active", version.id ?? null));
    }
    return row;
  }

  // Its group in the menu, in one line: a choice for an administrator (saved when chosen), the name for others; nothing
  // when the groups cannot be read (not a designer).
  async #renderGroup(): Promise<void> {
    const line = this.#get("group");
    let groups: ProcessGroupsDto;
    try {
      groups = await getProcessGroups(this.#templateId);
    } catch {
      line.hidden = true;
      return;
    }
    line.hidden = false;
    const list = groups.groups ?? [];
    const label = textElement("span", t("processSettings.menuGroup"), "settings-label");
    if (!groups.canManage) {
      line.replaceChildren(label, textElement("span", list.find((g) => g.id === groups.processGroupId)?.name ?? t("processSettings.noGroup")));
      return;
    }
    const field = document.createElement("span");
    field.className = "field";
    const select = document.createElement("select");
    select.setAttribute("aria-label", t("processSettings.menuGroup"));
    select.append(new Option(t("processSettings.noGroup"), ""), ...list.map((g) => new Option(g.name ?? "", g.id ?? "")));
    select.value = groups.processGroupId ?? "";
    select.title = t("processSettings.groupHint");
    select.addEventListener("change", async () => {
      const box = this.#dialog.querySelector<HTMLElement>(".form-error")!;
      box.hidden = true;
      try {
        await setProcessGroup(this.#templateId, select.value || null);
        this.#changed = true;
      } catch (error) {
        box.textContent = errorText(error);
        box.hidden = false;
      }
    });
    field.append(select);
    line.replaceChildren(label, field);
    if (list.length === 0) line.append(textElement("p", t("processSettings.addGroupsHint"), "settings-note"));
  }

  // A confirmation right under the line of what was clicked (one at a time): the consequence, the action, Cancel.
  #confirm(anchor: HTMLElement, text: string, ok: string, danger: boolean, status: "Active" | "Passive", versionId: string | null): void {
    this.#dialog.querySelector(".confirm-bar")?.remove();
    const bar = document.createElement("div");
    bar.className = "confirm-bar";
    const yes = textElement("button", ok, danger ? "btn-danger" : "btn-primary");
    yes.type = "button";
    const no = textElement("button", t("common.cancel"), "btn-link");
    no.type = "button";
    no.addEventListener("click", () => bar.remove());
    yes.addEventListener("click", async () => {
      try {
        this.#data = await setProcessState(this.#templateId, status, versionId);
        this.#changed = true;
        this.#render();
      } catch (error) {
        const box = this.#dialog.querySelector<HTMLElement>(".form-error")!;
        box.textContent = errorText(error);
        box.hidden = false;
      }
    });
    const actions = document.createElement("div");
    actions.className = "confirm-actions";
    actions.append(no, yes);
    bar.append(textElement("p", text), actions);
    (anchor.closest("li, .settings-status-row") ?? anchor).after(bar);
    yes.focus();
  }
}

// "1 running · 4 finished": only what there is (a version nobody ran says nothing).
function counts(version: VersionDto): string {
  return [
    (version.runningCount ?? 0) > 0 ? t("processSettings.running", { count: version.runningCount ?? 0 }) : "",
    (version.finishedCount ?? 0) > 0 ? t("processSettings.finished", { count: version.finishedCount ?? 0 }) : "",
  ].filter(Boolean).join(" · ");
}

customElements.define("bpm-process-settings", ProcessSettings);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-process-settings": ProcessSettings;
  }
}
