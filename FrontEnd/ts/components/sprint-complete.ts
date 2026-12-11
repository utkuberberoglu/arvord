import { completeSprint, getSprintCompleteForm } from "../api/sprints.js";
import type { SprintCompleteFormDto } from "../api/types.js";
import { errorText, textElement } from "../dom.js";
import { t } from "../i18n.js";

// <bpm-sprint-complete> - the "Complete sprint" window, the same on the board and on the backlog. open(sprintId)
// asks the backend how the sprint ends (how many of its tickets are done, how many still open) and where the open
// ones may go: the backlog, a new sprint, or a sprint that has not started. The finished tickets stay in the sprint.
// Completing is announced (sprint-completed, detail: the project's backlog as it is afterwards); the page then shows
// itself again. Its words are written when it opens (it is made before the screens' language is loaded).

const BACKLOG = "";
const NEW_SPRINT = "new";

export class SprintComplete extends HTMLElement {
  readonly #dialog = document.createElement("dialog");
  readonly #form = document.createElement("form");
  readonly #heading = textElement("h3", "");
  readonly #summary = textElement("p", "", "form-text");
  readonly #target = document.createElement("select");
  readonly #targetField = document.createElement("label");
  readonly #targetText = document.createTextNode("");
  readonly #cancel = textElement("button", "", "btn-secondary");
  readonly #error = textElement("p", "", "form-error");
  readonly #submit = textElement("button", "", "btn-primary");
  #sprintId = "";
  #built = false;

  connectedCallback(): void {
    if (this.#built) return;
    this.#built = true;
    this.#dialog.className = "dialog";
    this.#form.className = "form";
    this.#form.noValidate = true;
    this.#targetField.className = "field";
    this.#targetField.append(this.#targetText, this.#target);
    this.#error.setAttribute("role", "alert");
    this.#error.hidden = true;
    this.#submit.type = "submit";
    this.#cancel.type = "button";
    this.#cancel.addEventListener("click", () => this.#dialog.close());
    const actions = document.createElement("div");
    actions.className = "form-actions";
    actions.append(this.#cancel, this.#submit);

    this.#form.append(this.#heading, this.#summary, this.#targetField, this.#error, actions);
    this.#dialog.append(this.#form);
    this.append(this.#dialog);
    this.#form.addEventListener("submit", (event) => {
      event.preventDefault();
      void this.complete();
    });
  }

  /** Opens the window for the project's running sprint. */
  async open(sprintId: string): Promise<void> {
    this.#sprintId = sprintId;
    this.#dialog.setAttribute("aria-label", t("boardPage.completeSprint"));
    this.#heading.textContent = t("boardPage.completeSprint");
    this.#targetText.data = t("sprintComplete.moveTo");
    this.#cancel.textContent = t("common.cancel");
    this.#submit.textContent = t("boardPage.completeSprint");
    this.#error.hidden = true;
    this.#submit.disabled = false;
    let meta: SprintCompleteFormDto = {};
    try {
      meta = await getSprintCompleteForm(sprintId);
    } catch (error) {
      this.fail(error);
      this.#submit.disabled = true;
    }
    const done = meta.doneCount ?? 0;
    const open = meta.openCount ?? 0;
    const next = meta.sprints ?? [];
    this.#heading.textContent = meta.name ? t("sprintComplete.completeName", { name: meta.name }) : t("boardPage.completeSprint");
    this.#summary.textContent = done + open === 0 ? t("sprintComplete.noTickets")
      : open === 0 ? t("sprintComplete.allDone", { tickets: count(done) })
      : t("sprintComplete.someOpen", { tickets: count(done), open });
    this.#targetField.hidden = open === 0;
    this.#target.replaceChildren(
      new Option(t("sprintComplete.theBacklog"), BACKLOG),
      new Option(t("sprintComplete.newSprint"), NEW_SPRINT),
      ...next.map((s) => new Option(s.name ?? "", s.id ?? "")),
    );
    // What is left usually goes on in the next sprint, when there is one.
    this.#target.value = next[0]?.id ?? BACKLOG;
    this.#dialog.showModal();
  }

  private async complete(): Promise<void> {
    this.#error.hidden = true;
    this.#submit.disabled = true;
    const target = this.#targetField.hidden ? BACKLOG : this.#target.value;
    try {
      const backlog = await completeSprint(this.#sprintId, {
        newSprint: target === NEW_SPRINT,
        moveToSprintId: target === NEW_SPRINT || target === BACKLOG ? null : target,
      });
      this.#dialog.close();
      this.dispatchEvent(new CustomEvent("sprint-completed", { bubbles: true, detail: backlog }));
    } catch (error) {
      this.fail(error);
    } finally {
      this.#submit.disabled = false;
    }
  }

  private fail(error: unknown): void {
    this.#error.textContent = errorText(error);
    this.#error.hidden = false;
  }
}

const count = (tickets: number): string => t(tickets === 1 ? "backlogPage.ticketOne" : "backlogPage.ticketMany", { count: tickets });

customElements.define("bpm-sprint-complete", SprintComplete);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-sprint-complete": SprintComplete;
  }
}
