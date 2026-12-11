import {
  createDepartment,
  createPosition,
  createUser,
  deleteDepartment,
  deletePosition,
  deleteUser,
  getOrganization,
  moveUserToPosition,
  removeDepartmentFromChart,
  removePositionFromChart,
  restoreDepartment,
  restorePosition,
  restoreUser,
  setPositionDepartment,
  setPositionManager,
  updateDepartment,
  updatePosition,
  updateUser,
} from "../api/organization.js";
import { getPersonSignIn, makeSignInLink, unlockSignIn } from "../api/auth.js";
import type {
  OrgDepartmentDto,
  OrgPositionDto,
  OrgUserDto,
  OrganizationDto,
  PersonSignInDto,
  SaveDepartmentRequest,
  SavePositionRequest,
  SaveUserRequest,
} from "../api/types.js";
import { adminMark, departmentTones, draggable, fullName, type OrgChart } from "../components/org-chart.js";
import { wireZoomButtons, type ZoomView } from "../components/zoom-view.js";
import { avatar, element, errorText, formatDate, hideError, showError, textElement } from "../dom.js";
import { t } from "../i18n.js";

// Organization screen. Left: departments, positions and people lists with add / edit / delete;
// items outside the chart head each list, deleted ones stay greyed at the end with Restore.
// Right: <bpm-org-chart> inside <bpm-zoom-view> with drag and drop; clicking a name opens its form.
// Placed items leave the chart by right-click "Remove from chart" or by dragging them to their own
// list; that is not deleting, which only the lists offer.
// Every change is one request whose response is the fresh organization; the screen re-renders
// from it and never patches local state. One search box filters the lists and marks the chart.

type Change = () => Promise<OrganizationDto>;
type EntityType = "department" | "position" | "user";

interface Option {
  value: string;
  label: string;
}

interface FormSpec {
  dialog: string;
  title: string;
  text?: string;
  values?: Record<string, string>;
  options?: Record<string, Option[]>;
  submit: (fields: Record<string, string>) => Promise<OrganizationDto>;
}

let org: OrganizationDto = {};
let dragging: HTMLElement | null = null;
let highlighted: HTMLElement | null = null;
let saving = false;
let matches: HTMLElement[] = [];
let current = -1;

export async function renderOrganization(): Promise<void> {
  const page = element("app");
  wireDragAndDrop(page);
  wireButtons(page);
  wireContextMenu(page);
  wireZoom();
  wireSearch();
  try {
    render(await getOrganization());
  } catch (error) {
    showError(error);
  }
}

function render(next: OrganizationDto): void {
  org = next;
  element<OrgChart>("org-chart").data = org;

  const departmentNames = nameMap(departments());
  const positionNames = nameMap(positions());
  // A department's and a position's row carry their division's colour, as in the chart; a person their picture.
  const divisions = departmentTones(departments());

  // Every list row can be dragged onto the chart, like the chart's own items.
  fillList("department", departments(), (d) => {
    const row = draggable(
      entityRow("department", d, d.name, d.isRoot ? t("organizationPage.topDepartment")
        : t("organizationPage.positionsPeople", { positions: d.positionCount ?? 0, people: d.userCount ?? 0 })),
      { kind: "department", item: d },
    );
    row.dataset["division"] = divisions.get(d.id ?? "") ?? "0";
    return row;
  });
  fillList("position", positions(), (p) => {
    const row = draggable(entityRow("position", p, p.name, departmentNames.get(p.departmentId ?? "") ?? ""), { kind: "position", item: p });
    row.dataset["division"] = divisions.get(p.departmentId ?? "") ?? "0";
    return row;
  });
  fillList("user", users(), (u) => {
    const row = draggable(entityRow("user", u, fullName(u), positionNames.get(u.positionId ?? "") ?? ""), { kind: "user", item: u });
    if (u.isAdmin) {
      row.querySelector(".entity-text strong")?.prepend(adminMark());
    }
    row.prepend(avatar(fullName(u), u.id));
    return row;
  });
  applySearch(false);
}

// ---- Lists ---------------------------------------------------------------------------------

const LISTS: Record<EntityType, { list: string; count: string; offCount: string }> = {
  department: { list: "department-list", count: "department-count", offCount: "department-off-count" },
  position: { list: "position-list", count: "position-count", offCount: "position-off-count" },
  user: { list: "people-list", count: "people-count", offCount: "people-off-count" },
};

// Order: outside the chart first (they wait to be placed), then placed, then deleted.
function fillList<T extends { isDeleted?: boolean; inChart?: boolean }>(type: EntityType, items: T[], row: (item: T) => HTMLLIElement): void {
  const rank = (item: T): number => (item.isDeleted ? 2 : item.inChart ? 1 : 0);
  const active = items.filter((item) => !item.isDeleted);
  const off = active.filter((item) => !item.inChart).length;
  const ids = LISTS[type];
  element(ids.count).textContent = String(active.length);
  const offCount = element(ids.offCount);
  offCount.textContent = t("organizationPage.offChart", { count: off });
  offCount.hidden = off === 0;
  element(ids.list).replaceChildren(...[...items].sort((a, b) => rank(a) - rank(b)).map(row));
}

// A placed row shows where it sits; an unplaced one is tinted slate and says so; a deleted one is
// greyed with Restore. The root department and the Administrator position cannot be deleted: no Delete button.
function entityRow(type: EntityType, item: { id?: string; isDeleted?: boolean; inChart?: boolean; isRoot?: boolean; isAdministrator?: boolean }, title: string | null | undefined, meta: string): HTMLLIElement {
  const row = document.createElement("li");
  row.className = "entity-row";
  row.dataset["name"] = title ?? "";
  row.classList.toggle("is-off-chart", Boolean(!item.isDeleted && !item.inChart));
  row.classList.toggle("is-deleted", Boolean(item.isDeleted));
  const text = document.createElement("div");
  text.className = "entity-text";
  const status = item.isDeleted ? t("organizationPage.deleted") : !item.inChart ? t("organizationPage.notInChart") : meta;
  text.append(textElement("strong", title ?? ""), textElement("span", status));
  row.append(text);
  if (item.isDeleted) {
    row.append(actionButton(t("organizationPage.restore"), "restore", type, item.id, title));
  } else {
    row.append(actionButton(t("common.edit"), "edit", type, item.id, title));
    if (!item.isRoot && !item.isAdministrator) {
      row.append(actionButton(t("common.delete"), "delete", type, item.id, title));
    }
  }
  return row;
}

function actionButton(label: string, action: string, type: EntityType, id: string | undefined, title: string | null | undefined): HTMLButtonElement {
  const button = textElement("button", label, "btn-link");
  button.type = "button";
  button.setAttribute("aria-label", `${title ?? ""}: ${label}`);
  Object.assign(button.dataset, { action, type, id: id ?? "" });
  return button;
}

// List buttons and chart names share one path: data-action="add" | "edit" | "delete" | "restore".
function wireButtons(page: HTMLElement): void {
  page.addEventListener("click", (event) => {
    const target = event.target instanceof Element ? event.target.closest<HTMLElement>("[data-action]") : null;
    if (target !== null) {
      event.preventDefault(); // "+ Add" sits in a <summary>; it must not toggle the section
      runAction(target);
    }
  });

  // Chart names are not buttons (a button inside a draggable breaks dragging), so Enter / Space
  // on a focused one is turned into the same action.
  page.addEventListener("keydown", (event) => {
    const target = event.target instanceof HTMLElement ? event.target : null;
    if ((event.key === "Enter" || event.key === " ") && target?.dataset["action"] !== undefined && !(target instanceof HTMLButtonElement)) {
      event.preventDefault();
      runAction(target);
    }
  });

  // Every dialog's cancel button.
  document.addEventListener("click", (event) => {
    const close = event.target instanceof Element ? event.target.closest("[data-close]") : null;
    close?.closest("dialog")?.close();
  });
}

function runAction(target: HTMLElement): void {
  const type = target.dataset["type"] as EntityType;
  const id = target.dataset["id"] ?? "";
  if (target.dataset["action"] === "delete") {
    confirmDelete(type, id);
  } else if (target.dataset["action"] === "restore") {
    const restore = type === "department" ? restoreDepartment : type === "position" ? restorePosition : restoreUser;
    void save(() => restore(id));
  } else if (type === "department") {
    editDepartment(departments().find((d) => d.id === id));
  } else if (type === "position") {
    editPosition(positions().find((p) => p.id === id));
  } else {
    editUser(users().find((u) => u.id === id));
  }
}

// ---- Forms ---------------------------------------------------------------------------------

// In the forms, "no parent / department / position" means "not in the chart"; only placed items
// are offered to hang under. A new item lands in the chart: under the root, or in its department.
function editDepartment(department: OrgDepartmentDto | undefined): void {
  const id = department?.id;
  const root = departments().find((d) => d.isRoot);
  openForm({
    dialog: "department-dialog",
    title: department ? t("organizationPage.editDepartment") : t("organizationPage.newDepartment"),
    values: {
      name: department?.name ?? "",
      parentDepartmentId: department ? (department.parentDepartmentId ?? "") : (root?.id ?? ""),
      managerUserId: department?.managerUserId ?? "",
    },
    options: {
      parentDepartmentId: department?.isRoot
        ? [none(t("organizationPage.noneTop"))]
        : [none(root ? t("organizationPage.noneNotInChart") : t("organizationPage.noneTop")), ...placed(departments()).filter((d) => d.id !== id).map(option)],
      managerUserId: [none(t("organizationPage.none")), ...active(users()).map((u) => ({ value: u.id ?? "", label: fullName(u) }))],
    },
    submit: (f) => {
      const body: SaveDepartmentRequest = {
        name: f["name"] ?? "",
        parentDepartmentId: f["parentDepartmentId"] || null,
        managerUserId: f["managerUserId"] || null,
      };
      return id ? updateDepartment(id, body) : createDepartment(body);
    },
  });
}

function editPosition(position: OrgPositionDto | undefined): void {
  const id = position?.id;
  const departmentNames = nameMap(departments());
  openForm({
    dialog: "position-dialog",
    title: position ? t("organizationPage.editPosition") : t("organizationPage.newPosition"),
    values: {
      name: position?.name ?? "",
      departmentId: position ? (position.departmentId ?? "") : (departments().find((d) => d.isRoot)?.id ?? ""),
      managerPositionId: position?.managerPositionId ?? "",
    },
    options: {
      departmentId: [none(t("organizationPage.noneNotInChart")), ...placed(departments()).map(option)],
      managerPositionId: [
        none(t("organizationPage.noneTopLevel")),
        ...placed(positions())
          .filter((p) => p.id !== id)
          .map((p) => ({ value: p.id ?? "", label: `${p.name ?? ""} (${departmentNames.get(p.departmentId ?? "") ?? ""})` })),
      ],
    },
    submit: (f) => {
      const body: SavePositionRequest = {
        name: f["name"] ?? "",
        departmentId: f["departmentId"] || null,
        managerPositionId: f["managerPositionId"] || null,
      };
      return id ? updatePosition(id, body) : createPosition(body);
    },
  });
}

function editUser(user: OrgUserDto | undefined): void {
  const id = user?.id;
  const departmentNames = nameMap(departments());
  openForm({
    dialog: "user-dialog",
    title: user ? t("organizationPage.editPerson") : t("organizationPage.newPerson"),
    values: {
      firstName: user?.firstName ?? "",
      lastName: user?.lastName ?? "",
      email: user?.email ?? "",
      positionId: user?.positionId ?? "",
    },
    options: {
      positionId: [
        none(t("organizationPage.noneNotInChart")),
        ...placed(positions()).map((p) => ({ value: p.id ?? "", label: `${p.name ?? ""} (${departmentNames.get(p.departmentId ?? "") ?? ""})` })),
      ],
    },
    submit: (f) => {
      const body: SaveUserRequest = {
        firstName: f["firstName"] ?? "",
        lastName: f["lastName"] ?? "",
        email: f["email"] ?? "",
        positionId: f["positionId"] || null,
      };
      return id ? updateUser(id, body) : createUser(body);
    },
  });
  void showSignIn(id);
}

// An existing person's sign-in in their dialog (user decision 2026-10-27): can they sign in, the link that sets their
// password (an invitation or a reset; the administrator gives it to them), and Unlock after too many wrong attempts.
async function showSignIn(id: string | undefined): Promise<void> {
  const dialog = element<HTMLDialogElement>("user-dialog");
  const box = dialog.querySelector<HTMLElement>("[data-sign-in]")!;
  const state = box.querySelector<HTMLElement>("[data-sign-in-state]")!;
  const linkText = box.querySelector<HTMLElement>("[data-sign-in-link]")!;
  const copy = box.querySelector<HTMLButtonElement>("[data-sign-in-copy]")!;
  const unlock = box.querySelector<HTMLButtonElement>("[data-sign-in-unlock]")!;
  box.hidden = true;
  linkText.hidden = true;
  if (!id) return;
  const draw = (person: PersonSignInDto): void => {
    const last = person.lastSignIn ? t("organizationPage.lastSignedIn", { moment: formatDate(person.lastSignIn) }) : t("organizationPage.notSignedInYet");
    state.textContent =
      person.state === "NoPassword" ? t("organizationPage.noPassword")
      : person.state === "Locked" ? t("organizationPage.locked", { moment: formatDate(person.lockedUntil) })
      : person.state === "Stopped" ? t("organizationPage.stopped")
      : [t("organizationPage.canSignIn"), last, person.twoFactor ? t("organizationPage.twoStepOn") : null].filter(Boolean).join(" ");
    copy.textContent = person.hasPassword ? t("organizationPage.copyResetLink") : t("organizationPage.copySignInLink");
    unlock.hidden = person.state !== "Locked" && person.state !== "Stopped";
    box.hidden = false;
  };
  try {
    draw(await getPersonSignIn(id));
  } catch {
    return; // not theirs to see: the dialog is the same without it
  }
  copy.onclick = async () => {
    copy.disabled = true;
    try {
      const made = await makeSignInLink(id);
      const url = new URL(made.link ?? "", location.href).href;
      let copied = true;
      try {
        await navigator.clipboard.writeText(url);
      } catch {
        copied = false;
      }
      const name = made.name ?? t("organizationPage.them");
      linkText.textContent = copied
        ? t("organizationPage.linkCopied", { name, moment: formatDate(made.expires) })
        : t("organizationPage.giveLink", { name, moment: formatDate(made.expires), url });
      linkText.hidden = false;
    } catch (error) {
      linkText.textContent = errorText(error);
      linkText.hidden = false;
    } finally {
      copy.disabled = false;
    }
  };
  unlock.onclick = async () => {
    unlock.disabled = true;
    try {
      draw(await unlockSignIn(id));
    } catch (error) {
      linkText.textContent = errorText(error);
      linkText.hidden = false;
    } finally {
      unlock.disabled = false;
    }
  };
}

function confirmDelete(type: EntityType, id: string): void {
  const name =
    type === "department" ? departments().find((d) => d.id === id)?.name
    : type === "position" ? positions().find((p) => p.id === id)?.name
    : fullName(users().find((u) => u.id === id) ?? {});
  const remove = type === "department" ? deleteDepartment : type === "position" ? deletePosition : deleteUser;
  openForm({
    dialog: "confirm-dialog",
    title: t("organizationPage.deleteAsk", { name: name ?? "" }),
    text: t("organizationPage.deleteNote"),
    submit: () => remove(id),
  });
}

// Fills a <dialog> form, shows it, and on submit sends the change. The dialog stays open with the
// backend's message when the change is rejected (duplicate name, still in use...).
function openForm(spec: FormSpec): void {
  const dialog = element<HTMLDialogElement>(spec.dialog);
  const form = dialog.querySelector("form")!;
  const errorBox = dialog.querySelector<HTMLElement>("[data-error]")!;
  const submitButton = form.querySelector<HTMLButtonElement>("button[type=submit]")!;

  form.reset();
  errorBox.hidden = true;
  dialog.querySelector("[data-title]")!.textContent = spec.title;
  if (spec.text !== undefined) {
    dialog.querySelector("[data-text]")!.textContent = spec.text;
  }
  for (const [name, options] of Object.entries(spec.options ?? {})) {
    const select = form.elements.namedItem(name) as HTMLSelectElement;
    select.replaceChildren(...options.map((o) => new Option(o.label, o.value)));
  }
  for (const [name, value] of Object.entries(spec.values ?? {})) {
    (form.elements.namedItem(name) as HTMLInputElement | HTMLSelectElement).value = value;
  }

  form.onsubmit = async (event) => {
    event.preventDefault();
    const fields = Object.fromEntries([...new FormData(form)].map(([key, value]) => [key, String(value).trim()]));
    submitButton.disabled = true;
    errorBox.hidden = true;
    try {
      render(await spec.submit(fields));
      hideError();
      setStatus(t("pages.saved"));
      dialog.close();
    } catch (error) {
      errorBox.textContent = errorText(error);
      errorBox.hidden = false;
    } finally {
      submitButton.disabled = false;
    }
  };

  dialog.showModal();
}

// ---- Drag and drop -------------------------------------------------------------------------

// The one place that decides what a drop means. Returns null for drops that would change
// nothing or are not allowed, so those areas are never highlighted and send no request.
// Nothing is ever dropped into empty space: a person needs a position, a position a department or a
// position, and a department a department (the empty chart area means "under the root").
function changeFor(source: HTMLElement, target: HTMLElement): Change | null {
  const kind = source.dataset["kind"] as EntityType;
  const id = source.dataset["id"] ?? "";
  const targetId = target.dataset["id"] ?? "";
  const drop = target.dataset["drop"];

  // A placed item dragged onto its own list leaves the chart. A row picked up in that list and let
  // go there again changes nothing.
  if (drop === "list") {
    return target.dataset["list"] === kind && source.dataset["inChart"] && !target.contains(source) ? () => removeFromChart(kind, id) : null;
  }

  if (kind === "user") {
    return drop === "position" && targetId !== source.dataset["position"] ? () => moveUserToPosition(id, targetId) : null;
  }

  if (kind === "department") {
    const parent = source.dataset["parent"] ?? "";
    // Onto another department box: becomes its sub-department. Never under itself or below it.
    const below = element("org-chart").querySelector(`.org-dept[data-id="${id}"]`)?.closest("li")?.contains(target) ?? false;
    if (drop === "department" && targetId !== parent && !below) {
      return () => setDepartmentParent(id, targetId);
    }
    const root = departments().find((d) => d.isRoot)?.id ?? "";
    if (drop === "chart" && root !== "" && parent !== root) {
      return () => setDepartmentParent(id, root);
    }
    return null;
  }

  // Onto a position below it: the two swap places (the backend decides; see AssignManagerAsync).
  const manager = source.dataset["manager"] ?? "";
  if (drop === "position" && targetId !== id && targetId !== manager) {
    return () => setPositionManager(id, targetId);
  }
  if (drop === "department" && targetId !== source.dataset["department"]) {
    return () => setPositionDepartment(id, targetId);
  }
  // Dropped on its own department box: it becomes a top-level position of that department.
  if (drop === "department" && manager !== "") {
    return () => setPositionManager(id, null);
  }
  return null;
}

// Taking a placed item out of the chart (not deleting it): from the right-click menu or by dragging
// it onto its list. The backend decides what goes with it.
function removeFromChart(kind: EntityType, id: string): Promise<OrganizationDto> {
  return kind === "department" ? removeDepartmentFromChart(id)
    : kind === "position" ? removePositionFromChart(id)
    : moveUserToPosition(id, null);
}

// Right-click on a placed item, in the chart or in a list, offers "Remove from chart". The root
// department and deleted rows are not drag sources (see draggable), so they get no menu.
function wireContextMenu(page: HTMLElement): void {
  const menu = element("context-menu");
  let target: HTMLElement | null = null;
  const hide = (): void => {
    menu.hidden = true;
    target = null;
  };

  // Which menu entries an item offers: taking a placed item out of the chart (not the Administrator position:
  // whoever sits in it is an administrator, so it stays; administrators are made by moving people into it).
  const offers: Record<string, (item: HTMLElement) => boolean> = {
    remove: (item) => Boolean(item.dataset["inChart"]) && !item.dataset["fixed"],
  };
  const actions: Record<string, (kind: EntityType, id: string) => Promise<OrganizationDto>> = {
    remove: removeFromChart,
  };
  const entries = [...menu.querySelectorAll<HTMLButtonElement>("[data-menu]")];

  page.addEventListener("contextmenu", (event) => {
    const item = event.target instanceof Element ? event.target.closest<HTMLElement>("[data-kind]") : null;
    const shown = item === null || saving ? [] : entries.filter((entry) => offers[entry.dataset["menu"] ?? ""]?.(item));
    if (shown.length === 0) {
      hide();
      return;
    }
    event.preventDefault();
    target = item;
    for (const entry of entries) {
      entry.hidden = !shown.includes(entry);
    }
    menu.hidden = false;
    // Kept inside the window.
    menu.style.left = `${Math.min(event.clientX, window.innerWidth - menu.offsetWidth)}px`;
    menu.style.top = `${Math.min(event.clientY, window.innerHeight - menu.offsetHeight)}px`;
    shown[0]?.focus();
  });

  menu.addEventListener("click", (event) => {
    const entry = event.target instanceof Element ? event.target.closest<HTMLElement>("[data-menu]") : null;
    const item = target;
    const action = actions[entry?.dataset["menu"] ?? ""];
    hide();
    if (item !== null && action !== undefined) {
      void save(() => action(item.dataset["kind"] as EntityType, item.dataset["id"] ?? ""));
    }
  });
  document.addEventListener("pointerdown", (event) => {
    if (!(event.target instanceof Node && menu.contains(event.target))) {
      hide();
    }
  });
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape") {
      hide();
    }
  });
  window.addEventListener("blur", hide);
  page.addEventListener("scroll", hide, true);
}

// Moving a department is its normal update with only the parent changed, so the backend's
// department rules (no cycles, parent must be placed) stay in one place.
function setDepartmentParent(id: string, parentDepartmentId: string | null): Promise<OrganizationDto> {
  const department = departments().find((d) => d.id === id);
  return updateDepartment(id, {
    name: department?.name ?? "",
    parentDepartmentId,
    managerUserId: department?.managerUserId ?? null,
  });
}

function wireDragAndDrop(page: HTMLElement): void {
  page.addEventListener("dragstart", (event) => {
    const source = event.target instanceof HTMLElement ? event.target.closest<HTMLElement>("[data-kind]") : null;
    if (source === null || saving) {
      event.preventDefault();
      return;
    }
    dragging = source;
    if (event.dataTransfer !== null) {
      event.dataTransfer.effectAllowed = "move";
      event.dataTransfer.setData("text/plain", source.dataset["id"] ?? ""); // Firefox needs data to start a drag
    }
    // Style changes wait a frame: changing the page inside dragstart can cancel the drag.
    requestAnimationFrame(() => {
      if (dragging === source) {
        source.classList.add("is-dragging");
      }
    });
  });

  page.addEventListener("dragover", (event) => {
    const target = dropTargetAt(event.target);
    highlight(target);
    if (target !== null) {
      event.preventDefault(); // allows the drop
    }
  });

  page.addEventListener("drop", (event) => {
    event.preventDefault();
    const target = dropTargetAt(event.target);
    const change = dragging !== null && target !== null ? changeFor(dragging, target) : null;
    endDrag(page);
    if (change !== null) {
      void save(change);
    }
  });

  page.addEventListener("dragend", () => endDrag(page));
}

function dropTargetAt(eventTarget: EventTarget | null): HTMLElement | null {
  if (dragging === null || !(eventTarget instanceof Element)) {
    return null;
  }
  const target = eventTarget.closest<HTMLElement>("[data-drop]");
  return target !== null && changeFor(dragging, target) !== null ? target : null;
}

function highlight(target: HTMLElement | null): void {
  if (highlighted === target) {
    return;
  }
  highlighted?.classList.remove("is-drop-target");
  target?.classList.add("is-drop-target");
  highlighted = target;
}

function endDrag(page: HTMLElement): void {
  dragging?.classList.remove("is-dragging");
  dragging = null;
  highlight(null);
}

async function save(change: Change): Promise<void> {
  saving = true;
  hideError();
  setStatus(t("common.saving"));
  try {
    render(await change());
    setStatus(t("pages.saved"));
  } catch (error) {
    setStatus("");
    showError(error);
  } finally {
    saving = false;
  }
}

// ---- Zoom and search ------------------------------------------------------------------------

function wireZoom(): void {
  wireZoomButtons(element<ZoomView>("chart-view"), document.querySelector(".zoom-group")!, element("zoom-level"));
}

function wireSearch(): void {
  const input = element<HTMLInputElement>("org-search");
  let timer = 0;
  input.addEventListener("input", () => {
    window.clearTimeout(timer);
    timer = window.setTimeout(() => applySearch(true), 150);
  });
  input.addEventListener("keydown", (event) => {
    if (event.key === "Enter") {
      event.preventDefault();
      showMatch(current + 1);
    } else if (event.key === "Escape") {
      input.value = "";
      applySearch(false);
    }
  });
}

// Filters the list rows and marks chart names that contain the query. Runs again after every render
// so a change keeps the search; `jump` scrolls to the first chart match.
function applySearch(jump: boolean): void {
  const query = normalize(element<HTMLInputElement>("org-search").value.trim());
  const active = query.length >= 2;
  const hit = (el: HTMLElement): boolean => normalize(el.dataset["name"] ?? "").includes(query);

  for (const section of document.querySelectorAll<HTMLDetailsElement>(".org-section")) {
    let visible = 0;
    for (const row of section.querySelectorAll<HTMLElement>(".entity-row")) {
      row.hidden = active && !hit(row);
      visible += row.hidden ? 0 : 1;
    }
    if (active && visible > 0) {
      section.open = true;
    }
  }

  for (const el of matches) {
    el.classList.remove("is-match", "is-current");
  }
  matches = active ? [...element("org-chart").querySelectorAll<HTMLElement>("[data-name]")].filter(hit) : [];
  for (const el of matches) {
    el.classList.add("is-match");
  }
  current = -1;
  element("search-hits").textContent = !active ? "" : matches.length === 0 ? t("organizationPage.noResults") : t("organizationPage.results", { count: matches.length });
  if (jump) {
    showMatch(0);
  }
}

function showMatch(index: number): void {
  if (matches.length === 0) {
    return;
  }
  matches[current]?.classList.remove("is-current");
  current = index % matches.length;
  const match = matches[current]!;
  match.classList.add("is-current");
  match.scrollIntoView({ block: "center", inline: "center" });
  element("search-hits").textContent = `${current + 1}/${matches.length}`;
}

function normalize(text: string): string {
  return text.toLocaleLowerCase();
}

// ---- Helpers -------------------------------------------------------------------------------

function departments(): OrgDepartmentDto[] {
  return org.departments ?? [];
}

function positions(): OrgPositionDto[] {
  return org.positions ?? [];
}

function users(): OrgUserDto[] {
  return org.users ?? [];
}

function active<T extends { isDeleted?: boolean }>(items: T[]): T[] {
  return items.filter((item) => !item.isDeleted);
}

// Rows the chart draws; InChart comes from the backend (false for deleted rows).
function placed<T extends { inChart?: boolean }>(items: T[]): T[] {
  return items.filter((item) => item.inChart);
}

function nameMap(items: { id?: string; name?: string | null }[]): Map<string, string> {
  return new Map(items.map((item) => [item.id ?? "", item.name ?? ""]));
}

function option(item: { id?: string; name?: string | null }): Option {
  return { value: item.id ?? "", label: item.name ?? "" };
}

function none(label: string): Option {
  return { value: "", label };
}

function setStatus(text: string): void {
  element("save-status").textContent = text;
}
