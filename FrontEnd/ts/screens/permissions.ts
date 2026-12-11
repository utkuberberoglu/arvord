import {
  checkPerson,
  getPermissions,
  getRule,
  giveOwnRule,
  removeRuleException,
  setRuleException,
  useGeneralRule,
  type RuleRef,
} from "../api/permissions.js";
import type { PermissionsDto, PermissionTargetDto, ProcessRulesDto, ProjectRulesDto, RuleDto, RuleExceptionDto, StartTargetDto } from "../api/types.js";
import { element, errorText, hideError, showError, textElement } from "../dom.js";
import { t, type TextKey } from "../i18n.js";

// Administration → Permissions (Sally, 2026-10-05; projects 2026-10-30). Left: the processes (the default design access
// first), then the projects (the default project access first). Right: one card for the chosen one, no tabs. A process
// answers two questions - who can start it (its start step's list in the design: one source, read-only here, changed in
// the start step) and, folded because it is given rarely, its design access (workflow.design: the ones named, allowed or
// left out; administrators always; a process uses the default unless it has its own). A project answers three - who
// sees it, works in it, administers it - each the same kind of section (ruleSection); its lead and administrators always
// can. "Check a person" answers them all. An administrator sees everything; someone who administers a project only their
// projects (the backend sends only those). The chosen one lives in the address (?process=<id>, ?default, ?project=<id>,
// ?projects).

const EDIT = "workflow.design";
const PROJECT_CODES = ["project.browse", "project.work", "project.admin"];

type Kind = "process" | "project";
/** The chosen item: a process or a project; id null: the default rules of that kind. */
interface Scope {
  kind: Kind;
  id: string | null;
}

const params = new URLSearchParams(location.search);
let chosen: Scope | null =
  params.has("process") || params.has("default") ? { kind: "process", id: params.get("process") || null }
  : params.has("project") || params.has("projects") ? { kind: "project", id: params.get("project") || null }
  : null;
let overview: PermissionsDto = {};
// The chosen item's rules, one per section (a process: design access; a project: browse, work, administer).
let rules: RuleDto[] = [];

const LEVEL_LABELS: Record<string, TextKey> = {
  Everyone: "assigneePicker.everyone",
  Department: "assigneePicker.department",
  DepartmentTree: "assigneePicker.department",
  Position: "assigneePicker.position",
  User: "common.person",
};
// A level in words (another level: as it came; none: nothing).
const levelText = (level: string | null | undefined, unknown: string): string => (LEVEL_LABELS[level ?? ""] ? t(LEVEL_LABELS[level ?? ""]!) : unknown);
const MAX_RESULTS = 8;

export async function renderPermissions(): Promise<void> {
  wireCheck();
  try {
    overview = await getPermissions();
    renderList();
    renderPeople();
    // Someone who administers only projects starts with their first one.
    if (!chosen && !overview.isAdmin && overview.projects?.[0]) chosen = { kind: "project", id: overview.projects[0].projectId ?? null };
    if (chosen) await choose(chosen);
  } catch (error) {
    showError(error);
  }
}

const codesOf = (scope: Scope): string[] => (scope.kind === "process" ? [EDIT] : PROJECT_CODES);
const refOf = (scope: Scope, code: string): RuleRef =>
  scope.kind === "process" ? { code, processId: scope.id } : { code, processId: null, projectId: scope.id };

// ---- The left list ---------------------------------------------------------------------------

// Who can start it, as a chip: "Everyone", "Everyone except 1", "3 targets", "Nobody".
function whoStarts(targets: StartTargetDto[]): { text: string; tone: string } {
  const included = targets.filter((target) => !target.isExcluded);
  const left = targets.length - included.length;
  if (included.length === 0) return { text: t("permissionsPage.nobody"), tone: "admins" };
  if (included.some((target) => target.label === "Everyone")) {
    return { text: left ? t("permissionsPage.everyoneExcept", { count: left }) : t("assigneePicker.everyone"), tone: "everyone" };
  }
  return { text: included.length === 1 ? t("assigneePicker.targetOne") : t("assigneePicker.targetMany", { count: included.length }), tone: "allowed" };
}

// Who can edit it, in words: "Administrators + 2 more", "Administrators only".
function whoEdits(allowed: number | undefined): string {
  return allowed ? t("permissionsPage.adminsMore", { count: allowed }) : t("permissionsPage.adminsOnly");
}

const processOf = (id: string | null | undefined): ProcessRulesDto | undefined => (overview.processes ?? []).find((p) => p.processId === id);
const projectOf = (id: string | null | undefined): ProjectRulesDto | undefined => (overview.projects ?? []).find((p) => p.projectId === id);

function rowButton(scope: Scope, name: string, chip: { text: string; tone: string }, own: boolean, ownTitle: string, code?: string): HTMLButtonElement {
  const button = document.createElement("button");
  button.type = "button";
  button.className = "perm-row";
  button.dataset["kind"] = scope.kind;
  button.dataset["id"] = scope.id ?? "";
  const label = textElement("span", name, "perm-row-name");
  // A project's code before its name, as on every project page.
  if (code) label.prepend(textElement("span", code, "project-code"), " ");
  if (own) {
    const mark = textElement("span", "✎", "perm-own-mark");
    mark.title = ownTitle;
    label.append(" ", mark);
  }
  button.append(label, textElement("span", chip.text, `perm-chip is-${chip.tone}`));
  button.addEventListener("click", () => void choose(scope));
  return button;
}

// The processes (an administrator's), then the projects; each group's default first.
function renderList(): void {
  const list = document.createElement("div");
  list.className = "perm-menu";
  if (overview.isAdmin) {
    const defaults = (overview.processDefaults ?? []).find((s) => s.code === EDIT);
    list.append(
      rowButton({ kind: "process", id: null }, t("permissionsPage.defaultDesign"), { text: whoEdits(defaults?.allowed), tone: "general" }, false, ""),
      textElement("h3", t("menu.processes"), "perm-group-title"),
      ...(overview.processes ?? []).map((p) => rowButton({ kind: "process", id: p.processId ?? null }, p.name ?? "", whoStarts(p.start?.targets ?? []),
        (p.rules ?? []).some((r) => r.code === EDIT && r.ownRule), t("permissionsPage.hasOwnDesign"))),
      rowButton({ kind: "project", id: null }, t("permissionsPage.defaultProject"), { text: t("permissionsPage.everyProject"), tone: "general" }, false, ""),
    );
  }
  list.append(textElement("h3", t("menu.projects"), "perm-group-title"),
    ...(overview.projects ?? []).map((p) => {
      const own = (p.rules ?? []).some((r) => r.ownRule);
      return rowButton({ kind: "project", id: p.projectId ?? null }, p.name ?? "",
        { text: own ? t("permissionsPage.ownAccess") : t("permissionsPage.default"), tone: own ? "allowed" : "general" }, own, t("permissionsPage.hasOwnAccess"), p.code ?? "");
    }));
  element("rules").replaceChildren(list);
  markChosen();
}

function markChosen(): void {
  for (const row of document.querySelectorAll<HTMLElement>(".perm-row")) {
    const on = chosen !== null && row.dataset["kind"] === chosen.kind && (row.dataset["id"] || null) === chosen.id;
    row.classList.toggle("is-chosen", on);
    row.setAttribute("aria-pressed", String(on));
  }
}

// ---- The chosen item -------------------------------------------------------------------------

async function choose(scope: Scope): Promise<void> {
  chosen = scope;
  const address = scope.kind === "process"
    ? (scope.id ? `process=${encodeURIComponent(scope.id)}` : "default")
    : (scope.id ? `project=${encodeURIComponent(scope.id)}` : "projects");
  history.replaceState(null, "", `permissions.html?${address}`);
  markChosen();
  element<HTMLSelectElement>("check-person").value = "";
  element("check-result").hidden = true;
  renderHead();
  renderStart();
  hideError();
  try {
    rules = await Promise.all(codesOf(scope).map((code) => getRule(refOf(scope, code))));
    element("rule-empty").hidden = true;
    element("rule-body").hidden = false;
    element("rule-sections").replaceChildren(...rules.map((rule, index) => ruleSection(rule, index)));
  } catch (error) {
    showError(error);
  }
}

function renderHead(): void {
  const scope = chosen!;
  const project = scope.kind === "project" ? projectOf(scope.id) : undefined;
  element("rule-scope").textContent = scope.kind === "process" ? (scope.id ? t("common.process") : t("permissionsPage.everyProcess"))
    : (scope.id ? t("permissionsPage.project", { code: project?.code ?? "" }) : t("permissionsPage.everyProject"));
  element("rule-title").textContent = scope.kind === "process"
    ? (scope.id ? processOf(scope.id)?.name ?? "" : t("permissionsPage.defaultDesign"))
    : (scope.id ? project?.name ?? "" : t("permissionsPage.defaultProject"));
  const lead = element("rule-lead");
  lead.hidden = scope.kind !== "project";
  lead.textContent = scope.id
    ? (project?.leadName ? t("permissionsPage.leadNamed", { name: project.leadName }) : t("permissionsPage.lead"))
    : t("permissionsPage.defaultsFollow");
}

// Who can start it: the start step's list as the designer has it, and the way there.
function renderStart(): void {
  const process = chosen?.kind === "process" ? processOf(chosen.id) : undefined;
  element("start-panel").hidden = !process;
  if (!process) return;
  const targets = process.start?.targets ?? [];
  element("start-targets").replaceChildren(...targets.map((target) => {
    const item = document.createElement("li");
    item.className = `perm-exception${target.isExcluded ? " is-deny" : " is-allow"}`;
    item.append(textElement("strong", target.label ?? ""),
      textElement("span", target.isExcluded ? t("assigneePicker.denied") : t("permissionsPage.canStart"), "history-note"));
    return item;
  }));
  element("start-targets").hidden = targets.length === 0;
  element("start-none").hidden = targets.some((target) => !target.isExcluded);
  element<HTMLAnchorElement>("start-edit").href =
    `designer.html?id=${encodeURIComponent(process.processId ?? "")}${process.start?.stepId ? `&step=${encodeURIComponent(process.start.stepId)}` : ""}`;
}

// One rule as a folded section: its own list or the default one, the ones named (allowed or left out), adding in one step.
function ruleSection(rule: RuleDto, index: number): HTMLDetailsElement {
  const scope = chosen!;
  const isDefault = scope.id === null;
  const editable = Boolean(rule.canChange) && Boolean(rule.ownRule);
  const exceptions = rule.exceptions ?? [];

  const section = document.createElement("details");
  section.className = "perm-section perm-edit";
  section.dataset["code"] = rule.code ?? ""; // a project's three rules each in its colour
  // A process's design access is given rarely: folded. A project's three are what the card is for.
  section.open = isDefault || scope.kind === "project";
  const summary = document.createElement("summary");
  const named = exceptions.filter((e) => e.allow).length;
  const whoHasIt = scope.kind === "process" ? whoEdits(named) : named ? t("assigneePicker.namedCount", { count: named }) : t("permissionsPage.leadAndAdminsOnly");
  summary.append(textElement("h3", scope.kind === "process" ? t("permissionsPage.designAccess") : rule.label ?? ""),
    textElement("span", `${whoHasIt}${isDefault || rule.ownRule ? "" : ` · ${t("permissionsPage.defaultLower")}`}`, "perm-edit-summary"));
  section.append(summary);

  const head = document.createElement("div");
  head.className = "perm-section-head";
  head.append(textElement("p", isDefault && scope.kind === "process"
    ? t("permissionsPage.defaultDesignAbout")
    : rule.description ?? "", "form-text"));
  if (!isDefault && rule.ownRule && rule.canChange) {
    const back = textElement("button", t("permissionsPage.useDefault"), "btn-link");
    back.type = "button";
    back.addEventListener("click", () => void change(index, () => useGeneralRule(refOf(scope, rule.code ?? ""))));
    head.append(back);
  }
  section.append(head);

  if (!rule.ownRule) {
    const general = document.createElement("div");
    general.className = "perm-general";
    const own = textElement("button", scope.kind === "process" ? t("permissionsPage.setForProcess") : t("permissionsPage.setForProject"), "btn-secondary");
    own.type = "button";
    own.disabled = !rule.canChange;
    own.addEventListener("click", () => void change(index, () => giveOwnRule(refOf(scope, rule.code ?? ""))));
    general.append(textElement("p", scope.kind === "process" ? t("permissionsPage.usesDefaultDesign") : t("permissionsPage.usesDefaultProject")), own);
    section.append(general);
  }

  const who = document.createElement("section");
  who.className = "perm-who";
  who.title = t("permissionsPage.mostSpecific");
  const list = document.createElement("ul");
  list.className = "perm-exceptions";
  list.append(...exceptions.map((e) => exceptionRow(e, editable, index)));
  const none = textElement("p", scope.kind === "process"
    ? t("permissionsPage.nobodyNamedDesign")
    : t("permissionsPage.nobodyNamedProject"), "empty perm-none");
  none.hidden = exceptions.length > 0;
  who.append(list, none);
  if (editable) who.append(addBox(rule, index));
  const error = textElement("p", "", "form-error");
  error.setAttribute("role", "alert");
  error.hidden = true;
  error.dataset["error"] = String(index);
  section.append(who, error);
  return section;
}

// A change answers the rule again (its section is drawn anew); the left list is read again for its chips.
async function change(index: number, send: () => Promise<RuleDto>): Promise<void> {
  hideError();
  const sections = element("rule-sections");
  try {
    rules[index] = await send();
    const old = sections.children[index];
    const fresh = ruleSection(rules[index]!, index);
    if (old) old.replaceWith(fresh);
    fresh.querySelector<HTMLInputElement>(".perm-add input")?.focus();
  } catch (error) {
    const box = sections.querySelector<HTMLElement>(`[data-error="${index}"]`);
    if (box) {
      box.textContent = errorText(error);
      box.hidden = false;
    }
    return;
  }
  try {
    overview = await getPermissions();
    renderList();
  } catch (error) {
    showError(error);
  }
}

// One entry on one line: its kind, name and muted detail; a chip that flips allowed / denied (both can be
// needed: a department allowed, one person in it denied - denied always wins); × removes it.
function exceptionRow(e: RuleExceptionDto, editable: boolean, index: number): HTMLLIElement {
  const scope = chosen!;
  const ref = refOf(scope, rules[index]?.code ?? "");
  const item = document.createElement("li");
  item.className = `perm-exception${e.allow ? " is-allow" : " is-deny"}`;
  const name = document.createElement("span");
  name.className = "perm-exception-name";
  name.append(textElement("strong", e.name ?? ""));
  if (e.detail) name.append(textElement("span", e.detail, "history-note"));
  item.append(textElement("span", levelText(e.level, e.level ?? ""), `perm-level is-${(e.level ?? "").toLowerCase()}`), name);
  const allow = textElement("button", e.allow ? t("permissionsPage.allowed") : t("assigneePicker.denied"), `perm-toggle ${e.allow ? "is-allow" : "is-deny"}`) as HTMLButtonElement;
  allow.type = "button";
  allow.disabled = !editable;
  allow.title = e.allow ? t("permissionsPage.clickToDeny") : t("permissionsPage.clickToAllow");
  allow.setAttribute("aria-label", t("permissionsPage.toggleLabel", {
    name: e.name ?? "", state: e.allow ? t("permissionsPage.allowedLower") : t("permissionsPage.deniedLower"), hint: allow.title,
  }));
  allow.addEventListener("click", () => void change(index, () => setRuleException(ref, e.level ?? "", e.id ?? "", !e.allow)));
  item.append(allow);
  if (editable) {
    const remove = textElement("button", "×", "step-person-remove") as HTMLButtonElement;
    remove.type = "button";
    remove.title = t("assigneePicker.removeName", { name: e.name ?? "" });
    remove.setAttribute("aria-label", remove.title);
    remove.addEventListener("click", () => void change(index, () => removeRuleException(ref, e.level ?? "", e.id ?? "")));
    item.append(remove);
  }
  return item;
}

// ---- Adding in one step, checking a person ---------------------------------------------------

// The search box of one section: what is typed, anywhere in a name or its detail; the ones already in the list are not offered.
function addBox(rule: RuleDto, index: number): HTMLElement {
  const box = document.createElement("div");
  box.className = "perm-add";
  const search = document.createElement("input");
  search.type = "search";
  search.autocomplete = "off";
  search.setAttribute("role", "combobox");
  search.setAttribute("aria-expanded", "false");
  search.placeholder = t("permissionsPage.addPlaceholder");
  const results = document.createElement("ul");
  results.className = "perm-results";
  results.setAttribute("role", "listbox");
  results.hidden = true;
  const close = (): void => {
    results.hidden = true;
    search.setAttribute("aria-expanded", "false");
  };
  const add = (target: PermissionTargetDto): void => {
    search.value = "";
    close();
    void change(index, () => setRuleException(refOf(chosen!, rule.code ?? ""), target.level ?? "", target.id ?? "", true));
  };
  search.addEventListener("input", () => {
    const words = search.value.trim().toLocaleLowerCase("en-GB");
    if (!words) return close();
    const taken = new Set((rule.exceptions ?? []).map((e) => `${e.level}|${e.id}`));
    const found = (overview.targets ?? [])
      .filter((target) => !taken.has(`${target.level}|${target.id}`) && `${target.name ?? ""} ${target.detail ?? ""}`.toLocaleLowerCase("en-GB").includes(words))
      .slice(0, MAX_RESULTS);
    results.replaceChildren(...(found.length === 0
      ? [textElement("li", t("permissionsPage.noMatch"), "perm-result-empty")]
      : found.map((target) => {
        const item = document.createElement("li");
        item.className = "perm-result";
        item.setAttribute("role", "option");
        item.tabIndex = -1;
        item.append(textElement("span", levelText(target.level, ""), `perm-level is-${(target.level ?? "").toLowerCase()}`), textElement("strong", target.name ?? ""));
        if (target.detail) item.append(textElement("span", target.detail, "history-note"));
        item.addEventListener("mousedown", (event) => event.preventDefault()); // keep the focus in the box
        item.addEventListener("click", () => add(target));
        return item;
      })));
    results.hidden = false;
    search.setAttribute("aria-expanded", "true");
  });
  search.addEventListener("blur", close);
  search.addEventListener("keydown", (event) => {
    const options = [...results.querySelectorAll<HTMLElement>(".perm-result")];
    if (event.key === "Escape") return close();
    if (event.key === "Enter" && options.length > 0) {
      event.preventDefault();
      options[0]!.click();
    }
  });
  box.append(search, results);
  return box;
}

function renderPeople(): void {
  element<HTMLSelectElement>("check-person").replaceChildren(new Option(t("delegationsPage.choose"), ""),
    ...(overview.targets ?? []).filter((t) => t.level === "User").map((t) => new Option(t.detail ? `${t.name ?? ""} · ${t.detail}` : t.name ?? "", t.id ?? "")));
}

// One answer for one person: "✓ can start it", "✕ can't edit it" (why on hover).
function verdict(yes: boolean, text: string, why?: string | null): HTMLElement {
  const part = textElement("span", `${yes ? "✓" : "✕"} ${text}`, `perm-verdict ${yes ? "is-yes" : "is-no"}`);
  if (why) part.title = why;
  return part;
}

// Every answer for the chosen person: a process - can they start it, can they edit it; a project - can they see it,
// work in it, administer it; and why.
function wireCheck(): void {
  element("check-person").addEventListener("change", async (event) => {
    const userId = (event.target as HTMLSelectElement).value;
    const result = element("check-result");
    result.replaceChildren();
    result.hidden = !userId;
    if (!userId || !chosen) return;
    try {
      const answer = await checkPerson(refOf(chosen, codesOf(chosen)[0]!), userId);
      if ((answer.verdicts ?? []).length > 0) {
        const words: Record<string, [string, string]> = {
          "project.browse": [t("permissionsPage.canSee"), t("permissionsPage.cannotSee")],
          "project.work": [t("permissionsPage.canWork"), t("permissionsPage.cannotWork")],
          "project.admin": [t("permissionsPage.canAdmin"), t("permissionsPage.cannotAdmin")],
        };
        for (const v of answer.verdicts ?? []) {
          const [yes, no] = words[v.code ?? ""] ?? [v.label ?? "", v.label ?? ""];
          result.append(verdict(Boolean(v.allowed), v.allowed ? yes : no, v.reason));
        }
        result.append(textElement("span", answer.reason ?? "", "history-note"));
        return;
      }
      if (answer.canStart !== null && answer.canStart !== undefined) {
        result.append(verdict(answer.canStart, answer.canStart ? t("permissionsPage.canStartIt") : t("permissionsPage.cannotStart"),
          answer.canStart ? null : t("permissionsPage.notInStartList")));
      }
      result.append(verdict(Boolean(answer.allowed), answer.allowed ? t("permissionsPage.canEdit") : t("permissionsPage.cannotEdit"), answer.reason),
        textElement("span", answer.reason ?? "", "history-note"));
    } catch (error) {
      result.textContent = errorText(error);
    }
  });
}
