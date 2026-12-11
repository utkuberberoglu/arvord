import { getStepDelegations, setStepDelegations } from "../api/stepDelegations.js";
import type { StepDelegationsDto, StepPersonDto } from "../api/types.js";
import type { AssigneePicker } from "./assignee-picker.js";
import { errorText, textElement } from "../dom.js";
import { t } from "../i18n.js";

// <bpm-step-delegations> - who can act on a waiting step, and delegating it at the moment (task page and Process
// monitor's settings). The step is delegated to a list - people, positions, departments, any left out ("–") - whose
// people are ADDED: the design's people still can act, and so can delegates. Whoever can act on the step, or an
// administrator, changes the list (the backend decides: StepDelegationsDto.canChange); every change is saved at
// once, × asks first. Announces "delegations-changed" after a change.

export class StepDelegations extends HTMLElement {
  #stepId = "";
  #data: StepDelegationsDto = {};

  /** Loads the step's people. */
  async load(stepId: string): Promise<StepDelegationsDto> {
    this.#stepId = stepId;
    try {
      this.#data = await getStepDelegations(stepId);
      this.#render(null);
    } catch (error) {
      this.#render(errorText(error));
    }
    return this.#data;
  }

  async #change(send: () => Promise<StepDelegationsDto>): Promise<void> {
    try {
      this.#data = await send();
      this.#render(null);
      this.dispatchEvent(new Event("delegations-changed", { bubbles: true }));
    } catch (error) {
      this.#render(errorText(error));
    }
  }

  #render(error: string | null): void {
    const data = this.#data;
    const parts: HTMLElement[] = [];
    if (this.hasAttribute("show-name")) parts.push(textElement("strong", data.stepName ?? "", "step-people-name"));

    const people = document.createElement("ul");
    people.className = "step-people";
    people.append(...(data.people ?? []).map((p) => this.#person(p)));
    if ((data.people ?? []).length > 0) parts.push(people);
    if (data.problem) parts.push(textElement("p", data.problem, "monitor-problem"));

    if (data.canChange) {
      const block = document.createElement("div");
      block.className = "step-people-add";
      const picker = document.createElement("bpm-assignee-picker") as AssigneePicker;
      block.append(textElement("span", t("stepDelegations.delegatedTo"), "history-note"), picker);
      picker.forDelegates = true;
      picker.confirmRemove = true;
      picker.options = data.targets ?? [];
      picker.value = data.delegates ?? [];
      picker.addEventListener("change", (event) => {
        // The picker's own search box also fires a native "change": only the picker's counts.
        if (event.target === picker) void this.#change(() => setStepDelegations(this.#stepId, picker.request));
      });
      parts.push(block, textElement("p", t("stepDelegations.addedCanAct"), "history-note"));
    }
    if (error) parts.push(textElement("p", error, "form-error"));
    this.replaceChildren(...parts);
  }

  // One person: name and position; "for X" when a delegate; "delegated" when the step was delegated to them.
  #person(p: StepPersonDto): HTMLLIElement {
    const item = document.createElement("li");
    item.className = `step-person${p.delegated ? " is-delegated" : ""}`;
    item.append(textElement("span", p.name ?? "", "step-person-name"));
    if (p.positionName) item.append(textElement("span", p.positionName, "history-note"));
    if (p.onBehalfOf) item.append(textElement("span", t("stepDelegations.for", { name: p.onBehalfOf }), "step-person-tag"));
    if (p.delegated) item.append(textElement("span", t("stepDelegations.delegated"), "step-person-tag is-delegated"));
    return item;
  }
}

customElements.define("bpm-step-delegations", StepDelegations);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-step-delegations": StepDelegations;
  }
}
