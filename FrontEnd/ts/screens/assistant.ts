import { chooseModel, getAssistant, newAssistantCode, removeMachine, removeModel, switchMachine, testMachine } from "../api/assistant.js";
import { apiUrl } from "../api/http.js";
import { onNews, onReopened } from "../api/realtime.js";
import type { AssistantMachineDto, AssistantStatusDto, AssistantSuggestionDto } from "../api/types.js";
import { element, formatDate, hideError, showError, textElement } from "../dom.js";
import { locale, t } from "../i18n.js";

// Administration → Assistant (user decision 2026-11-07): the computers the assistant's model runs on. Each is the
// customer's own Windows PC with the Arvord AI app (Ollama inside), connected out to the server; a card each says what it
// is doing (AssistantMachineDto.state, decided in the backend), switches it, chooses its model, tests its speed and
// removes it. The connect card gives the app and a one-time code. The page follows the computers live ("assistant.changed"
// - never while a field has the focus or a change is on its way). The guide (in the HTML) tells an administrator what to do.

let shown: AssistantStatusDto | null = null;
let busy = false;                       // a change is on its way: news waits for it
let again = false;                      // news came meanwhile: read again after
let connecting = false;                 // "Connect another computer" opened the connect card
let codeShown = false;                  // the connect card has its code
let confirming: string | null = null;   // the computer whose removal asks first
let testing: string | null = null;      // the computer being tested
let confirmingModel: string | null = null; // "<computer>|<model>": removing the model in use asks first
let guided = false;                     // the guide was opened (or not) once: then it is the person's

const numbers = new Intl.NumberFormat(locale(), { maximumFractionDigits: 1 });
const gb = (value: number | null | undefined): string => `${numbers.format(value ?? 0)} GB`;
const bytesGb = (bytes: number): string => gb(bytes / 1024 / 1024 / 1024);

export async function renderAssistant(): Promise<void> {
  element("new-code").addEventListener("click", () => void showCode());
  element("copy-code").addEventListener("click", () => void copyCode());
  element("connect-another").addEventListener("click", () => {
    connecting = true;
    draw();
    element("connect").scrollIntoView({ block: "nearest" });
  });
  // A field being typed in keeps its page: what came meanwhile is read once it is left.
  element("machines").addEventListener("focusout", () => setTimeout(() => {
    if (again && !typing()) void reload();
  }));
  onNews("assistant.changed", () => void reload());
  onReopened(() => void reload());
  await reload();
}

const typing = (): boolean => document.activeElement instanceof HTMLInputElement && element("machines").contains(document.activeElement);

async function reload(): Promise<void> {
  if (busy || typing()) {
    again = true;
    return;
  }
  again = false;
  try {
    shown = await getAssistant();
    hideError();
    draw();
  } catch (error) {
    showError(error);
  }
}

// One change: the answer is the whole page.
async function change(run: () => Promise<AssistantStatusDto>): Promise<void> {
  busy = true;
  draw();
  try {
    shown = await run();
    hideError();
  } catch (error) {
    showError(error);
  } finally {
    busy = false;
    testing = null;
  }
  draw();
  if (again) void reload();
}

function draw(): void {
  if (shown === null) return;
  const machines = shown.machines ?? [];
  element("intro").textContent = `${t("assistantPage.intro", { name: shown.name ?? t("assistantPage.theAssistant") })} ${machines.length === 0
    ? t("assistantPage.connectToStart")
    : shown.isOn ? t("assistantPage.isOn") : t("assistantPage.isOff")}`;
  element("machines").replaceChildren(...machines.map(machineCard));

  const open = machines.length === 0 || connecting;
  element("connect").hidden = !open;
  element("connect-another").hidden = open;
  if (!guided) {
    guided = true;
    element<HTMLDetailsElement>("guide").open = machines.length === 0; // open until a computer is connected
  }
  const download = element<HTMLAnchorElement>("download");
  download.hidden = !shown.appUrl;
  if (shown.appUrl) download.href = apiUrl(shown.appUrl);
  element("no-app").hidden = !!shown.appUrl;
  if (open && !codeShown) void showCode();
}

// ---- A computer --------------------------------------------------------------------------------------------------

function machineCard(m: AssistantMachineDto): HTMLElement {
  const card = document.createElement("section");
  card.className = "card assistant-card";
  const id = m.id ?? "";

  const title = document.createElement("h2");
  const dot = textElement("span", "", "assistant-dot");
  dot.dataset["state"] = m.state ?? "";
  title.append(dot, m.name ?? t("assistantPage.computer"));
  const header = document.createElement("header");
  header.append(title, switchButton(m));

  const body = document.createElement("div");
  body.className = "assistant-body";
  const state = textElement("p", stateSentence(m), "assistant-state");
  state.dataset["state"] = m.state ?? "";
  state.setAttribute("role", "status");
  body.append(state);
  if (m.state === "Downloading" && m.download) body.append(bar(m.download.completed ?? 0, m.download.total ?? 0));
  if (m.connected) {
    body.append(facts(m), speed(m), models(m));
  } else if (m.model) {
    body.append(textElement("p", t("assistantPage.itsModelWaits", { model: m.model }), "form-text"));
  }

  const actions = document.createElement("div");
  actions.className = "card-actions";
  if (confirming === id) {
    const confirm = document.createElement("div");
    confirm.className = "confirm-bar";
    const cancel = button(t("common.cancel"), "btn-secondary", () => {
      confirming = null;
      draw();
    });
    const remove = button(t("assistantPage.removeComputer"), "btn-danger", () => {
      confirming = null;
      void change(() => removeMachine(id));
    });
    const row = document.createElement("div");
    row.className = "confirm-actions";
    row.append(cancel, remove);
    confirm.append(textElement("p", t("assistantPage.removeAsk", { name: m.name ?? t("assistantPage.thisComputer") })), row);
    actions.append(confirm);
  } else {
    actions.append(button(t("assistantPage.removeComputerAsk"), "btn-link", () => {
      confirming = id;
      draw();
    }));
  }
  card.append(header, body, actions);
  return card;
}

function switchButton(m: AssistantMachineDto): HTMLButtonElement {
  const toggle = document.createElement("button");
  toggle.type = "button";
  toggle.className = "assistant-switch";
  toggle.setAttribute("role", "switch");
  toggle.setAttribute("aria-checked", String(!!m.isOn));
  toggle.setAttribute("aria-label", t(m.isOn ? "assistantPage.switchOnLabel" : "assistantPage.switchOffLabel", { name: m.name ?? t("assistantPage.computer") }));
  toggle.disabled = busy;
  toggle.append(textElement("span", "", "assistant-switch-track"), m.isOn ? t("assistantPage.on") : t("assistantPage.off"));
  toggle.addEventListener("click", () => void change(() => switchMachine(m.id ?? "", !m.isOn)));
  return toggle;
}

// What the computer is doing, in a sentence (the state is the backend's).
function stateSentence(m: AssistantMachineDto): string {
  switch (m.state) {
    case "Offline":
      return m.lastSeenAt ? t("assistantPage.offlineSince", { moment: formatDate(m.lastSeenAt) }) : t("assistantPage.offline");
    case "Off":
      return t("assistantPage.switchedOff");
    case "Failed":
      return t("assistantPage.failed", { problem: m.problem ?? t("assistantPage.seeLogs") });
    case "Downloading": {
      const d = m.download;
      const total = d?.total ?? 0;
      const percent = total > 0 ? Math.floor(((d?.completed ?? 0) * 100) / total) : 0;
      const model = d?.model ?? t("assistantPage.theModel");
      return total > 0
        ? t("assistantPage.downloadingOf", { model, percent, done: bytesGb(d?.completed ?? 0), total: bytesGb(total) })
        : t("assistantPage.downloading", { model, percent });
    }
    case "NoModel":
      return t("assistantPage.noModel");
    case "Loading":
      return t("assistantPage.loading", { model: m.model ?? t("assistantPage.theModel") });
    case "Ready":
      return t("assistantPage.readyWith", { model: m.model ?? t("assistantPage.itsModel") });
    default:
      return m.state ?? "";
  }
}

function bar(completed: number, total: number): HTMLElement {
  const track = document.createElement("div");
  track.className = "assistant-bar";
  track.setAttribute("role", "progressbar");
  track.setAttribute("aria-valuemin", "0");
  track.setAttribute("aria-valuemax", "100");
  const percent = total > 0 ? Math.min(100, Math.floor((completed * 100) / total)) : 0;
  track.setAttribute("aria-valuenow", String(percent));
  const fill = document.createElement("span");
  fill.style.width = `${percent}%`;
  track.append(fill);
  return track;
}

function facts(m: AssistantMachineDto): HTMLElement {
  const gpus = m.gpus ?? [];
  const parts = [
    m.memoryGb ? t("assistantPage.memory", { size: gb(m.memoryGb) }) : null,
    gpus.length === 0 ? t("assistantPage.noGraphics") : gpus.map((g) => (g.memoryGb ? `${g.name} (${gb(g.memoryGb)})` : g.name)).join(", "),
    m.diskFreeGb !== null && m.diskFreeGb !== undefined ? t("assistantPage.diskFree", { size: gb(m.diskFreeGb) }) : null,
    m.appVersion ? t("assistantPage.appVersion", { version: m.appVersion }) : null,
    m.ollamaVersion ? `Ollama ${m.ollamaVersion}` : t("assistantPage.noModelProgram"),
  ];
  const line = document.createElement("p");
  line.className = "assistant-facts";
  line.append(...parts.filter((p): p is string => !!p).map((p) => textElement("span", p)));
  return line;
}

function speed(m: AssistantMachineDto): HTMLElement {
  const row = document.createElement("p");
  row.className = "assistant-speed";
  row.append(m.tokensPerSecond
    ? t("assistantPage.speed", { count: numbers.format(m.tokensPerSecond), moment: formatDate(m.measuredAt) })
    : t("assistantPage.notMeasured"));
  const id = m.id ?? "";
  const test = button(testing === id ? t("assistantPage.testing") : t("assistantPage.test"), "btn-secondary", () => {
    testing = id;
    void change(() => testMachine(id));
  });
  test.disabled = busy || m.state !== "Ready";
  test.title = m.state === "Ready" ? t("assistantPage.testHint") : t("assistantPage.testLater");
  row.append(test);
  return row;
}

// The model: the suggested ones, any other of the Ollama library by its name, and the ones on its disk.
function models(m: AssistantMachineDto): HTMLElement {
  const id = m.id ?? "";
  const box = document.createElement("div");
  box.className = "assistant-section";
  box.append(textElement("h3", t("assistantPage.model")));

  const list = document.createElement("ul");
  list.className = "assistant-models";
  list.append(...(m.suggested ?? []).map((s) => suggestion(m, s)));
  box.append(list);

  const other = document.createElement("form");
  other.className = "assistant-other";
  const field = textElement("label", t("assistantPage.anotherModel"), "field");
  const input = document.createElement("input");
  input.name = "model";
  input.placeholder = t("assistantPage.modelPlaceholder");
  input.autocomplete = "off";
  input.required = true;
  input.maxLength = 200;
  field.append(input);
  const use = button(t("assistantPage.use"), "btn-secondary", () => undefined);
  use.type = "submit";
  use.disabled = busy;
  other.append(field, use);
  other.addEventListener("submit", (event) => {
    event.preventDefault();
    const name = input.value.trim();
    if (name) void change(() => chooseModel(id, name));
  });
  box.append(other);

  const onDisk = m.models ?? [];
  if (onDisk.length > 0) {
    const disk = document.createElement("details");
    disk.className = "assistant-disk";
    disk.open = true;
    disk.append(textElement("summary", t("assistantPage.modelsOnComputer", { count: onDisk.length })));
    const rows = document.createElement("ul");
    rows.className = "assistant-models";
    rows.append(...onDisk.map((d) => {
      const name = d.name ?? "";
      const inUse = sameModel(name, m.model);
      const key = `${id}|${name}`;
      const row = document.createElement("li");
      row.className = "assistant-model";
      const what = document.createElement("span");
      what.append(textElement("strong", name), textElement("span", `${gb(d.sizeGb)}${inUse ? ` · ${t("assistantPage.inUseLower")}` : ""}`, "assistant-model-note"));
      row.append(what);
      const remove = button(t("common.remove"), "btn-link", () => {
        if (inUse) {
          confirmingModel = key; // the one in use asks first
          draw();
        } else {
          void change(() => removeModel(id, name));
        }
      });
      remove.disabled = busy;
      remove.title = t("assistantPage.deleteFromDisk");
      row.append(remove);
      if (confirmingModel === key) {
        const confirm = document.createElement("div");
        confirm.className = "confirm-bar assistant-model-confirm";
        const actions = document.createElement("div");
        actions.className = "confirm-actions";
        actions.append(
          button(t("common.cancel"), "btn-secondary", () => {
            confirmingModel = null;
            draw();
          }),
          button(t("assigneePicker.removeName", { name }), "btn-danger", () => {
            confirmingModel = null;
            void change(() => removeModel(id, name));
          }),
        );
        confirm.append(textElement("p", t("assistantPage.removeInUse", { name })), actions);
        row.append(confirm);
      }
      return row;
    }));
    disk.append(rows);
    box.append(disk);
  }
  return box;
}

function suggestion(m: AssistantMachineDto, s: AssistantSuggestionDto): HTMLLIElement {
  const row = document.createElement("li");
  row.className = "assistant-model";
  const what = document.createElement("span");
  const facts = t("assistantPage.suggestionFacts", { note: s.note ?? "", size: gb(s.sizeGb), memory: gb(s.memoryGb) }) +
    (s.onDisk ? ` · ${t("assistantPage.onThisComputer")}` : "");
  what.append(textElement("strong", s.name ?? ""), textElement("span", facts, "assistant-model-note"));
  row.append(what);
  if (sameModel(s.name, m.model)) {
    row.append(textElement("span", t("assistantPage.inUse"), "assistant-model-mark"));
  } else if (!s.fits) {
    row.append(textElement("span", t("assistantPage.tooBig"), "assistant-model-note"));
  } else {
    const use = button(t("assistantPage.use"), "btn-secondary", () => void change(() => chooseModel(m.id ?? "", s.name ?? "")));
    use.disabled = busy;
    row.append(use);
  }
  return row;
}

// One model: "gemma3" is "gemma3:latest", in any case (Ollama's own rule; the server's is AssistantMachineRules.SameModel).
const sameModel = (a: string | null | undefined, b: string | null | undefined): boolean =>
  !!a && !!b && fullModel(a) === fullModel(b);

const fullModel = (name: string): string => {
  const full = name.trim().toLowerCase();
  return full.includes(":") ? full : `${full}:latest`;
};

function button(text: string, className: string, run: () => void): HTMLButtonElement {
  const b = textElement("button", text, className);
  b.type = "button";
  b.addEventListener("click", run);
  return b;
}

// ---- Connecting a computer -----------------------------------------------------------------------------------------

async function showCode(): Promise<void> {
  codeShown = true;
  try {
    const code = await newAssistantCode();
    element("code").textContent = code.code ?? "";
    element("code-until").textContent = formatDate(code.expiresAt);
    hideError();
  } catch (error) {
    element("code").textContent = "…";
    showError(error);
  }
}

async function copyCode(): Promise<void> {
  const text = element("code").textContent ?? "";
  if (!text || text === "…") return;
  const copy = element("copy-code");
  try {
    await navigator.clipboard.writeText(text);
    copy.textContent = t("accountDialog.copied");
  } catch {
    copy.textContent = t("assistantPage.selectAndCopy");
  }
  setTimeout(() => (copy.textContent = t("common.copy")), 2000);
}
