import { getCompanySettings, newCodeHostSecret, saveCodeHost, saveLanguage } from "../api/companySettings.js";
import type { CodeHostDto } from "../api/types.js";
import { element, hideError, showError, textElement } from "../dom.js";
import { language, switchTo, t, type TextKey } from "../i18n.js";

// Administration → Company settings (2026-12-06): the language every screen shows. An administrator chooses one of the languages
// there are (each named in itself); saved, this page is drawn again in it, and everybody's next page follows it. The code host
// (2026-12-10): GitHub, GitLab or Azure DevOps; chosen, the page shows where to send its hooks, the secret to sign them with and the
// host's own steps to set it up. A new secret asks first: the host must be given it again.

// The host's name as people know it, and its steps.
const HOSTS: Record<string, { name: string; steps: TextKey }> = {
  GitHub: { name: "GitHub", steps: "companySettings.stepsGitHub" },
  GitLab: { name: "GitLab", steps: "companySettings.stepsGitLab" },
  AzureDevOps: { name: "Azure DevOps", steps: "companySettings.stepsAzure" },
};

export async function renderCompanySettings(): Promise<void> {
  const select = element<HTMLSelectElement>("language");
  const status = element("language-status");
  try {
    const settings = await getCompanySettings();
    select.replaceChildren(...(settings.languages ?? []).map((l) => new Option(l.name ?? "", l.code ?? "")));
    select.value = settings.language ?? language();
    wireCodeHost(settings.codeHost ?? {});
  } catch (error) {
    showError(error);
    return;
  }
  select.addEventListener("change", () => (status.textContent = ""));
  element<HTMLFormElement>("language-form").addEventListener("submit", (event) => {
    event.preventDefault();
    void save();
  });

  async function save(): Promise<void> {
    hideError();
    status.textContent = t("common.saving");
    try {
      const settings = await saveLanguage(select.value);
      if (switchTo(settings.language)) location.reload();
      else status.textContent = t("common.saved");
    } catch (error) {
      status.textContent = "";
      showError(error);
    }
  }
}

// ---- The code host -----------------------------------------------------------------------------

function wireCodeHost(first: CodeHostDto): void {
  const select = element<HTMLSelectElement>("code-host");
  const status = element("code-host-status");
  select.replaceChildren(new Option(t("companySettings.noCodeHost"), ""),
    ...(first.kinds ?? []).map((kind) => new Option(HOSTS[kind]?.name ?? kind, kind)));
  drawCodeHost(first);
  select.addEventListener("change", () => (status.textContent = ""));
  element<HTMLFormElement>("code-host-form").addEventListener("submit", (event) => {
    event.preventDefault();
    void run(() => saveCodeHost(select.value), status);
  });
  copyButton("copy-address", "hook-address");
  copyButton("copy-secret", "hook-secret");
  element("new-secret").addEventListener("click", () => askNewSecret());
}

function drawCodeHost(host: CodeHostDto): void {
  element<HTMLSelectElement>("code-host").value = host.kind ?? "";
  const setup = element("code-host-setup");
  setup.hidden = !host.kind;
  setup.querySelector(".confirm-bar")?.remove();
  if (!host.kind) return;
  const hostSteps = HOSTS[host.kind];
  element("code-host-steps").textContent = hostSteps ? t(hostSteps.steps, { header: host.secretHeader ?? "" }) : "";
  element<HTMLInputElement>("hook-address").value = host.hookAddress ?? "";
  problem("hook-address-problem", host.addressProblem);
  element<HTMLInputElement>("hook-secret").value = host.secret ?? "";
  problem("hook-secret-problem", host.secretProblem);
}

function problem(id: string, text: string | null | undefined): void {
  const line = element(id);
  line.textContent = text ?? "";
  line.hidden = !text;
}

async function run(change: () => Promise<CodeHostDto>, status: HTMLElement): Promise<void> {
  hideError();
  status.textContent = t("common.saving");
  try {
    drawCodeHost(await change());
    status.textContent = t("common.saved");
  } catch (error) {
    status.textContent = "";
    showError(error);
  }
}

// A read-only box's value to the clipboard; where the browser refuses, the box is selected for the person to copy.
function copyButton(buttonId: string, boxId: string): void {
  const button = element<HTMLButtonElement>(buttonId);
  const words = button.textContent ?? "";
  button.addEventListener("click", async () => {
    const box = element<HTMLInputElement>(boxId);
    try {
      await navigator.clipboard.writeText(box.value);
      button.textContent = t("companySettings.copied");
    } catch {
      box.select();
      button.textContent = t("companySettings.selectAndCopy");
    }
    window.setTimeout(() => (button.textContent = words), 2000);
  });
}

// A new secret stops the hooks the host sends with the old one: asked in place first.
function askNewSecret(): void {
  const setup = element("code-host-setup");
  if (setup.querySelector(".confirm-bar")) return;
  const bar = textElement("div", "", "confirm-bar");
  bar.append(textElement("p", t("companySettings.newSecretAsk")));
  const actions = textElement("div", "", "confirm-actions");
  const keep = textElement("button", t("common.cancel"), "btn-secondary");
  keep.type = "button";
  keep.addEventListener("click", () => bar.remove());
  const make = textElement("button", t("companySettings.newSecret"), "btn-danger");
  make.type = "button";
  make.addEventListener("click", () => void run(newCodeHostSecret, element("code-host-status")));
  actions.append(keep, make);
  bar.append(actions);
  element("code-host-actions").after(bar);
}
