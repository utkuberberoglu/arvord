import type { FamilyMemberDto, ProcessFamilyDto } from "../api/types.js";
import { pageLink, textElement } from "../dom.js";
import { t } from "../i18n.js";

// <bpm-process-family> - where a process stands among the processes that started each other (Sally, 2026-10-12;
// the flow page and the task page). An indented list read from the top: the processes above it (each started the
// one under it), this process, and under it the sub-processes its steps started. A row's place says what it is
// and a word says it too (Parent / This process / Sub-process); the step that started a sub-process is named.
// A row opens its process when the viewer may (the backend's answer); otherwise it is plain text. It only draws:
// the family, every status and what may be opened come from the backend.

/** The process the page is about (it is not in its own family lists). */
export interface FamilyCurrent {
  requestNumber?: number | null;
  name?: string | null;
  status?: string | null;
}

export class ProcessFamily extends HTMLElement {
  /**
   * Draws the family; nothing when the process has neither a parent nor a sub-process. forStep: the task page -
   * the sub-processes listed are the ones this step started. Answers whether anything is shown.
   */
  show(family: ProcessFamilyDto | null | undefined, current: FamilyCurrent, forStep = false): boolean {
    const parents = family?.parents ?? [];
    const subs = family?.subProcesses ?? [];
    if (parents.length === 0 && subs.length === 0) {
      this.replaceChildren();
      return false;
    }
    const list = document.createElement("ol");
    list.className = "family";
    parents.forEach((parent, index) => {
      // What it started is the row right under it: the next parent, or this process.
      const below = parents[index + 1]?.requestNumber ?? current.requestNumber;
      list.append(row("is-parent", index, t("processFamily.parent"), parent, t("processFamily.itsStepStarted", { step: parent.stepName ?? "", number: below ?? "" })));
    });
    const self = row("is-current", parents.length, t("processFamily.thisProcess"),
      { requestNumber: current.requestNumber ?? undefined, processName: current.name, status: current.status }, null);
    self.setAttribute("aria-current", "true");
    list.append(self);
    for (const sub of subs) {
      const note = forStep ? t("processFamily.startedByThisStep") : t("processFamily.startedByStep", { step: sub.stepName ?? "" });
      list.append(row("is-sub", parents.length + 1, t("processFamily.subProcess"), sub, note));
    }
    this.replaceChildren(list);
    return true;
  }
}

function row(kind: string, depth: number, role: string, member: FamilyMemberDto, note: string | null): HTMLLIElement {
  const item = document.createElement("li");
  item.className = `family-row ${kind}`;
  item.style.setProperty("--family-depth", String(depth));
  if (depth > 0) {
    const branch = textElement("span", "└", "family-branch");
    branch.setAttribute("aria-hidden", "true");
    item.append(branch);
  }
  item.append(textElement("span", role, "family-role"));
  const number = t("common.number", { number: member.requestNumber ?? "" });
  if (member.canOpen && member.requestNumber) {
    const link = pageLink(`task.html?no=${encodeURIComponent(String(member.requestNumber))}`, number);
    link.className = "family-number";
    link.title = t("processFamily.open");
    item.append(link);
  } else {
    const plain = textElement("span", number, "family-number");
    if (kind !== "is-current") plain.title = t("processFamily.cannotOpen");
    item.append(plain);
  }
  item.append(textElement("span", member.processName ?? "", "family-name"));
  const status = document.createElement("bpm-status");
  status.setAttribute("status", member.status ?? "");
  item.append(status);
  if (note) item.append(textElement("span", note, "family-note"));
  return item;
}

customElements.define("bpm-process-family", ProcessFamily);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-process-family": ProcessFamily;
  }
}
