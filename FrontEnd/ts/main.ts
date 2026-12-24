// Entry point for every page. Registers components once, then renders the screen named by
// <body data-screen="...">.
import { showAddressNotice } from "./address-notice.js";
import "./components/app-sidebar.js";
import "./components/design-tabs.js";
import "./components/status-badge.js";
import "./components/flow-diagram.js";
import "./components/status-flow.js";
import "./components/org-chart.js";
import "./components/zoom-view.js";
import "./components/form-field.js";
import "./components/assignee-picker.js";
import "./components/page-view.js";
import "./components/code-state.js";
import "./components/save-version.js";
import "./components/side-panel.js";
import "./components/process-settings.js";
import "./components/process-id.js";
import "./components/process-family.js";
import "./components/step-delegations.js";
import "./components/process-list.js";
import "./components/tree.js";
import "./components/diagram.js";
import "./components/project-tabs.js";
import "./components/ticket-create.js";
import "./components/sprint-complete.js";
import "./components/message-list.js";
import "./components/composer.js";
import "./components/user-menu.js";
import { getMe } from "./api/me.js";
import type { MeDto } from "./api/types.js";
import type { UserMenu } from "./components/user-menu.js";
import { watchAlerts } from "./alerts.js";
import { paintPhoto, watchPhotos } from "./api/people.js";
import { openPickersOnClick, usePhotos } from "./dom.js";
import { handLinksToApp, inApp, tellApp } from "./app-bridge.js";
import { getCurrentUserId, goToSignIn, startSession } from "./session.js";
import { getLanguage } from "./api/companySettings.js";
import { switchTo, translate } from "./i18n.js";

// Each screen's code is loaded only on its own page (performance review, 2026-10-29: every page used to load all of
// them); the page asks for its module at once, while the session starts.
type Render = () => Promise<void>;
const screens: Record<string, () => Promise<Render>> = {
  home: async () => (await import("./screens/home.js")).renderHome,
  instance: async () => (await import("./screens/instance.js")).renderInstance,
  organization: async () => (await import("./screens/organization.js")).renderOrganization,
  task: async () => (await import("./screens/task.js")).renderTask,
  design: async () => (await import("./screens/design.js")).renderDesign,
  designer: async () => (await import("./screens/designer.js")).renderDesigner,
  "page-designer": async () => (await import("./screens/page-designer.js")).renderPageDesigner,
  search: async () => (await import("./screens/search.js")).renderSearch,
  delegations: async () => (await import("./screens/delegations.js")).renderDelegations,
  "process-monitor": async () => (await import("./screens/process-monitor.js")).renderProcessMonitor,
  "business-calendar": async () => (await import("./screens/business-calendar.js")).renderBusinessCalendar,
  "company-settings": async () => (await import("./screens/company-settings.js")).renderCompanySettings,
  audit: async () => (await import("./screens/audit.js")).renderAudit,
  assistant: async () => (await import("./screens/assistant.js")).renderAssistant,
  files: async () => (await import("./screens/files.js")).renderFiles,
  profile: async () => (await import("./screens/profile.js")).renderProfile,
  process: async () => (await import("./screens/process.js")).renderProcess,
  permissions: async () => (await import("./screens/permissions.js")).renderPermissions,
  data: async () => (await import("./screens/data.js")).renderData,
  projects: async () => (await import("./screens/projects.js")).renderProjects,
  board: async () => (await import("./screens/board.js")).renderBoard,
  backlog: async () => (await import("./screens/backlog.js")).renderBacklog,
  tickets: async () => (await import("./screens/tickets.js")).renderTickets,
  releases: async () => (await import("./screens/releases.js")).renderReleases,
  reports: async () => (await import("./screens/reports.js")).renderReports,
  "project-settings": async () => (await import("./screens/project-settings.js")).renderProjectSettings,
  "ticket-settings": async () => (await import("./screens/ticket-settings.js")).renderTicketSettings,
  ticket: async () => (await import("./screens/ticket.js")).renderTicket,
  chat: async () => (await import("./screens/chat.js")).renderChat,
  meeting: async () => (await import("./screens/meeting.js")).renderMeeting,
  login: async () => (await import("./screens/login.js")).renderLogin,
  password: async () => (await import("./screens/password.js")).renderPassword,
  setup: async () => (await import("./screens/setup.js")).renderSetup,
};

// Open to anyone: signing in, setting a password with a link, and a new installation's setup. Every other page needs a
// signed-in person.
const PUBLIC_SCREENS = new Set(["login", "password", "setup"]);

// The menu shows what the signed-in person may open. Every page is a new load, so the menu they had on the last page
// (kept for this tab) is drawn at once, before the screen; the backend's answer redraws it only when something changed.
// The user menu (top right) is drawn from the same answer.
const MENU_KEY = "bpm.menu.";

function lastMenu(userId: string): string | null {
  try {
    return sessionStorage.getItem(MENU_KEY + userId);
  } catch {
    return null; // storage unavailable: the menu waits for the backend
  }
}

function keepMenu(userId: string, json: string): void {
  try {
    sessionStorage.setItem(MENU_KEY + userId, json);
  } catch {
    // storage unavailable: the next page asks the backend first
  }
}

async function loadMenu(userMenu: UserMenu): Promise<void> {
  const sidebar = document.querySelector("bpm-sidebar");
  const userId = getCurrentUserId();
  const shown = userId === null ? null : lastMenu(userId);
  if (shown !== null) {
    const kept = JSON.parse(shown) as MeDto;
    if (sidebar !== null) sidebar.me = kept;
    userMenu.me = kept;
  }
  try {
    const me = await getMe();
    // The company's language changed since this page was drawn: draw it again in it.
    if (switchTo(me.language)) {
      location.reload();
      return;
    }
    const json = JSON.stringify(me);
    if (json !== shown) {
      if (sidebar !== null) sidebar.me = me;
      userMenu.me = me;
    }
    if (me.isAdmin) void showAddressNotice(); // only an administrator can put the server's address right
    if (userId !== null) {
      keepMenu(userId, json);
    }
  } catch {
    if (sidebar !== null) sidebar.me = null; // only the items everyone may open
  }
}

const screen = document.body.dataset["screen"] ?? "";
const loadScreen = screens[screen];
if (loadScreen === undefined) {
  throw new Error(`Unknown screen "${screen}"`);
}
const screenModule = loadScreen();
// "← Back" goes to the page the person came from (the menu already leads Home). Opened directly, with nothing
// of ours to go back to, it follows its link (Home).
for (const link of document.querySelectorAll<HTMLAnchorElement>("a.back-link")) {
  link.addEventListener("click", (event) => {
    let cameFromHere = false;
    try {
      cameFromHere = document.referrer !== "" && new URL(document.referrer).origin === location.origin;
    } catch {
      // an unreadable referrer: follow the link
    }
    if (cameFromHere && history.length > 1) {
      event.preventDefault();
      history.back();
    }
  });
}
// The pages without the menu's answer (signing in, a password, a page inside the phone app) ask the company's language themselves;
// when it is not the one this page was drawn in, the page is drawn again in it.
async function checkLanguage(): Promise<boolean> {
  try {
    if (switchTo((await getLanguage()).language)) {
      location.reload();
      return false;
    }
  } catch {
    // not reached: the page stays in the language it has
  }
  return true;
}

async function boot(start: () => Promise<void>): Promise<void> {
  // The page's marked texts in the screens' language (2026-12-06; i18n.ts loaded its words before any module ran).
  translate();
  // Every page, the sign-in and the app's ones too: a click on a date or time box opens its calendar.
  openPickersOnClick();
  // Avatars carry people's pictures on every signed-in page (the list is asked for when the first avatar needs it).
  if (!PUBLIC_SCREENS.has(screen)) usePhotos((badge) => void paintPhoto(badge));
  // Inside the mobile app: the app's own bars, menu, badges and notifications; only the page itself is drawn here.
  if (inApp) {
    handLinksToApp();
    if (!(await startSession())) {
      goToSignIn();
      return;
    }
    if (!(await checkLanguage())) return;
    await start();
    tellApp({ type: "page", title: document.title.replace(/^Arvord · /, "") });
    return;
  }
  if (!PUBLIC_SCREENS.has(screen)) {
    if (!(await startSession())) {
      goToSignIn();
      return;
    }
    const userMenu = document.createElement("bpm-user-menu");
    document.body.append(userMenu);
    void loadMenu(userMenu);
    // The chat's badge in the menu, the notifications' on the person's picture, on every page; someone's new picture, too.
    watchAlerts(document.querySelector("bpm-sidebar"), userMenu);
    watchPhotos();
  } else if (!(await checkLanguage())) return;
  await start();
}

// Until the screen is drawn, or could not be, every page shows a turning ring in its middle (components.css, body:not(.is-drawn)).
void boot(async () => {
  try {
    await (await screenModule)();
  } finally {
    document.body.classList.add("is-drawn");
  }
});
