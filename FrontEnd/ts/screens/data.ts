import { exportDataList, getDataList } from "../api/datalists.js";
import { listKey } from "../components/app-sidebar.js";
import { rowLinks, type TreeRow } from "../components/tree.js";
import { element, hideError, showError, textElement } from "../dom.js";
import { t } from "../i18n.js";

// A list page of the processes' data (data.html?list=<id>&filter=&q=): its title, its filters as chips, a search box
// and the rows as a tree (a row opens in place: the rows under it come from the same list, by parent). The list,
// its columns and who may open it are the backend's; the filter and the search live in the address. Each row may carry
// buttons (the list's actions the backend gave this viewer): a link that starts a process with its form filled from the row.

const params = new URLSearchParams(location.search);
const listId = params.get("list") ?? "";
const filter = params.get("filter");
const query = params.get("q");

export async function renderData(): Promise<void> {
  hideError();
  document.querySelector("bpm-sidebar")?.setAttribute("active", listKey(listId));
  element<HTMLInputElement>("list-id").value = listId;
  element<HTMLInputElement>("filter").value = filter ?? "";
  element<HTMLInputElement>("search").value = query ?? "";
  try {
    const top = await getDataList(listId, { filter, q: query });
    document.title = `Arvord · ${top.title ?? t("data.list")}`;
    element("group").textContent = top.group ?? t("menu.processes");
    element("title").textContent = top.title ?? "";
    element("filters").replaceChildren(...(top.filters ?? []).map((f) => chip(f, f === top.filter)));
    element("downloads").replaceChildren(...(top.exportFormats ?? []).map((format) => {
      const button = textElement("button", t("pageView.download", { format }), "btn-link");
      button.type = "button";
      button.addEventListener("click", () => void exportDataList(listId, format, { filter: top.filter, q: query }).catch(showError));
      return button;
    }));
    const rows = (top.rows ?? []) as TreeRow[];
    await element<HTMLElementTagNameMap["bpm-tree"]>("tree").show(top.columns ?? [], top.labels ?? [], async (parent) =>
      parent === null ? rows : ((await getDataList(listId, { filter: top.filter, parent })).rows ?? []) as TreeRow[],
      rowLinks(top.actions));
  } catch (error) {
    showError(error);
  }
}

// A filter is a link: the same list with that filter (the search kept).
function chip(name: string, active: boolean): HTMLAnchorElement {
  const a = textElement("a", name, `monitor-chip${active ? " is-active" : ""}`) as HTMLAnchorElement;
  const next = new URLSearchParams({ list: listId, filter: name });
  if (query) next.set("q", query);
  a.href = `data.html?${next}`;
  return a;
}
