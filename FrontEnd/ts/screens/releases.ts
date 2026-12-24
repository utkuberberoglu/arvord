import { getReleases, saveComponents, saveVersions, setVersionReleased } from "../api/projects.js";
import type { ProjectReleasesDto, ReleaseComponentDto, ReleaseVersionDto } from "../api/types.js";
import type { ProjectTabs } from "../components/project-tabs.js";
import type { TicketCreate } from "../components/ticket-create.js";
import { avatar, element, errorText, formatDay, hideError, showError, textElement } from "../dom.js";
import { t } from "../i18n.js";
import { followProject } from "../live.js";

// A project's releases (releases.html?project=ERP): its versions and its components, each list a card. Everyone who sees
// the project reads them - a version's state (and Late), its days and a bar of its tickets done (by their fix version), a
// component's lead and tickets. Whoever administers it (ProjectReleasesDto.canChange) edits a list in place and saves it
// whole; a row taken away goes with the save, and its tickets lose it. Releasing a version asks its day and where its
// unfinished tickets go. Every answer is the whole page afterwards; what is late, counted or allowed is the backend's.

const code = new URLSearchParams(location.search).get("project") ?? "";
let shown: ProjectReleasesDto = {};
let versions: ReleaseVersionDto[] = [];     // the Versions card as edited now
let components: ReleaseComponentDto[] = []; // the Components card as edited now
let removing: object | null = null;         // the row asked to be removed, waiting for a yes
let releasing = "";                         // the version the Release window is for
let saving = false;

// A list here has changes not saved yet.
const edited = (): boolean =>
  JSON.stringify(versions) !== JSON.stringify(shown.versions ?? []) || JSON.stringify(components) !== JSON.stringify(shown.components ?? []);

export async function renderReleases(): Promise<void> {
  element("project-tabs").addEventListener("create-ticket", () => void element<TicketCreate>("ticket-create").open(code));
  element("ticket-create").addEventListener("ticket-created", () => void send(() => getReleases(code), false));
  element("version-add").addEventListener("click", () => {
    versions.push({ name: "", isArchived: false, tickets: 0, done: 0 });
    drawVersions();
    element("versions").querySelector<HTMLInputElement>(".definition-row:last-child input")?.focus();
  });
  element("component-add").addEventListener("click", () => {
    components.push({ name: "", tickets: 0 });
    drawComponents();
    element("components").querySelector<HTMLInputElement>(".definition-row:last-child input")?.focus();
  });
  element("versions-save").addEventListener("click", () => void send(() => saveVersions(code, versions.map((v) => ({
    id: v.id ?? null,
    name: v.name ?? "",
    description: v.description || null,
    startDate: v.startDate || null,
    releaseDate: v.releaseDate || null,
    archived: v.isArchived === true,
  })))));
  element("components-save").addEventListener("click", () => void send(() => saveComponents(code, components.map((c) => ({
    id: c.id ?? null,
    name: c.name ?? "",
    description: c.description || null,
    leadUserId: c.leadUserId || null,
  })))));
  wireRelease();
  await send(() => getReleases(code), false);
  // Someone else's change on the project is read again - not while a list here has changes not saved, or one is on its way.
  followProject(() => shown.project?.id, () => send(() => getReleases(code), false), () => saving || edited());
}

// Loads or saves; the answer is the whole page (a refused save keeps what is being edited).
async function send(request: () => Promise<ProjectReleasesDto>, changing = true): Promise<void> {
  if (saving) return;
  saving = true;
  element("releases-saving").textContent = changing ? t("common.saving") : "";
  hideError();
  try {
    shown = await request();
    render();
  } catch (error) {
    showError(error);
  } finally {
    saving = false;
    element("releases-saving").textContent = "";
  }
}

function render(): void {
  element<ProjectTabs>("project-tabs").project = shown.project;
  document.title = t("releasesPage.docTitle", { name: shown.project?.name ?? "" });
  element("releases").hidden = false;
  for (const actions of document.querySelectorAll<HTMLElement>("[data-change]")) actions.hidden = shown.canChange !== true;
  versions = (shown.versions ?? []).map((v) => ({ ...v }));
  components = (shown.components ?? []).map((c) => ({ ...c }));
  removing = null;
  drawVersions();
  drawComponents();
}

// ---- Versions -------------------------------------------------------------------------------------

function drawVersions(): void {
  element("versions").replaceChildren(...versions.map(versionRow));
  element("versions-none").hidden = versions.length > 0;
}

// A version as a tile: its name, its state (and Late), its days, its description and its tickets done; to whoever
// administers the project its name, days, description and Archived as controls, its place, Release / Unrelease and ×.
function versionRow(v: ReleaseVersionDto, index: number): HTMLLIElement {
  const item = document.createElement("li");
  item.className = "definition-row";
  const state = textElement("span", v.isArchived ? t("releasesPage.archived") : v.isReleased ? t("releasesPage.released") : t("releasesPage.unreleased"), "ticket-status");
  state.dataset["category"] = v.isArchived ? "ToDo" : v.isReleased ? "Done" : "InProgress";
  const chips = v.isLate ? [state, textElement("span", t("releasesPage.late"), "ticket-status is-late")] : [state];
  if (shown.canChange !== true) {
    item.append(textElement("strong", v.name ?? ""), ...chips,
      textElement("span", t("releasesPage.days", { start: formatDay(v.startDate), release: formatDay(v.releaseDate) }), "ticket-note"));
    if (v.description) item.append(textElement("p", v.description, "definition-choices ticket-note"));
    item.append(progress(v));
    return item;
  }
  const archived = document.createElement("input");
  archived.type = "checkbox";
  archived.checked = v.isArchived === true;
  archived.addEventListener("change", () => (v.isArchived = archived.checked));
  const archive = textElement("label", "", "check-chip");
  archive.title = t("releasesPage.archivedHint");
  archive.append(archived, t("releasesPage.archived"));
  item.append(
    field("text", v.name, t("common.name"), (value) => (v.name = value), t("releasesPage.newVersion")),
    ...chips,
    field("date", v.startDate, t("releasesPage.startDateOf", { name: v.name || t("releasesPage.theVersion") }), (value) => (v.startDate = value || null)),
    field("date", v.releaseDate, t("releasesPage.releaseDateOf", { name: v.name || t("releasesPage.theVersion") }), (value) => (v.releaseDate = value || null)),
    archive,
    small("↑", t("releasesPage.moveUp"), index === 0, () => {
      [versions[index - 1], versions[index]] = [versions[index]!, versions[index - 1]!];
      drawVersions();
    }),
    small("↓", t("releasesPage.moveDown"), index === versions.length - 1, () => {
      [versions[index + 1], versions[index]] = [versions[index]!, versions[index + 1]!];
      drawVersions();
    }),
  );
  // Only a saved version is released (the window) or taken back; the answer reads both lists again, so changes are saved first.
  if (v.id) {
    const id = v.id;
    const label = v.isReleased ? t("releasesPage.unreleaseNamed", { name: v.name ?? "" }) : t("releasesPage.releaseNamed", { name: v.name ?? "" });
    item.append(small(v.isReleased ? t("releasesPage.unrelease") : t("releasesPage.releaseAsk"), label, false, () => {
      if (edited()) showError(new Error(t("releasesPage.saveFirst")));
      else if (v.isReleased) void send(() => setVersionReleased(code, id, { released: false }));
      else openRelease(v);
    }));
  }
  item.append(removal(versions, v, drawVersions),
    field("text", v.description, t("releasesPage.descriptionOf", { name: v.name || t("releasesPage.theVersion") }), (value) => (v.description = value),
      t("releasesPage.versionHint"), "definition-choices"),
    progress(v));
  return item;
}

// How many of the version's tickets (by their fix version) are done.
function doneWords(v: ReleaseVersionDto): string {
  const total = v.tickets ?? 0;
  return total === 0 ? t("releasesPage.noTickets") : t(total === 1 ? "releasesPage.doneOne" : "releasesPage.doneMany", { done: v.done ?? 0, count: total });
}

// The same as a bar, with the words - and, saved, the link to the version's report (its tickets, what it shipped, its burndown).
function progress(v: ReleaseVersionDto): HTMLElement {
  const total = v.tickets ?? 0;
  const done = v.done ?? 0;
  const words = doneWords(v);
  const bar = document.createElement("div");
  bar.className = "ticket-time-bar";
  bar.setAttribute("role", "img");
  bar.setAttribute("aria-label", words);
  const fill = document.createElement("span");
  fill.style.width = `${total === 0 ? 0 : Math.round((done / total) * 100)}%`;
  bar.append(fill);
  const box = document.createElement("div");
  box.className = "release-progress";
  const note = textElement("span", words, "ticket-note");
  if (v.id) {
    const report = textElement("a", t("releasesPage.report"));
    report.href = `reports.html?project=${encodeURIComponent(code)}&report=version&version=${encodeURIComponent(v.id)}`;
    note.append(" · ", report);
  }
  box.append(bar, note);
  return box;
}

function releaseForm(): { dialog: HTMLDialogElement; form: HTMLFormElement; day: HTMLInputElement; moveTo: HTMLSelectElement; error: HTMLElement } {
  const dialog = element<HTMLDialogElement>("release-dialog");
  const form = dialog.querySelector("form")!;
  return {
    dialog,
    form,
    day: form.elements.namedItem("day") as HTMLInputElement,
    moveTo: form.elements.namedItem("moveTo") as HTMLSelectElement,
    error: dialog.querySelector<HTMLElement>("[data-error]")!,
  };
}

function wireRelease(): void {
  const { dialog, form, day, moveTo, error } = releaseForm();
  dialog.querySelector("[data-close]")?.addEventListener("click", () => dialog.close());
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (!form.reportValidity()) return;
    error.hidden = true;
    try {
      shown = await setVersionReleased(code, releasing, { released: true, releaseDate: day.value, moveOpenTo: moveTo.value || null });
      dialog.close();
      render();
    } catch (failure) {
      error.textContent = errorText(failure);
      error.hidden = false;
    }
  });
}

// The Release window: the day (today unless changed) and another unreleased version the unfinished tickets move to, or none.
function openRelease(v: ReleaseVersionDto): void {
  const { dialog, day, moveTo, error } = releaseForm();
  releasing = v.id ?? "";
  element("release-dialog-title").textContent = t("releasesPage.releaseNamed", { name: v.name ?? "" });
  element("release-text").textContent = `${doneWords(v)}.`;
  day.value = new Date().toLocaleDateString("en-CA"); // yyyy-MM-dd, the person's day
  moveTo.replaceChildren(new Option(t("releasesPage.keepOnIt"), ""),
    ...versions.filter((o) => o.id && o.id !== v.id && !o.isReleased && !o.isArchived).map((o) => new Option(o.name ?? "", o.id ?? "")));
  error.hidden = true;
  dialog.showModal();
}

// ---- Components -----------------------------------------------------------------------------------

function drawComponents(): void {
  element("components").replaceChildren(...components.map(componentRow));
  element("components-none").hidden = components.length > 0;
}

// A component as a tile: its name, lead, tickets and description - controls for whoever administers the project.
function componentRow(c: ReleaseComponentDto): HTMLLIElement {
  const item = document.createElement("li");
  item.className = "definition-row";
  const count = c.tickets ?? 0;
  const tickets = textElement("span", t(count === 1 ? "backlogPage.ticketOne" : "backlogPage.ticketMany", { count }), "settings-chip is-own");
  if (shown.canChange !== true) {
    item.append(textElement("strong", c.name ?? ""), tickets);
    if (c.leadName) item.append(avatar(c.leadName, c.leadUserId), c.leadName);
    if (c.description) item.append(textElement("p", c.description, "definition-choices ticket-note"));
    return item;
  }
  const people = shown.people ?? [];
  const lead = document.createElement("select");
  lead.setAttribute("aria-label", t("releasesPage.leadOf", { name: c.name || t("releasesPage.theComponent") }));
  lead.replaceChildren(new Option(t("releasesPage.noLead"), ""), ...people.map((p) => new Option(p.name ?? "", p.id ?? "")));
  // A lead who is no longer listed stays shown until another is chosen.
  if (c.leadUserId && !people.some((p) => p.id === c.leadUserId)) lead.add(new Option(c.leadName ?? "", c.leadUserId), 1);
  lead.value = c.leadUserId ?? "";
  lead.addEventListener("change", () => (c.leadUserId = lead.value || null));
  item.append(
    field("text", c.name, t("common.name"), (value) => (c.name = value), t("releasesPage.newComponent")),
    lead,
    tickets,
    removal(components, c, drawComponents),
    field("text", c.description, t("releasesPage.descriptionOf", { name: c.name || t("releasesPage.theComponent") }), (value) => (c.description = value),
      t("releasesPage.componentHint"), "definition-choices"),
  );
  return item;
}

// ---- Shared pieces --------------------------------------------------------------------------------

function field(
  type: "text" | "date", value: string | null | undefined, label: string, set: (value: string) => void, placeholder = "", className = "",
): HTMLInputElement {
  const input = document.createElement("input");
  input.type = type;
  input.value = value ?? "";
  input.placeholder = placeholder;
  input.className = className;
  input.setAttribute("aria-label", label);
  input.addEventListener(type === "date" ? "change" : "input", () => set(input.value));
  return input;
}

function small(text: string, label: string, disabled: boolean, run: () => void): HTMLButtonElement {
  const button = textElement("button", text, "btn-link");
  button.type = "button";
  button.disabled = disabled;
  button.title = label;
  button.setAttribute("aria-label", label);
  button.addEventListener("click", run);
  return button;
}

// A row's ×: a saved one asks first (the tickets that have it lose it), a new one goes at once - either only with Save.
function removal<T extends { id?: string; name?: string | null }>(list: T[], row: T, redraw: () => void): HTMLElement {
  const name = row.name || t("releasesPage.it");
  const remove = (): void => {
    list.splice(list.indexOf(row), 1);
    removing = null;
    redraw();
  };
  if (removing !== row) {
    return small("×", t("releasesPage.removeNamed", { name }), false, () => {
      if (!row.id) return remove();
      removing = row;
      redraw();
    });
  }
  const ask = textElement("span", t("releasesPage.removeAsk", { name }), "definition-choices");
  ask.append(small(t("backlogPage.keepIt"), t("backlogPage.keepIt"), false, () => {
    removing = null;
    redraw();
  }), " ", small(t("common.remove"), t("releasesPage.removeNamed", { name }), false, remove));
  return ask;
}
