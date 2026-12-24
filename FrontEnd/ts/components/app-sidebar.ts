import type { ChatBadgeDto, DataListMenuDto, MeDto, MenuGroupDto, MyProcessDto } from "../api/types.js";
import { lineDrawing } from "../dom.js";
import { t, type TextKey } from "../i18n.js";

// <bpm-sidebar class="sidebar" active="home"> - the application menu, defined once for every page.
// Which pages the caller may open is the backend's (GET api/Me → pages, from AppPages - the catalog the
// controllers' guards read too); here only each page's label, address and place. Home is everyone's.
// Items without an href are not built yet and render disabled. A group (Administration; Sally,
// 2026-10-04) opens and closes in place - it is not a page - and shows when the user may open at least
// one of its items; on one of its pages it is open with that item marked. Processes is such a group built
// from the caller's processes (a process is a page: the ones they may start; administrators: all) and their list
// pages; inside it, the menu groups (user decision 2026-10-08: Products, Buying, …; GET api/Me → groups) are groups
// in their turn, each with its processes and lists - shown when it holds something the caller may open. Processes
// without a group sit directly under Processes. Chat carries the chat's badge (alerts.ts sets it; the backend
// counts): a number, or a dot when only uncounted messages are unread. Notifications are not here: they are under the
// person's picture at the top right (user decision 2026-10-31, Sally; <bpm-user-menu>), as on the phone.
//
// Drawn as a tree (Sally, 2026-10-29: which item is under which must show): the single pages and the top groups carry an
// icon; a group's items sit under it, inside a thin guide line that comes down from its icon; a group inside a group
// (Processes → Products) opens with an arrow before its name, and the single items beside it line up with the groups' names.

interface MenuLink {
  key: string;
  label: string;
  href: string | null;
  /** Everyone's (Home): shown without asking the backend. */
  always?: boolean;
}

interface MenuGroup {
  key: string;
  label: string;
  items: readonly MenuItem[];
}

type MenuItem = MenuLink | MenuGroup;

// "processes" is filled from the caller's processes and lists (GET api/Me): its groups, then the ungrouped ones.
const PROCESSES_KEY = "processes";

// The chat's item carries its badge.
const CHAT_KEY = "chat";
// More than this shows as "99+".
const BADGE_MAX = 99;

// The icons of the first level (16 px line drawings on a 24 grid; our own, no icon library), by item key; each in a colour
// of its own (Sally, 2026-10-29: the menu's only colour besides the chosen row).
const ICONS: Readonly<Record<string, string>> = {
  home: "M3 11 12 4l9 7 M5.5 9.5V20h13V9.5 M10 20v-5h4v5",
  chat: "M4 5h16v11H9l-5 4z",
  search: "M11 18a7 7 0 1 1 0-14 7 7 0 0 1 0 14z M20 20l-4-4",
  processes: "M4 5h6v5H4z M14 14h6v5h-6z M7 10v3a3 3 0 0 0 3 3h4",
  projects: "M4 4h16v16H4z M9.5 4v16 M15 4v10",
  admin: "M12 3l8 3v6c0 4.5-3.4 7.7-8 9-4.6-1.3-8-4.5-8-9V6z M9 12l2 2 4-4",
};

// A group's arrow (points right, turns down when open).
const CHEVRON = "M9 6l6 6-6 6";

// The product's own items' labels are text keys (i18n.ts), checked by the compiler here.
const key = (text: TextKey): string => text;

const ITEMS: readonly MenuItem[] = [
  { key: "home", label: key("menu.home"), href: "/", always: true },
  { key: CHAT_KEY, label: key("menu.chat"), href: "chat.html" },
  // The work tracker is one page, like chat (user decision 2026-10-29): its projects are listed on it, not here. The
  // backend lists the page when the caller has a project to see or may create one; every project page marks it.
  { key: "projects", label: key("menu.projects"), href: "projects.html" },
  // The single pages first, then the groups (the redesign, 2026-10-29: a page between two groups read as one of the first
  // group's items).
  { key: "search", label: key("menu.search"), href: "search.html" },
  { key: PROCESSES_KEY, label: key("menu.processes"), items: [] },
  {
    key: "admin",
    label: key("menu.administration"),
    items: [
      { key: "organization", label: key("menu.organization"), href: "organization.html" },
      { key: "delegations", label: key("menu.delegations"), href: "delegations.html?all=1" },
      { key: "business-calendar", label: key("menu.businessCalendar"), href: "business-calendar.html" },
      { key: "company-settings", label: key("menu.companySettings"), href: "company-settings.html" },
      { key: "design", label: key("menu.design"), href: "design.html" },
      { key: "process-monitor", label: key("menu.processMonitor"), href: "process-monitor.html" },
      { key: "permissions", label: key("menu.permissions"), href: "permissions.html" },
      { key: "ticket-settings", label: key("menu.workTracking"), href: "ticket-settings.html" },
      { key: "assistant", label: key("menu.assistant"), href: "assistant.html" },
      { key: "files", label: key("menu.files"), href: "files.html" },
      { key: "audit", label: key("menu.auditLog"), href: "audit.html" },
    ],
  },
];

// The product's own items, whose labels are text keys (i18n.ts) shown in the screens' language; a process's, a list's and a menu group's name is the
// company's, shown as it is.
const OWN_KEYS = new Set(ITEMS.flatMap((i) => ("items" in i ? [i.key, ...i.items.map((s) => s.key)] : [i.key])));

function named(item: MenuItem): string {
  return OWN_KEYS.has(item.key) ? t(item.label as TextKey) : item.label;
}

/** A process page's key in the menu (process.html sets it as active). */
export const processKey = (id: string): string => `process:${id}`;

/** A list page's key in the menu (data.html sets it as active). */
export const listKey = (id: string): string => `list:${id}`;

export class AppSidebar extends HTMLElement {
  static observedAttributes = ["active"];
  #pages: readonly string[] = [];
  #processes: readonly MyProcessDto[] = [];
  #lists: readonly DataListMenuDto[] = [];
  #groups: readonly MenuGroupDto[] = [];
  #chatBadge: ChatBadgeDto | null = null;
  // Groups opened or closed by hand (kept for this tab, so the next page keeps them); otherwise a group is open when it
  // holds the active item.
  readonly #open = new Map<string, boolean>(readOpen());
  // The page's item for which the groups holding it were opened (once: a group closed by hand afterwards stays closed).
  #revealed: string | null = null;

  /** What the caller may open: the pages, their processes and lists, and the menu groups (the backend decides). */
  set me(me: MeDto | null) {
    this.#pages = me?.pages ?? [];
    this.#processes = me?.processes ?? [];
    this.#lists = me?.lists ?? [];
    this.#groups = me?.groups ?? [];
    this.render();
  }

  /** The chat's badge (the backend counts). */
  set chatBadge(badge: ChatBadgeDto | null) {
    this.#chatBadge = badge;
    this.render();
  }

  connectedCallback(): void {
    this.render();
  }

  attributeChangedCallback(): void {
    if (this.isConnected) this.render();
  }

  private render(): void {
    const brand = document.createElement("div");
    brand.className = "brand";
    const dot = document.createElement("span");
    dot.textContent = ".";
    brand.append("Arvord", dot);

    const nav = document.createElement("nav");
    nav.className = "nav";
    nav.setAttribute("aria-label", t("menu.mainMenu"));
    // The page's own item always shows: the groups that hold it open, even one closed by hand on an earlier page.
    const active = this.getAttribute("active") ?? "";
    const reveal = active !== "" && active !== this.#revealed;
    for (const item of ITEMS) {
      if ("items" in item) {
        const filled = item.key === PROCESSES_KEY ? { ...item, items: this.processItems() } : item;
        const group = this.group(filled, 0, reveal);
        if (group !== null) nav.append(...group);
      } else if (this.allowed(item)) {
        nav.append(this.link(item, 0));
      }
    }
    if (reveal && nav.querySelector(".is-active")) {
      this.#revealed = active;
      keepOpen(this.#open);
    }
    this.replaceChildren(brand, nav);
  }

  // Each menu group with its processes and lists (empty ones are left out when drawn), then what has no group.
  private processItems(): MenuItem[] {
    const of = (groupId: string | null): MenuLink[] => [
      ...this.#processes.filter((p) => (p.groupId ?? null) === groupId)
        .map((p) => ({ key: processKey(p.id ?? ""), label: p.name ?? "", always: true,
          // A report opens directly (its page); a process opens its page (start new, its records).
          href: p.isReport && p.canStart ? `task.html?template=${encodeURIComponent(p.id ?? "")}` : `process.html?id=${encodeURIComponent(p.id ?? "")}` })),
      ...this.#lists.filter((l) => (l.groupId ?? null) === groupId)
        .map((l) => ({ key: listKey(l.id ?? ""), label: l.title ?? "", href: `data.html?list=${encodeURIComponent(l.id ?? "")}`, always: true })),
    ];
    return [
      ...this.#groups.map((g): MenuGroup => ({ key: `group:${g.id ?? ""}`, label: g.name ?? "", items: of(g.id ?? null) })),
      ...of(null),
    ];
  }

  private allowed(item: MenuLink): boolean {
    return Boolean(item.always) || this.#pages.includes(item.key);
  }

  // An item; on the first level with its icon.
  private link(item: MenuLink, depth: number): HTMLAnchorElement {
    const link = document.createElement("a");
    if (depth === 0 && ICONS[item.key]) link.append(icon(item.key));
    link.append(Object.assign(document.createElement("span"), { className: "nav-label", textContent: named(item) }));
    link.href = item.href ?? "#";
    if (item.href === null) {
      link.setAttribute("aria-disabled", "true");
      link.title = t("menu.comingSoon");
    }
    if (item.key === this.getAttribute("active")) {
      link.classList.add("is-active");
      link.setAttribute("aria-current", "page");
    }
    if (item.key === CHAT_KEY) this.markChat(link);
    return link;
  }

  // The chat's badge: how many are for the person, or a dot when only other messages are unread.
  private markChat(link: HTMLAnchorElement): void {
    const count = this.#chatBadge?.count ?? 0;
    if (count > 0) {
      link.append(badge(count));
      link.title = count === 1 ? t("menu.unreadOne") : t("menu.unreadMany", { count });
    } else if (this.#chatBadge?.hasUnread) {
      link.append(Object.assign(document.createElement("span"), { className: "nav-dot" }));
      link.title = t("menu.unread");
    }
  }

  // Whether the group (or a group inside it) holds the active item.
  private holds(group: MenuGroup): boolean {
    const active = this.getAttribute("active");
    return group.items.some((i) => ("items" in i ? this.holds(i) : i.key === active));
  }

  // The group's button and its items (the ones the user may open, groups inside it too); nothing when there are none.
  // The first level: its icon, its name, the arrow at the end; deeper: the arrow before its name.
  private group(group: MenuGroup, depth: number, reveal: boolean): HTMLElement[] | null {
    const parts: HTMLElement[] = [];
    for (const item of group.items) {
      if ("items" in item) parts.push(...(this.group(item, depth + 1, reveal) ?? []));
      else if (this.allowed(item)) parts.push(this.link(item, depth + 1));
    }
    if (parts.length === 0) return null;
    const holdsActive = this.holds(group);
    if (reveal && holdsActive) this.#open.set(group.key, true);
    const open = this.#open.get(group.key) ?? holdsActive;
    const button = document.createElement("button");
    button.type = "button";
    button.className = `nav-group${holdsActive ? " holds-active" : ""}`;
    button.setAttribute("aria-expanded", String(open));
    button.setAttribute("aria-controls", `nav-${group.key}`);
    const label = Object.assign(document.createElement("span"), { className: "nav-label", textContent: named(group) });
    const arrow = lineDrawing(CHEVRON, "nav-chevron");
    if (depth === 0) button.append(...(ICONS[group.key] ? [icon(group.key)] : []), label, arrow);
    else button.append(arrow, label);
    button.addEventListener("click", () => {
      this.#open.set(group.key, !open);
      keepOpen(this.#open);
      this.render();
      this.querySelector<HTMLButtonElement>(`[aria-controls="nav-${CSS.escape(group.key)}"]`)?.focus();
    });
    const sub = document.createElement("div");
    sub.className = "nav-sub";
    sub.id = `nav-${group.key}`;
    sub.hidden = !open;
    sub.append(...parts);
    return [button, sub];
  }
}

// A first-level item's icon; its colour is the item's own (layout.css, --nav-icon-<key>).
function icon(key: string): SVGSVGElement {
  const svg = lineDrawing(ICONS[key]!, "nav-icon");
  svg.setAttribute("data-icon", key);
  return svg;
}

// A menu item's count (more than BADGE_MAX: "99+"); the user menu draws the notifications' count with it too.
export function badge(count: number): HTMLSpanElement {
  return Object.assign(document.createElement("span"), {
    className: "nav-badge",
    textContent: count > BADGE_MAX ? `${BADGE_MAX}+` : String(count),
  });
}

const OPEN_KEY = "bpm.menu.open";

function readOpen(): [string, boolean][] {
  try {
    const kept: unknown = JSON.parse(sessionStorage.getItem(OPEN_KEY) ?? "[]");
    return Array.isArray(kept) ? (kept as [string, boolean][]) : [];
  } catch {
    return []; // storage unavailable or unreadable: groups follow the active item
  }
}

function keepOpen(open: Map<string, boolean>): void {
  try {
    sessionStorage.setItem(OPEN_KEY, JSON.stringify([...open]));
  } catch {
    // storage unavailable: the choice lasts for this page
  }
}

customElements.define("bpm-sidebar", AppSidebar);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-sidebar": AppSidebar;
  }
}
