import { getAudit } from "../api/audit.js";
import type { AuditChangeDto, AuditDto, AuditItemDto, SignInEventDto } from "../api/types.js";
import { element, formatDate, hideError, showError, textElement } from "../dom.js";
import { locale, t, type TextKey } from "../i18n.js";

// Administration → Audit log (Sally, 2026-10-07): the latest saves, newest first. Each is a card: when, who (a click
// shows only theirs), then its rows - a kind badge, the name the row has today, what happened - and the changed
// fields as "old → new". The area chips and the count are links: the filters live in the address. The last chip,
// Sign-ins (2026-10-27), lists the sign-in events instead: who signed in or could not, lockouts, password changes.

const params = new URLSearchParams(location.search);
const area = params.get("area");
const person = params.get("person");
const take = Number(params.get("take")) || 100;

const OPERATIONS: Record<string, TextKey> = { Added: "auditPage.added", Modified: "auditPage.changed", Deleted: "auditPage.removed" };
const SIGN_INS = "Sign-ins"; // the backend's area of the sign-in events
const SIGN_IN_KINDS: Record<string, TextKey> = {
  SignedIn: "auditPage.signedIn",
  SignedOut: "auditPage.signedOut",
  Failed: "auditPage.failed",
  LockedOut: "auditPage.lockedOut",
  Stopped: "auditPage.stopped", // rows from before 2026-12-23
  Unlocked: "auditPage.unlocked",
  PasswordSet: "auditPage.passwordSet",
  PasswordChanged: "auditPage.passwordChanged",
  PasswordReset: "auditPage.passwordReset",
  TwoFactorChanged: "auditPage.twoFactorChanged",
  TwoFactorFailed: "auditPage.twoFactorFailed",
  SignedOutEverywhere: "auditPage.signedOutEverywhere",
};
// The backend's areas (AuditAreas) are the filter's values; their chips say them in the page's language.
const AREAS: Record<string, TextKey> = {
  Processes: "menu.processes",
  Lists: "auditPage.areaLists",
  Permissions: "menu.permissions",
  Organization: "menu.organization",
  Delegations: "menu.delegations",
  Projects: "menu.projects",
  Assistant: "menu.assistant",
  "Business calendar": "menu.businessCalendar",
  "Company settings": "menu.companySettings",
  [SIGN_INS]: "auditPage.areaSignIns",
};
const FAILURES: Record<string, TextKey> = {
  WrongPassword: "auditPage.wrongPassword",
  UnknownEmail: "auditPage.unknownEmail",
  NoPassword: "auditPage.noPassword",
  Removed: "auditPage.personRemoved",
  TooMany: "auditPage.tooMany",
};
// A word from one of the maps above (another value: as it came).
const word = (words: Record<string, TextKey>, value: string | null | undefined): string => (words[value ?? ""] ? t(words[value ?? ""]!) : value ?? "");
const numberFormat = new Intl.NumberFormat(locale());

export async function renderAudit(): Promise<void> {
  hideError();
  try {
    render(await getAudit({ take, area, person }));
  } catch (error) {
    showError(error);
  }
}

// The address with one filter changed (the others kept).
function href(change: Record<string, string | null>): string {
  const next = new URLSearchParams(location.search);
  for (const [key, value] of Object.entries(change)) {
    if (value === null) next.delete(key);
    else next.set(key, value);
  }
  const query = next.toString();
  return `audit.html${query ? `?${query}` : ""}`;
}

function render(data: AuditDto): void {
  const chip = (label: string, value: string | null): HTMLAnchorElement => {
    const a = textElement("a", label, `monitor-chip${(area ?? null) === value ? " is-active" : ""}`) as HTMLAnchorElement;
    a.href = href({ area: value });
    return a;
  };
  element("areas").replaceChildren(chip(t("processList.all"), null), ...(data.areas ?? []).map((a) => chip(word(AREAS, a), a)));

  const changes = data.changes ?? [];
  const who = changes[0]?.actorName;
  const personBox = element("person");
  personBox.hidden = !person;
  if (person) {
    const clear = textElement("a", t("auditPage.everyone"), "btn-link") as HTMLAnchorElement;
    clear.href = href({ person: null });
    personBox.replaceChildren(textElement("span", t("auditPage.changesBy", { name: who ?? t("auditPage.thisPerson") })), clear);
  }

  const select = element<HTMLSelectElement>("take");
  select.replaceChildren(...(data.takes ?? []).map((n) => new Option(t("auditPage.last", { count: numberFormat.format(n) }), String(n))));
  select.value = String(data.take ?? take);
  select.onchange = () => (location.href = href({ take: select.value }));

  if (area === SIGN_INS) {
    const events = data.signIns ?? [];
    if (person) personBox.querySelector("span")!.textContent = t("auditPage.signInsOf", { name: events[0]?.name ?? t("auditPage.thisPerson") });
    element("count").textContent = events.length === 0 ? "" : t("auditPage.showingSignIns", { count: numberFormat.format(events.length) });
    element("changes").replaceChildren(...events.map(signIn));
    element("empty").hidden = events.length > 0;
    return;
  }
  element("count").textContent = changes.length === 0 ? ""
    : t("auditPage.showingChanges", { shown: numberFormat.format(changes.length), total: numberFormat.format(data.total ?? changes.length) });
  element("changes").replaceChildren(...changes.map(change));
  element("empty").hidden = changes.length > 0;
}

function change(c: AuditChangeDto): HTMLLIElement {
  const item = document.createElement("li");
  item.className = "card audit-change";
  const head = document.createElement("div");
  head.className = "audit-head";
  const by = textElement("a", c.actorName ?? "", "audit-actor") as HTMLAnchorElement;
  by.href = href({ person: c.actorId ?? null });
  by.title = t("auditPage.onlyChanges");
  head.append(textElement("time", formatDate(c.at), "audit-time"), by);
  const rows = document.createElement("ul");
  rows.className = "audit-rows";
  rows.append(...(c.items ?? []).map(row));
  item.append(head, rows);
  return item;
}

// One sign-in event: when, who (a click shows only theirs; a typed e-mail nobody has stays plain), what, from where.
function signIn(e: SignInEventDto): HTMLLIElement {
  const item = document.createElement("li");
  item.className = "card audit-change";
  const head = document.createElement("div");
  head.className = "audit-head";
  head.append(textElement("time", formatDate(e.at), "audit-time"));
  if (e.userId) {
    const by = textElement("a", e.name ?? e.email ?? "", "audit-actor") as HTMLAnchorElement;
    by.href = href({ person: e.userId });
    by.title = t("auditPage.onlySignIns");
    head.append(by);
  } else {
    head.append(textElement("span", e.email ?? "", "audit-actor"));
  }
  const what = word(SIGN_IN_KINDS, e.kind);
  const reason = e.reason ? `: ${word(FAILURES, e.reason)}` : "";
  const line = document.createElement("div");
  line.className = "audit-line";
  line.append(textElement("strong", what + reason));
  const from = [e.address, e.device].filter(Boolean).join(" · ");
  item.append(head, line);
  if (from) item.append(textElement("p", from, "audit-from"));
  return item;
}

function row(r: AuditItemDto): HTMLLIElement {
  const li = document.createElement("li");
  li.className = `audit-row is-${(r.operation ?? "").toLowerCase()}`;
  const line = document.createElement("div");
  line.className = "audit-line";
  line.append(
    textElement("span", r.kind ?? "", "audit-kind"),
    textElement("strong", r.name ?? ""),
    textElement("span", word(OPERATIONS, r.operation), "audit-op"),
  );
  li.append(line);
  const fields = r.fields ?? [];
  if (fields.length > 0) {
    const list = document.createElement("dl");
    list.className = "audit-fields";
    // Side by side, wrapping (owner, 2026-12-06: a record should not run down the page): each field its name and value together.
    for (const f of fields) {
      const value = document.createElement("dd");
      if (r.operation === "Modified") value.append(textElement("span", f.old ?? "—", "audit-old"), " → ", textElement("span", f.new ?? "—"));
      else value.textContent = (r.operation === "Deleted" ? f.old : f.new) ?? "—";
      const field = document.createElement("div");
      field.className = "audit-field";
      field.append(textElement("dt", f.name ?? ""), value);
      list.append(field);
    }
    li.append(list);
  }
  return li;
}
