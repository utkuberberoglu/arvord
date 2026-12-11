import { search } from "../api/search.js";
import type { SearchHitDto, SearchTicketDto } from "../api/types.js";
import { cell, cloneRow, element, formatDate, openRowLink, pageLink, showError, textElement } from "../dom.js";

// Search in processes and tickets (a ticket key finds that ticket). The form is a plain GET form, so the search lives in the address; this screen
// fills the form back from it, asks the backend once and lists what it found (the backend decides
// what matches and what the user may see).

const FORM_FIELDS = ["q", "process", "from", "to"] as const;

export async function renderSearch(): Promise<void> {
  const query = new URLSearchParams(location.search);
  const form = element<HTMLFormElement>("search-form");
  for (const name of FORM_FIELDS) {
    const control = form.elements.namedItem(name);
    if (control instanceof HTMLInputElement) {
      control.value = query.get(name) ?? "";
    }
  }

  try {
    const result = await search(query);
    const processes = element<HTMLSelectElement>("process");
    processes.append(...(result.processes ?? []).map((p) => new Option(p.name ?? "", p.id ?? "")));
    processes.value = query.get("process") ?? "";

    const unavailable = element("unavailable");
    unavailable.textContent = result.message ?? "";
    unavailable.hidden = !result.message;

    if ((query.get("q") ?? "").trim() !== "" && result.available) {
      // A query the backend read as a ticket key is answered with that ticket only.
      if (result.ticketKey) {
        renderTickets(result.tickets ?? [], true);
      } else {
        // Words: the tickets they find (when there are any) above the processes.
        if ((result.tickets ?? []).length > 0) renderTickets(result.tickets ?? [], false);
        renderHits(result.hits ?? []);
        renderPager(query, result.page ?? 0, Boolean(result.hasMore));
      }
    }
  } catch (error) {
    showError(error);
  }
}

// byKey: the query was a ticket key, so "none" is said; for words the section shows only with tickets in it.
function renderTickets(tickets: SearchTicketDto[], byKey: boolean): void {
  element("ticket-results").hidden = false;
  element("ticket-results-empty").hidden = !byKey || tickets.length > 0;
  const body = element("ticket-results-body");
  body.onclick = openRowLink;
  body.replaceChildren(...tickets.map((t) => {
    const row = document.createElement("tr");
    const what = document.createElement("td");
    const line = textElement("span", "", "tickets-ticket");
    line.append(textElement("span", t.key ?? "", "ticket-key"), pageLink(`ticket.html?key=${encodeURIComponent(t.key ?? "")}`, t.title));
    what.append(line);
    const status = document.createElement("td");
    const chip = textElement("span", t.status ?? "", "ticket-status");
    chip.dataset["category"] = t.category ?? "";
    status.append(chip);
    row.append(what, textElement("td", t.projectName ?? ""), status);
    return row;
  }));
}

function renderHits(hits: SearchHitDto[]): void {
  element("results").hidden = false;
  element("results-empty").hidden = hits.length > 0;
  const body = element("results-body");
  body.onclick = openRowLink;
  body.replaceChildren(
    ...hits.map((hit) => {
      const row = cloneRow("result-row");
      const href = hit.stepId
        ? `task.html?step=${encodeURIComponent(hit.stepId)}`
        : `task.html?process=${encodeURIComponent(hit.instanceId ?? "")}`;
      cell(row, "number").append(pageLink(href, String(hit.requestNumber ?? "")));
      cell(row, "workflow").textContent = hit.workflowName ?? "";
      cell(row, "step").textContent = hit.stepName ?? "—";
      cell(row, "found").textContent = hit.fieldLabel ? `${hit.fieldLabel}: ${hit.fieldValue ?? ""}` : "—";
      cell(row, "at").textContent = formatDate(hit.at);
      cell(row, "status").querySelector("bpm-status")?.setAttribute("status", hit.status ?? "");
      return row;
    }),
  );
}

// Previous / next keep the same search and change only the page.
function renderPager(query: URLSearchParams, page: number, hasMore: boolean): void {
  const link = (id: string, target: number, shown: boolean): void => {
    const anchor = element<HTMLAnchorElement>(id);
    const params = new URLSearchParams(query);
    params.set("page", String(target));
    anchor.href = `search.html?${params.toString()}`;
    anchor.hidden = !shown;
  };
  link("previous", page - 1, page > 0);
  link("next", page + 1, hasMore);
  element("pager").hidden = page === 0 && !hasMore;
}
