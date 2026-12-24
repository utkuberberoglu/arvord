// Sale's pages (this one for Quote, Order and Approve; Deliver uses it too): draws what the process code worked out in its
// read-only "summary" command - nothing is decided here. First in the card, the step's sentence (only for the person who
// acts; a reader sees the product's own note); under the lines the totals; in the closed sections' titles what they hold;
// the rows the code named tinted (a line that needs a look amber, a finished delivery line muted); under the lines the
// warnings that stop nothing. The page is drawn again after every change (the process works its cells out as the person
// types), and this runs again with it: one "summary" per drawing, never a second.
const ITEM_COLUMN = "Item"; // the heading of the item column of both tables (db/package-inventory.sql)

export default function (page) {
  void draw(page);
}

async function draw(page) {
  lockItems(page.field("Delivered")?.element);
  let summary;
  try {
    summary = await page.command("summary");
  } catch {
    return; // the page and its form still work without it
  }
  if (!summary || !page.root.isConnected) return;
  sentence(page, summary.step);
  totals(page.root.querySelector("[data-trade-totals]"), summary.totals);
  foldSummary(page.root.querySelector("#delivery-terms"), summary.details);
  foldSummary(page.root.querySelector("#order-lines.is-collapsible"), summary.order);
  tint(page.field("Lines")?.element, summary.lines?.attention ?? [], []);
  tint(page.field("Delivered")?.element, summary.delivered?.attention ?? [], summary.delivered?.finished ?? []);
  warnings(page.root.querySelector("[data-trade-warnings]"), summary.warnings ?? []);
}

// "Your step: …" (or "Sent back by … · 20 Nov 15:02: “…” …") in the product's warning note, first in the card.
function sentence(page, step) {
  page.root.querySelector("[data-trade-step]")?.remove();
  if (!step || !page.canAct) return;
  const note = document.createElement("div");
  note.className = "bpm-note is-warning";
  note.dataset.tradeStep = "";
  const lead = document.createElement("b");
  lead.textContent = step.lead;
  note.append(lead, `${step.at ? ` · ${when(step.at)}` : ""}: ${step.text}`);
  page.root.prepend(note);
}

// The totals under the lines (Lines, Discount, Net, Tax, Total with the currency's code); no Tax row when the code sends
// none (no tax in use and none on the lines).
function totals(place, values) {
  if (!place) return;
  place.replaceChildren();
  if (!values) return;
  const list = document.createElement("dl");
  list.className = "trade-totals";
  for (const [label, value, grand] of [["Lines", values.lines], ["Discount", values.discount], ["Net", values.net],
    ["Tax", values.tax], ["Total", values.total, true]]) {
    if (value === null || value === undefined) continue;
    const term = document.createElement("dt");
    const amount = document.createElement("dd");
    term.textContent = label;
    amount.textContent = value;
    if (grand) {
      term.className = "grand";
      amount.className = "grand";
    }
    list.append(term, amount);
  }
  place.append(list);
}

// A closed section's title reads what it holds back ("Laura Chen · ship to 2 Wharf Lane, Bristol · 45 days").
function foldSummary(section, text) {
  const title = section?.querySelector(".bpm-section-title");
  if (!title) return;
  let span = title.querySelector(".trade-fold-summary");
  if (!span) {
    span = document.createElement("span");
    span.className = "trade-fold-summary";
    title.append(span);
  }
  span.textContent = text ?? "";
}

// The delivery rows are the order's lines (written when the step opens): their item is shown read-only, with the product's
// worked-out look. The product has no read-only column the code does not compute (a computed one is not sent back, and the
// row would lose its item) and no table without "+ Add row": an item that is not on the order is refused when the action
// is taken.
function lockItems(field) {
  const table = field?.querySelector("table");
  if (!table) return;
  const at = [...table.querySelectorAll("thead th")].findIndex((th) => th.textContent.trim() === ITEM_COLUMN);
  if (at < 0) return;
  for (const row of table.querySelectorAll("tbody tr[data-row]")) {
    const cell = row.children[at];
    const input = cell?.querySelector("input");
    if (!input) continue;
    cell.classList.add("is-computed");
    input.readOnly = true;
    input.tabIndex = -1;
  }
}

// The rows the code named, by their item code: amber when they need a look, muted when finished.
function tint(field, attention, finished) {
  const table = field?.querySelector("table");
  if (!table) return;
  table.classList.add("trade-lines");
  const at = [...table.querySelectorAll("thead th")].findIndex((th) => th.textContent.trim() === ITEM_COLUMN);
  if (at < 0) return;
  const look = new Set(attention.map((code) => code.toLowerCase()));
  const done = new Set(finished.map((code) => code.toLowerCase()));
  for (const row of table.querySelectorAll("tbody tr")) {
    const cell = row.children[at];
    const code = (cell?.querySelector("input")?.value ?? cell?.textContent ?? "").trim().toLowerCase();
    row.classList.toggle("is-attention", code !== "" && look.has(code));
    row.classList.toggle("is-finished", code !== "" && done.has(code));
  }
}

// The warnings that stop nothing (a price that is not the customer's list price, more leaving than remains).
function warnings(place, list) {
  if (!place) return;
  place.replaceChildren(...list.map((text) => {
    const note = document.createElement("div");
    note.className = "bpm-note is-warning";
    note.textContent = text;
    return note;
  }));
}

// A moment as the product writes it, in the viewer's time ("20 Nov 15:02").
function when(iso) {
  const date = new Date(iso);
  return Number.isNaN(date.getTime())
    ? ""
    : date.toLocaleString("en-GB", { day: "numeric", month: "short", hour: "2-digit", minute: "2-digit" }).replace(",", "");
}
