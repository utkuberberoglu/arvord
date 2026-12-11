import { hasFeature, type ProjectFeature } from "../api/projects.js";
import type { ProjectHeaderDto } from "../api/types.js";
import { textElement } from "../dom.js";
import { t, type TextKey } from "../i18n.js";

// <bpm-project-tabs active="board"> - the bar every page of a project shares (the work tracker): which project it
// is (its code in its colour), its pages (Board, Backlog, Tickets, Releases, Settings) and its main action, "Create ticket". The
// project and what the caller may do in it come from the page's own answer (ProjectHeaderDto): Backlog shows when the
// project has it on, "Create ticket" for someone who may create tickets in it, Settings for someone who administers it. An
// archived project says so ("Archived · read only") and has no "Create ticket"; its Settings stay one click away, where
// whoever administers it brings it back. (The menu's Projects item is marked by the page itself, active="projects".)
// "Create ticket" only announces itself (create-ticket); the page opens the window. A page opened with a project's
// former code gets the current one in its address (the backend found the project by the old one).

interface Tab {
  key: string;
  label: TextKey;
  /** The page's file. */
  page: string;
  /** Only for someone who administers the project (or, on an archived one, may bring it back). */
  admin?: boolean;
  /** Only when the project has this feature on. */
  feature?: ProjectFeature;
}

const TABS: readonly Tab[] = [
  { key: "board", label: "projectTabs.board", page: "board.html" },
  { key: "backlog", label: "projectTabs.backlog", page: "backlog.html", feature: "Backlog" },
  { key: "tickets", label: "projectTabs.tickets", page: "tickets.html" },
  { key: "releases", label: "projectTabs.releases", page: "releases.html" },
  { key: "reports", label: "projectTabs.reports", page: "reports.html", feature: "Sprints" },
  { key: "settings", label: "common.settings", page: "project-settings.html", admin: true },
];

// A feature's name in the screens' language (the backend names them: Backlog, Sprints, Estimation; one not listed keeps its own).
const FEATURE_NAMES: Readonly<Record<string, TextKey>> = {
  Backlog: "projectTabs.backlog",
  Sprints: "projectTabs.sprints",
  Estimation: "projectTabs.estimation",
};

export function featureName(feature: string): string {
  const key = FEATURE_NAMES[feature];
  return key ? t(key) : feature;
}

// A project template's family in the screens' language (the backend's Software, Business; one not listed keeps its own).
const FAMILY_NAMES: Readonly<Record<string, TextKey>> = {
  Software: "projectTabs.familySoftware",
  Business: "projectTabs.familyBusiness",
};

export function familyName(family: string): string {
  const key = FAMILY_NAMES[family];
  return key ? t(key) : family;
}

export class ProjectTabs extends HTMLElement {
  #project: ProjectHeaderDto | null = null;

  /** The project the page is about, with what the caller may do in it. */
  set project(project: ProjectHeaderDto | null | undefined) {
    this.#project = project ?? null;
    this.render();
  }

  private render(): void {
    const project = this.#project;
    if (project === null) {
      this.replaceChildren();
      return;
    }
    const code = project.code ?? "";
    const params = new URLSearchParams(location.search);
    if (code && params.get("project") !== code) {
      params.set("project", code);
      history.replaceState(null, "", `${location.pathname}?${params.toString()}`);
    }
    const name = document.createElement("div");
    name.className = "project-name";
    const badge = textElement("span", code, "project-code");
    if (project.tone) badge.dataset["tone"] = project.tone;
    name.append(badge, textElement("h1", project.name ?? ""));
    if (project.isArchived) name.append(textElement("span", t("projectTabs.archived"), "project-archived-chip"));

    const tabs = document.createElement("nav");
    tabs.className = "design-tabs";
    tabs.setAttribute("aria-label", t("projectTabs.pages"));
    const active = this.getAttribute("active");
    for (const tab of TABS) {
      if (tab.admin && !project.canAdmin && !project.isArchived) continue;
      if (tab.feature && !hasFeature(project, tab.feature)) continue;
      const link = textElement("a", t(tab.label));
      link.href = `${tab.page}?project=${encodeURIComponent(code)}`;
      if (tab.key === active) {
        link.classList.add("is-active");
        link.setAttribute("aria-current", "page");
      }
      tabs.append(link);
    }

    this.replaceChildren(name, tabs);
    // The caller's detailed permission (ProjectHeaderDto.allowed: none on an archived project).
    if (project.allowed?.includes("ticket.create") === true && !project.isArchived) {
      const create = textElement("button", t("projectTabs.createTicket"), "btn-primary");
      create.type = "button";
      create.addEventListener("click", () => this.dispatchEvent(new CustomEvent("create-ticket", { bubbles: true })));
      this.append(create);
    }
  }
}

customElements.define("bpm-project-tabs", ProjectTabs);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-project-tabs": ProjectTabs;
  }
}
