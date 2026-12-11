// <bpm-org-chart> draws the organization: departments as boxes in their parent-department tree,
// each box holding its own positions as a tree by manager position, people listed inside positions.
// Only rows with InChart (computed by the backend) are drawn; the rest wait in the page's lists.
// A manager in another department is not drawn as a line; its name is written on the card.
// Every connector enters its child from the top. Positions on the same level sit side by side;
// sub-departments that have no sub-departments of their own hang in one column under their parent
// (the "mixed" layout of common org chart tools), so the chart grows down instead of sideways.
//
// The component only draws; it stays light (one element per person, no shadows) so hundreds of
// people render at once. The page handles clicks, drag and drop and search through attributes:
//   editable:   data-action="edit", data-type="department" | "position" | "user", data-id
//   draggables: made by draggable() below, which the page's lists use too
//   drop areas: data-drop="department" | "position", data-id
//   searchable: data-name
// Assign `data` to render.
//
// Colours (Sally, 2026-10-29, Monday's coloured groups): a department takes its division's colour - the top department under
// the root it belongs to - in its band, its edge, its positions' heads and the lines inside it; the root is navy. People
// show with their picture (or their initials in their own colour).
import type { OrgDepartmentDto, OrgPositionDto, OrgUserDto, OrganizationDto } from "../api/types.js";
import { avatar, textElement } from "../dom.js";
import { t } from "../i18n.js";

interface Context {
  positionsByDepartment: Map<string, OrgPositionDto[]>;
  peopleByPosition: Map<string, OrgUserDto[]>;
  positions: Map<string, OrgPositionDto>;
  userNames: Map<string, string>;
  divisions: Map<string, string>;
}

// How many division colours there are (--org-tone-1 … --org-tone-8 in tokens.css); more divisions take them again.
const TONES = 8;

/**
 * Each department's colour: its division's (the top department under the root it belongs to), "1" … "8" in the order the
 * divisions come; the root (and a department outside any division) "0", navy. The chart and the page's lists read it.
 */
export function departmentTones(departments: readonly OrgDepartmentDto[]): Map<string, string> {
  const byId = new Map(departments.map((d) => [d.id ?? "", d]));
  const divisionOf = (department: OrgDepartmentDto): OrgDepartmentDto => {
    let at = department;
    const seen = new Set<string>();
    for (;;) {
      const parent = byId.get(at.parentDepartmentId ?? "");
      if (parent === undefined || parent.isRoot || seen.has(at.id ?? "")) return at;
      seen.add(at.id ?? "");
      at = parent;
    }
  };
  const divisions = departments.filter((d) => !d.isRoot && !d.isDeleted && divisionOf(d) === d);
  const tones = new Map(divisions.map((d, i) => [d.id ?? "", String((i % TONES) + 1)]));
  return new Map(departments.map((d) => [d.id ?? "", d.isRoot ? "0" : tones.get(divisionOf(d).id ?? "") ?? "0"]));
}

export class OrgChart extends HTMLElement {
  #data: OrganizationDto | null = null;

  get data(): OrganizationDto | null {
    return this.#data;
  }

  set data(value: OrganizationDto | null) {
    this.#data = value;
    this.render();
  }

  private render(): void {
    const departments = (this.#data?.departments ?? []).filter((d) => d.inChart);
    const positions = (this.#data?.positions ?? []).filter((p) => p.inChart);
    const users = this.#data?.users ?? [];

    if (departments.length === 0) {
      this.replaceChildren(textElement("p", t("orgChart.noDepartments"), "empty"));
      return;
    }

    const context: Context = {
      positionsByDepartment: groupBy(positions, (p) => p.departmentId ?? ""),
      peopleByPosition: groupBy(users.filter((u) => u.inChart), (u) => u.positionId ?? ""),
      positions: new Map(positions.map((p) => [p.id ?? "", p])),
      userNames: new Map(users.filter((u) => !u.isDeleted).map((u) => [u.id ?? "", fullName(u)])),
      divisions: departmentTones(this.#data?.departments ?? []),
    };

    this.replaceChildren(
      ...forest(departments, (d) => d.id ?? "", (d) => d.parentDepartmentId ?? "", (d) => departmentBox(d, context), true),
    );
  }
}

function departmentBox(department: OrgDepartmentDto, context: Context): HTMLElement {
  const box = document.createElement("section");
  box.className = "org-dept";
  Object.assign(box.dataset, { drop: "department", id: department.id ?? "", division: context.divisions.get(department.id ?? "") ?? "0" });

  const header = draggable(editable(document.createElement("header"), "department", department.id, department.name), { kind: "department", item: department });
  header.className = "org-dept-header";
  const manager = context.userNames.get(department.managerUserId ?? "");
  const meta = [t("orgChart.peopleCount", { count: department.userCount ?? 0 }), manager ? t("orgChart.manager", { name: manager }) : ""]
    .filter(Boolean)
    .join(" · ");
  header.append(textElement("strong", department.name ?? ""), textElement("span", meta));

  const body = document.createElement("div");
  body.className = "org-dept-body";
  const positions = context.positionsByDepartment.get(department.id ?? "") ?? [];
  if (positions.length === 0) {
    body.append(textElement("span", t("orgChart.noPositions"), "vacant"));
  } else {
    body.append(...forest(positions, (p) => p.id ?? "", (p) => p.managerPositionId ?? "", (p) => positionCard(p, context), false));
  }

  box.append(header, body);
  return box;
}

function positionCard(position: OrgPositionDto, context: Context): HTMLElement {
  const card = draggable(document.createElement("div"), { kind: "position", item: position });
  card.className = "org-node";
  card.dataset["drop"] = "position";
  const header = document.createElement("div");
  header.className = "org-node-header";
  header.append(editable(textElement("span", position.name ?? "", "org-node-name"), "position", position.id, position.name));

  const manager = context.positions.get(position.managerPositionId ?? "");
  if (manager !== undefined && manager.departmentId !== position.departmentId) {
    const label = textElement("span", `↑ ${manager.name ?? ""}`, "org-node-manager");
    label.title = t("orgChart.reportsTo", { name: manager.name ?? "" });
    header.append(label);
  }

  card.append(header, peopleList(context.peopleByPosition.get(position.id ?? "") ?? [], t("orgChart.vacant")));
  return card;
}

function peopleList(people: OrgUserDto[], emptyText: string): HTMLElement {
  if (people.length === 0) {
    return textElement("span", emptyText, "vacant");
  }
  const list = document.createElement("ul");
  list.className = "org-people";
  for (const user of people) {
    const name = fullName(user);
    const item = draggable(editable(document.createElement("li"), "user", user.id, name), { kind: "user", item: user });
    item.title = user.email ?? "";
    item.append(avatar(name, user.id), ...(user.isAdmin ? [adminMark()] : []), textElement("span", name, "org-person-name"));
    list.append(item);
  }
  return list;
}

// Makes an element a drag source for the page's drag and drop, in the chart and in the lists alike:
// data-kind tells what is dragged, data-id which one, data-in-chart whether it is placed, and where
// it hangs now (data-parent for a department, data-manager + data-department for a position,
// data-position for a user). The root department and deleted rows are never drag sources.
export function draggable<T extends HTMLElement>(element: T, drag: Drag): T {
  const { item } = drag;
  if (item.isDeleted || (drag.kind === "department" && drag.item.isRoot)) {
    return element;
  }
  element.draggable = true;
  element.dataset["inChart"] = item.inChart ? "true" : "";
  const where =
    drag.kind === "department" ? { parent: drag.item.parentDepartmentId ?? "" }
    : drag.kind === "position" ? { manager: drag.item.managerPositionId ?? "", department: drag.item.departmentId ?? "", fixed: drag.item.isAdministrator ? "true" : "" }
    : { position: drag.item.positionId ?? "", admin: drag.item.isAdmin ? "true" : "" };
  Object.assign(element.dataset, { kind: drag.kind, id: item.id ?? "" }, where);
  return element;
}

// The administrator mark: two yellow corporal chevrons, used in the chart and in the lists alike.
export function adminMark(): SVGSVGElement {
  const ns = "http://www.w3.org/2000/svg";
  const svg = document.createElementNS(ns, "svg");
  svg.setAttribute("class", "admin-mark");
  svg.setAttribute("viewBox", "0 0 12 12");
  svg.setAttribute("role", "img");
  svg.setAttribute("aria-label", t("userMenu.administrator"));
  const title = document.createElementNS(ns, "title");
  title.textContent = t("userMenu.administrator");
  svg.append(title);
  for (const d of ["M 1.5 6 L 6 3 L 10.5 6", "M 1.5 10 L 6 7 L 10.5 10"]) {
    for (const layer of ["edge", "fill"]) {
      const path = document.createElementNS(ns, "path");
      path.setAttribute("d", d);
      path.setAttribute("class", `admin-mark-${layer}`);
      svg.append(path);
    }
  }
  return svg;
}

export type Drag =
  | { kind: "department"; item: OrgDepartmentDto }
  | { kind: "position"; item: OrgPositionDto }
  | { kind: "user"; item: OrgUserDto };

// Marks an element as a keyboard-reachable "open the edit form" target that search can find.
function editable<T extends HTMLElement>(element: T, type: string, id: string | undefined, name: string | null | undefined): T {
  element.tabIndex = 0;
  element.setAttribute("role", "button");
  Object.assign(element.dataset, { action: "edit", type, id: id ?? "", name: name ?? "" });
  return element;
}

// One <ul class="tree"> per root. An item whose parent is not among `items` is a root, so a position
// reporting to another department starts its own tree in its department box. A cycle is drawn once.
// With `columnLeaves`, several children that are all leaves hang in one column (.tree-column).
function forest<T>(
  items: T[],
  idOf: (item: T) => string,
  parentOf: (item: T) => string,
  draw: (item: T) => HTMLElement,
  columnLeaves: boolean,
): HTMLUListElement[] {
  const ids = new Set(items.map(idOf));
  const children = groupBy(items, (item) => (ids.has(parentOf(item)) ? parentOf(item) : ""));
  const drawn = new Set<string>();
  const isLeaf = (item: T): boolean => (children.get(idOf(item)) ?? []).length === 0;

  const branch = (item: T): HTMLLIElement => {
    drawn.add(idOf(item));
    const li = document.createElement("li");
    li.className = "tree-item";
    li.append(draw(item));
    const kids = (children.get(idOf(item)) ?? []).filter((kid) => !drawn.has(idOf(kid)));
    if (kids.length > 0) {
      const ul = document.createElement("ul");
      ul.className = columnLeaves && kids.length > 1 && kids.every(isLeaf) ? "tree-column" : "tree-children";
      ul.append(...kids.map(branch));
      li.append(ul);
    }
    return li;
  };

  const trees: HTMLUListElement[] = [];
  for (const item of [...(children.get("") ?? []), ...items]) {
    if (drawn.has(idOf(item))) {
      continue;
    }
    trees.push(single(branch(item)));
  }
  return trees;
}

function single(content: HTMLElement): HTMLUListElement {
  const ul = document.createElement("ul");
  ul.className = "tree";
  if (content instanceof HTMLLIElement) {
    ul.append(content);
  } else {
    const li = document.createElement("li");
    li.className = "tree-item";
    li.append(content);
    ul.append(li);
  }
  return ul;
}

export function fullName(user: OrgUserDto): string {
  return `${user.firstName ?? ""} ${user.lastName ?? ""}`.trim();
}

function groupBy<T>(items: T[], key: (item: T) => string): Map<string, T[]> {
  const groups = new Map<string, T[]>();
  for (const item of items) {
    const group = groups.get(key(item));
    if (group === undefined) {
      groups.set(key(item), [item]);
    } else {
      group.push(item);
    }
  }
  return groups;
}

customElements.define("bpm-org-chart", OrgChart);
