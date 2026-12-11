// <bpm-user-menu> - who is signed in, top right on every page (user decision 2026-10-27; Sally): a round button with the
// person's picture or initials (and their status's dot) opens a small panel - their name, e-mail, position · department
// and, for an administrator, a badge, all one link to their Profile (user decision 2026-10-29: the picture, the password,
// two-step sign-in live there); their Notifications; their status (Available, Busy, Away: others see it in the chat;
// 2026-10-28) - with My delegations, Sign out, Sign out everywhere. main.ts puts it on the page and gives it the person
// (MeDto, the menu's own answer).
// Notifications live here (user decision 2026-10-31, Sally; as on the phone): the picture carries how many came since the
// person last looked (alerts.ts sets it; the backend counts), and the panel's first row - the bell, "Notifications" and
// that number, or "All caught up" - announces "notices": the list opens under the picture (alerts.ts → <bpm-notices>).
// An administrator also reads here when a newer Arvord version is out (MeDto.newVersion, user decision 2026-11-19: from the
// server's monthly installation report; the page asks nothing more for it).
import { setAvailability } from "../api/me.js";
import type { MeDto, NotificationBadgeDto } from "../api/types.js";
import { avatar, errorText, lineDrawing, textElement, withStatus } from "../dom.js";
import { endSession, getCurrentUserId } from "../session.js";
import { accountDialog } from "./account-dialog.js";
import { badge } from "./app-sidebar.js";
import { t } from "../i18n.js";

// The bell (the menu's line drawings).
const BELL = "M18 16v-5a6 6 0 0 0-12 0v5l-2 2h16z M10 21h4";

export class UserMenu extends HTMLElement {
  #me: MeDto | null = null;
  #notices: NotificationBadgeDto | null = null;
  readonly #button = document.createElement("button");
  readonly #panel = part("div", "user-menu-panel");

  set me(me: MeDto | null) {
    this.#me = me;
    this.#draw();
  }

  /** The notifications' badge (the backend counts). */
  set noticeBadge(badge: NotificationBadgeDto | null) {
    this.#notices = badge;
    this.#draw();
  }

  connectedCallback(): void {
    if (this.childElementCount > 0) return;
    this.#button.type = "button";
    this.#button.className = "user-menu-button";
    this.#button.setAttribute("aria-haspopup", "menu");
    this.#button.setAttribute("aria-expanded", "false");
    this.#button.addEventListener("click", () => this.#toggle(this.#panel.hidden));
    this.#panel.hidden = true;
    this.#panel.setAttribute("role", "menu");
    this.append(this.#button, this.#panel);
    document.addEventListener("pointerdown", (event) => {
      if (!this.#panel.hidden && !(event.target instanceof Node && this.contains(event.target))) this.#toggle(false);
    });
    document.addEventListener("keydown", (event) => {
      if (event.key === "Escape" && !this.#panel.hidden) {
        this.#toggle(false);
        this.#button.focus();
      }
    });
    this.#draw();
  }

  #toggle(open: boolean): void {
    this.#panel.hidden = !open;
    this.#button.setAttribute("aria-expanded", String(open));
    if (open) this.#panel.querySelector<HTMLElement>("[role=menuitem]")?.focus();
  }

  #draw(): void {
    const me = this.#me;
    const name = me?.name ?? null;
    const userId = getCurrentUserId();
    const count = this.#notices?.count ?? 0;
    const news = count === 1 ? t("userMenu.newNotificationOne") : t("userMenu.newNotificationMany", { count });
    this.#button.replaceChildren(withStatus(avatar(name, userId), me?.availability));
    if (count > 0) this.#button.append(badge(count));
    this.#button.setAttribute("aria-label", `${name ? t("userMenu.accountOf", { name }) : t("userMenu.account")}${count > 0 ? `, ${news}` : ""}`);
    this.#button.title = [name ?? "", count > 0 ? news : ""].filter(Boolean).join(" · ");
    if (me === null) {
      this.#panel.replaceChildren();
      return;
    }

    // Who they are - one link to their Profile.
    const who = part("a", "user-menu-who");
    who.href = "profile.html";
    who.setAttribute("role", "menuitem");
    who.title = t("userMenu.profileHint");
    const big = withStatus(avatar(name, userId), me.availability);
    big.classList.add("is-large");
    const lines = part("div", "user-menu-lines");
    lines.append(textElement("strong", name ?? ""), textElement("span", me.email ?? "", "user-menu-email"));
    const place = [me.positionName, me.departmentName].filter(Boolean).join(" · ");
    if (place) lines.append(textElement("span", place, "user-menu-place"));
    if (me.isAdmin) lines.append(textElement("span", t("userMenu.administrator"), "admin-badge"));
    lines.append(textElement("span", t("userMenu.profileSettings"), "user-menu-profile"));
    who.append(big, lines);

    // Notifications: the bell, the word, how many are new; the list opens under the picture.
    const notices = this.#item(t("userMenu.notifications"), () => this.dispatchEvent(new CustomEvent("notices", { bubbles: true })));
    notices.classList.add("user-menu-notices");
    notices.dataset["notices"] = "";
    notices.setAttribute("aria-haspopup", "dialog");
    notices.prepend(lineDrawing(BELL, "user-menu-icon"));
    notices.append(count > 0 ? badge(count) : textElement("span", t("userMenu.allCaughtUp"), "user-menu-quiet"));
    if (count > 0) notices.setAttribute("aria-label", `${t("userMenu.notifications")}, ${news}`);

    // The status: one of three, the chosen one marked; a click keeps it and tells the others.
    const status = part("div", "user-menu-status");
    status.setAttribute("role", "group");
    status.setAttribute("aria-label", t("userMenu.status"));
    for (const [value, label] of [["Available", "userMenu.available"], ["Busy", "userMenu.busy"], ["Away", "userMenu.away"]] as const) {
      const option = textElement("button", t(label), "user-menu-item user-menu-choice");
      option.type = "button";
      option.setAttribute("role", "menuitemradio");
      option.setAttribute("aria-checked", String((me.availability ?? "Available") === value));
      const dot = part("span", "user-menu-dot");
      dot.dataset["status"] = value;
      option.prepend(dot);
      option.addEventListener("click", async () => {
        try {
          this.me = await setAvailability(value);
        } catch (error) {
          accountDialog().message(t("userMenu.status"), errorText(error));
        }
      });
      status.append(option);
    }
    // A newer version, for an administrator: one quiet line under who they are.
    const update = me.isAdmin && me.newVersion ? [textElement("p", t("userMenu.newVersion", { version: me.newVersion }), "user-menu-update")] : [];

    this.#panel.replaceChildren(
      who,
      ...update,
      notices,
      part("hr", "user-menu-line"),
      status,
      part("hr", "user-menu-line"),
      this.#link(t("userMenu.myDelegations"), "delegations.html"),
      part("hr", "user-menu-line"),
      this.#item(t("userMenu.signOut"), () => void endSession()),
      this.#item(t("userMenu.signOutEverywhere"), () => accountDialog().signOutEverywhere()),
    );
  }

  #link(label: string, href: string): HTMLAnchorElement {
    const link = textElement("a", label, "user-menu-item");
    link.href = href;
    link.setAttribute("role", "menuitem");
    return link;
  }

  #item(label: string, run: () => void): HTMLButtonElement {
    const button = textElement("button", label, "user-menu-item");
    button.type = "button";
    button.setAttribute("role", "menuitem");
    button.addEventListener("click", () => {
      this.#toggle(false);
      run();
    });
    return button;
  }
}

function part<K extends keyof HTMLElementTagNameMap>(tag: K, className: string): HTMLElementTagNameMap[K] {
  const element = document.createElement(tag);
  element.className = className;
  return element;
}

customElements.define("bpm-user-menu", UserMenu);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-user-menu": UserMenu;
  }
}
