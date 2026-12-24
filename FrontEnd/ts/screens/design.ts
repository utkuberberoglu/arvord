import { createProcess, getProcesses } from "../api/design.js";
import { createProcessGroup, deleteProcessGroup, getProcessGroups, orderProcessGroups, renameProcessGroup } from "../api/processgroups.js";
import type { DesignSummaryDto, ProcessGroupsDto } from "../api/types.js";
import type { ProcessSettings } from "../components/process-settings.js";
import { cell, cloneRow, element, errorText, openRowLink, showError, statusName, textElement } from "../dom.js";
import { t } from "../i18n.js";

// The Design screen: the processes and creating a new one. A new process is on design, with its start step
// (made by the backend); the designer opens right after. Each process shows its status (on design, active,
// stopped) and the version new requests start on; its Settings button opens the process's settings, where
// an administrator takes it live, chooses its version, stops or resumes it, and puts it in a menu group. "Menu groups"
// (administrators) adds, renames, orders and removes the groups.

export async function renderDesign(): Promise<void> {
  wireNewProcess();
  void wireGroups();
  element("process-settings").addEventListener("settings-changed", () => location.reload());
  element("processes-body").addEventListener("click", openRowLink);
  try {
    const processes = await getProcesses();
    const body = element<HTMLTableSectionElement>("processes-body");
    body.replaceChildren(
      ...processes.map((process) => {
        const row = cloneRow("process-row");
        const link = document.createElement("a");
        link.href = `designer.html?id=${encodeURIComponent(process.id ?? "")}`;
        link.textContent = process.name ?? "";
        cell(row, "name").append(link);
        if (process.isReport) cell(row, "name").append(textElement("span", t("designList.kindReport"), "report-chip"));
        if (process.isBackground) cell(row, "name").append(textElement("span", t("designList.kindBackground"), "report-chip"));
        cell(row, "group").textContent = process.group ?? "—";
        cell(row, "status").append(textElement("span", statusName(process.status), `design-state is-${(process.status ?? "OnDesign").toLowerCase()}`));
        cell(row, "version").textContent = process.currentVersion ?? "—";
        const settings = textElement("button", t("common.settings"), "btn-secondary");
        settings.type = "button";
        settings.addEventListener("click", (event) => {
          event.stopPropagation(); // the row itself opens the designer
          void element<ProcessSettings>("process-settings").open(process.id ?? "", process.name ?? "");
        });
        cell(row, "settings").append(settings);
        cell(row, "steps").textContent = String(process.stepCount ?? 0);
        cell(row, "running").textContent = String(process.runningCount ?? 0);
        cell(row, "note").append(...notes(process));
        return row;
      }),
    );
    element("processes-table").hidden = processes.length === 0;
    element("processes-empty").hidden = processes.length > 0;
  } catch (error) {
    showError(error);
  }
}

// What may need doing, from the backend: code that stops an active process from starting, a saved version
// not used yet. Nothing: an empty cell.
function notes(process: DesignSummaryDto): HTMLElement[] {
  const list: HTMLElement[] = [];
  if (process.problem) list.push(textElement("p", t("designList.cannotStart", { problem: process.problem }), "admin-note is-error"));
  if (process.latestVersion && process.latestVersion !== process.currentVersion)
    list.push(textElement("p", process.status === "OnDesign" ? t("designList.savedNotLive", { version: process.latestVersion }) : t("designList.savedNotUsed", { version: process.latestVersion }), "admin-note"));
  return list;
}

function wireNewProcess(): void {
  const dialog = element<HTMLDialogElement>("process-dialog");
  const form = dialog.querySelector("form")!;
  const errorBox = dialog.querySelector<HTMLElement>("[data-error]")!;
  element("new-process").addEventListener("click", () => {
    form.reset();
    errorBox.hidden = true;
    dialog.showModal();
  });
  dialog.querySelector("[data-close]")?.addEventListener("click", () => dialog.close());
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    const name = (form.elements.namedItem("name") as HTMLInputElement).value.trim();
    const kind = new FormData(form).get("kind");
    try {
      const design = await createProcess({ name, isReport: kind === "report", isBackground: kind === "background" });
      location.assign(`designer.html?id=${encodeURIComponent(design.id ?? "")}`);
    } catch (error) {
      errorBox.textContent = errorText(error);
      errorBox.hidden = false;
    }
  });
}

// The "Menu groups" dialog (administrators): each group's name (changed when the box is left), its place (↑ ↓), how many
// processes are in it and × (only an empty group). Every change is saved at once; closing reloads the list if any was made.
async function wireGroups(): Promise<void> {
  let data: ProcessGroupsDto;
  try {
    data = await getProcessGroups();
  } catch {
    return; // not a designer: no button
  }
  if (!data.canManage) return;
  const button = element("menu-groups");
  button.hidden = false;
  const dialog = element<HTMLDialogElement>("groups-dialog");
  const errorBox = element("groups-error");
  let changed = false;

  const run = async (work: () => Promise<ProcessGroupsDto>): Promise<boolean> => {
    errorBox.hidden = true;
    try {
      data = await work();
      changed = true;
      draw();
      return true;
    } catch (error) {
      errorBox.textContent = errorText(error);
      errorBox.hidden = false;
      return false;
    }
  };

  const draw = (): void => {
    const groups = data.groups ?? [];
    const ids = groups.map((g) => g.id ?? "");
    element("groups-empty").hidden = groups.length > 0;
    element("groups-list").replaceChildren(...groups.map((group, index) => {
      const li = document.createElement("li");
      li.className = "groups-row";
      const name = document.createElement("input");
      name.value = group.name ?? "";
      name.maxLength = 100;
      name.setAttribute("aria-label", t("designList.groupName"));
      name.addEventListener("change", () => {
        if (name.value.trim() !== (group.name ?? "")) void run(() => renameProcessGroup(group.id ?? "", name.value));
      });
      name.addEventListener("keydown", (event) => {
        if (event.key === "Enter") name.blur();
      });
      const move = (label: string, title: string, to: number): HTMLButtonElement => {
        const b = textElement("button", label, "btn-link groups-move");
        b.type = "button";
        b.title = title;
        b.disabled = to < 0 || to >= ids.length;
        b.addEventListener("click", () => {
          const order = [...ids];
          [order[index], order[to]] = [order[to]!, order[index]!];
          void run(() => orderProcessGroups(order));
        });
        return b;
      };
      const count = group.processCount ?? 0;
      const remove = textElement("button", "×", "table-editor-remove");
      remove.type = "button";
      remove.disabled = count > 0;
      remove.title = count > 0 ? t("designList.moveProcessesFirst") : t("designList.removeGroup");
      remove.addEventListener("click", () => void run(() => deleteProcessGroup(group.id ?? "")));
      li.append(name, move("↑", t("designList.moveUp"), index - 1), move("↓", t("designList.moveDown"), index + 1),
        textElement("span", count === 1 ? t("designList.processOne") : t("designList.processMany", { count }), "groups-count"), remove);
      return li;
    }));
  };

  button.addEventListener("click", () => {
    errorBox.hidden = true;
    draw();
    dialog.showModal();
  });
  const add = element<HTMLFormElement>("groups-add");
  add.addEventListener("submit", async (event) => {
    event.preventDefault();
    const input = add.elements.namedItem("name") as HTMLInputElement;
    if (await run(() => createProcessGroup(input.value))) input.value = "";
  });
  element("groups-done").addEventListener("click", () => dialog.close());
  dialog.addEventListener("close", () => {
    if (changed) location.reload();
  });
}
