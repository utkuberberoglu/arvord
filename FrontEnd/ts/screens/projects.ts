import { createProject, getNewProjectForm, getProjects, getProjectTrash, restoreProject } from "../api/projects.js";
import type { NewProjectFormDto, ProjectRowDto, ProjectsDto, ProjectTemplateOptionDto, TrashedProjectDto } from "../api/types.js";
import type { AssigneePicker } from "../components/assignee-picker.js";
import { familyName, featureName } from "../components/project-tabs.js";
import "../components/tone-picker.js";
import type { TonePicker } from "../components/tone-picker.js";
import { cell, cloneRow, element, errorText, formatDate, hideError, openRowLink, pageLink, showError, textElement } from "../dom.js";
import { t } from "../i18n.js";

// Projects (the work tracker): the projects the caller may see - the active ones, or the archived ones
// (?archived=true) -, each in its colour, how it works (Scrum: it plans sprints; Kanban: its board shows every ticket),
// its category and how many unfinished tickets it has, a chip when it shares a company setup; creating one from a
// template - an independent project (its own types, workflows and fields, the template's to start with) or one on a
// company setup (Administration's; the template then gives only its features) -; the trash, where someone who may
// create projects brings a removed one back. The backend decides who sees what and who may create; the category filter
// only narrows the rows it sent. A new project opens on its board.

const archived = new URLSearchParams(location.search).get("archived") === "true";
let shown: ProjectsDto = {};
let category = ""; // the category the list is narrowed to ("": all; NO_CATEGORY: those in none)
const NO_CATEGORY = "none";

export async function renderProjects(): Promise<void> {
  element("projects-body").addEventListener("click", openRowLink);
  element<HTMLSelectElement>("projects-category").addEventListener("change", (event) => {
    category = (event.target as HTMLSelectElement).value;
    drawRows();
  });
  wireDialog();
  wireTrash();
  await load();
}

async function load(): Promise<void> {
  hideError();
  try {
    shown = await getProjects(archived);
    render();
  } catch (error) {
    showError(error);
  }
}

function render(): void {
  const isArchived = shown.archived === true;
  for (const [id, on] of [["projects-active", !isArchived], ["projects-archived", isArchived]] as const) {
    const link = element(id);
    link.classList.toggle("is-active", on);
    if (on) link.setAttribute("aria-current", "page");
    else link.removeAttribute("aria-current");
  }
  const categories = shown.categories ?? [];
  if (category !== NO_CATEGORY && !categories.some((c) => c.id === category)) category = "";
  const select = element<HTMLSelectElement>("projects-category");
  select.replaceChildren(
    new Option(t("projectsPage.all"), ""),
    ...categories.map((c) => new Option(c.name ?? "", c.id ?? "")),
    new Option(t("projectsPage.noCategory"), NO_CATEGORY),
  );
  select.value = category;
  element("projects-category-field").hidden = categories.length === 0;
  element("projects-trash").hidden = !shown.canSeeTrash;
  element("new-project").hidden = !shown.canCreate;
  drawRows();
}

function drawRows(): void {
  const all = shown.projects ?? [];
  const rows = all.filter((p) => category === "" || (category === NO_CATEGORY ? !p.categoryId : p.categoryId === category));
  element("projects-body").replaceChildren(...rows.map(row));
  element("projects-table").hidden = rows.length === 0;
  const empty = element("projects-empty");
  empty.hidden = rows.length > 0;
  empty.textContent = all.length > 0 ? t("projectsPage.noneInCategory")
    : shown.archived ? t("projectsPage.noneArchived")
    : t("projectsPage.noneYet");
}

const boardOf = (code: string): string => `board.html?project=${encodeURIComponent(code)}`;

/** A project's code as its badge, in its colour (none: the product's own). */
function codeBadge(code: string | null | undefined, tone: string | null | undefined): HTMLElement {
  const badge = textElement("span", code ?? "", "project-code");
  if (tone) badge.dataset["tone"] = tone;
  return badge;
}

/** How a project works: Scrum (it plans sprints, the board shows the running one) or Kanban (the board shows every ticket). */
function methodChip(isScrum: boolean | undefined): HTMLElement {
  const chip = textElement("span", isScrum ? "Scrum" : "Kanban", "project-method");
  chip.dataset["method"] = isScrum ? "scrum" : "kanban";
  chip.title = isScrum ? t("projectsPage.scrumHint") : t("projectsPage.kanbanHint");
  return chip;
}

/** A project on a company setup: its ticket types, workflows and fields are Administration's, shared with others. */
function sharedChip(): HTMLElement {
  const chip = textElement("span", t("projectsPage.sharedSetup"), "project-shared");
  chip.title = t("projectsPage.sharedHint");
  return chip;
}

function row(p: ProjectRowDto): HTMLTableRowElement {
  const tr = cloneRow("project-row");
  cell(tr, "code").append(codeBadge(p.code, p.tone));
  const name = cell(tr, "name");
  name.append(pageLink(boardOf(p.code ?? ""), p.name));
  if (p.categoryName) name.append(textElement("span", p.categoryName, "project-category"));
  const chips = textElement("span", "", "project-chips");
  chips.append(methodChip(p.isScrum));
  if (!p.isIndependent) chips.append(sharedChip());
  cell(tr, "method").append(chips);
  cell(tr, "lead").textContent = p.leadName ?? "";
  cell(tr, "open").textContent = String(p.openCount ?? 0);
  cell(tr, "mine").textContent = String(p.mineCount ?? 0);
  return tr;
}

// ---- New project: a template to start from, how it is set up, then its name, code, lead, category, colour,
// description, workers ----

function wireDialog(): void {
  const dialog = element<HTMLDialogElement>("project-dialog");
  const form = dialog.querySelector("form")!;
  const errorBox = dialog.querySelector<HTMLElement>("[data-error]")!;
  const control = <T extends HTMLElement>(name: string): T => form.elements.namedItem(name) as unknown as T;
  const name = control<HTMLInputElement>("name");
  const code = control<HTMLInputElement>("code");
  const lead = control<HTMLSelectElement>("lead");
  const categorySelect = control<HTMLSelectElement>("category");
  const description = control<HTMLTextAreaElement>("description");
  const setup = control<HTMLSelectElement>("setup");
  const sharedKind = form.querySelector<HTMLInputElement>('input[name="kind"][value="shared"]')!;
  const templates = element("project-templates");
  const tone = element<TonePicker>("project-tone");
  const workers = element<AssigneePicker>("project-workers");
  let codeTyped = false; // once the code is typed by hand, the name no longer suggests it

  dialog.querySelector("[data-close]")?.addEventListener("click", () => dialog.close());
  code.addEventListener("input", () => {
    code.value = code.value.toUpperCase();
    codeTyped = code.value !== "";
  });
  name.addEventListener("input", () => {
    if (!codeTyped) code.value = suggestCode(name.value);
  });
  // A shared setup asks which one (a hidden select is disabled, so it is neither checked nor sent); the templates then
  // show only what they still give, their features.
  const drawKind = (): void => {
    const shared = sharedKind.checked;
    element("project-setup-field").hidden = !shared;
    setup.disabled = !shared;
    setup.required = shared;
    templates.classList.toggle("is-features-only", shared);
  };
  for (const kind of form.querySelectorAll<HTMLInputElement>('input[name="kind"]')) kind.addEventListener("change", drawKind);

  element("new-project").addEventListener("click", async () => {
    let meta: NewProjectFormDto;
    try {
      meta = await getNewProjectForm();
    } catch (error) {
      showError(error);
      return;
    }
    form.reset();
    codeTyped = false;
    errorBox.hidden = true;
    drawTemplates(templates, meta.templates ?? []);
    element("project-templates-none").hidden = (meta.templates ?? []).length > 0;
    lead.replaceChildren(...(meta.people ?? []).map((p) => new Option(p.name ?? "", p.id ?? "")));
    lead.value = meta.leadUserId ?? "";
    categorySelect.replaceChildren(new Option(t("projectsPage.noCategory"), ""), ...(meta.categories ?? []).map((c) => new Option(c.name ?? "", c.id ?? "")));
    categorySelect.closest<HTMLElement>(".field")!.hidden = (meta.categories ?? []).length === 0;
    const setups = meta.setups ?? [];
    setup.replaceChildren(...setups.map((s) => new Option(s.name ?? "", s.id ?? "")));
    sharedKind.disabled = setups.length === 0; // nothing to share yet: only an independent project
    element("project-setups-none").hidden = setups.length > 0;
    drawKind();
    tone.tones = meta.tones ?? [];
    tone.value = null;
    workers.forMembers = true; // people, positions, departments, in neutral words ("N chosen")
    workers.options = meta.targets ?? [];
    workers.value = [];
    dialog.showModal();
    name.focus();
  });

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (!form.reportValidity()) return;
    errorBox.hidden = true;
    try {
      // The template gives the ticket types, the workflow and the features - on a company setup only the features.
      const made = await createProject({
        name: name.value,
        code: code.value,
        leadUserId: lead.value,
        templateId: templates.querySelector<HTMLInputElement>("input:checked")?.value ?? null,
        typeIds: null,
        workflowId: null,
        categoryId: categorySelect.value || null,
        tone: tone.value,
        description: description.value.trim() || null,
        workers: workers.request,
        setupId: sharedKind.checked ? setup.value || null : null,
      });
      location.assign(boardOf(made.code ?? code.value)); // the new project opens on its board (the menu lists it there)
    } catch (error) {
      errorBox.textContent = errorText(error);
      errorBox.hidden = false;
    }
  });
}

// The templates as cards to choose from, grouped by their family (Software, Business) in the order they come; the
// first one is chosen.
function drawTemplates(box: HTMLElement, templates: readonly ProjectTemplateOptionDto[]): void {
  const families = [...new Set(templates.map((template) => template.family ?? ""))];
  box.replaceChildren(...families.map((family) => {
    const group = document.createElement("div");
    group.className = "project-template-group";
    group.dataset["family"] = family;
    const cards = document.createElement("div");
    cards.className = "project-template-cards";
    cards.append(...templates.filter((template) => (template.family ?? "") === family).map((template) => templateCard(template, template === templates[0])));
    group.append(textElement("span", familyName(family), "project-template-family"), cards);
    return group;
  }));
}

function templateCard(template: ProjectTemplateOptionDto, chosen: boolean): HTMLLabelElement {
  const card = document.createElement("label");
  card.className = "project-template";
  const radio = document.createElement("input");
  radio.type = "radio";
  radio.name = "template";
  radio.value = template.id ?? "";
  radio.checked = chosen;
  radio.required = true;
  const head = document.createElement("span");
  head.className = "project-template-head";
  head.append(textElement("strong", template.name ?? ""), methodChip(template.isScrum));
  card.append(radio, head);
  if (template.description) card.append(textElement("span", template.description, "project-template-text"));
  const features = template.features ?? [];
  if (features.length > 0) {
    const chips = document.createElement("span");
    chips.className = "project-template-features";
    chips.append(...features.map((f) => {
      const chip = textElement("span", featureName(f), "feature-chip");
      chip.dataset["feature"] = f;
      return chip;
    }));
    card.append(chips);
  }
  const types = (template.types ?? []).join(", ");
  const line = [types, template.workflow ? t("projectsPage.follows", { workflow: template.workflow }) : ""].filter((part) => part !== "").join(" · ");
  if (line) card.append(textElement("span", line, "project-template-types"));
  return card;
}

// A code suggested from the name while the person has not typed one: the words' first letters ("ERP Development" →
// "ED"), or a single word's first three. Only a suggestion - the backend checks the code it is given.
function suggestCode(name: string): string {
  const plain = name.replace(/ı/g, "i").normalize("NFD").replace(/[̀-ͯ]/g, "").toUpperCase().replace(/[^A-Z0-9]+/g, " ");
  const words = plain.split(" ").filter((w) => w !== "");
  const code = words.length > 1 ? words.map((w) => w[0] ?? "").join("") : (words[0] ?? "").slice(0, 3);
  return code.replace(/^[0-9]+/, "").slice(0, 10);
}

// ---- The trash: removed projects, each brought back with "Restore" ------------------------------

function wireTrash(): void {
  const dialog = element<HTMLDialogElement>("trash-dialog");
  const errorBox = dialog.querySelector<HTMLElement>("[data-error]")!;
  dialog.querySelector("[data-close]")?.addEventListener("click", () => dialog.close());

  const draw = (trash: readonly TrashedProjectDto[]): void => {
    element("trash-list").replaceChildren(...trash.map((p) => {
      const item = document.createElement("li");
      item.className = "project-trash-row";
      const restore = textElement("button", t("projectsPage.restore"), "btn-secondary");
      restore.type = "button";
      restore.addEventListener("click", async () => {
        errorBox.hidden = true;
        restore.disabled = true;
        try {
          draw(await restoreProject(p.id ?? ""));
          await load(); // the project is back in the list
        } catch (error) {
          errorBox.textContent = errorText(error);
          errorBox.hidden = false;
          restore.disabled = false;
        }
      });
      item.append(codeBadge(p.code, null), textElement("strong", p.name ?? ""),
        textElement("span", t("projectsPage.removed", { moment: formatDate(p.removedAt) }), "project-trash-when"), restore);
      return item;
    }));
    element("trash-empty").hidden = trash.length > 0;
  };

  element("projects-trash").addEventListener("click", async () => {
    hideError();
    try {
      const trash = await getProjectTrash();
      errorBox.hidden = true;
      draw(trash);
      dialog.showModal();
    } catch (error) {
      showError(error);
    }
  });
}
